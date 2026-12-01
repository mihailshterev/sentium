using System.IO.Compression;
using Microsoft.Win32.SafeHandles;
using ZstdSharp;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// Reads a PMTiles v3 archive from disk (https://github.com/protomaps/PMTiles/blob/main/spec/v3/spec.md): walks its
/// directories in tile-id order, which is zoom by zoom, and returns tiles decompressed. Map files are copied in by
/// hand, so every length is checked and decompression is capped.
/// </summary>
internal sealed class PmTilesArchive : IDisposable
{
    /// <summary>
    /// Real directories are a few megabytes and real vector tiles well under one; the caps stop a crafted file from
    /// exhausting memory.
    /// </summary>
    public const int MaxDirectoryBytes = 64 * 1024 * 1024;

    public const int MaxTileBytes = 16 * 1024 * 1024;

    private const int MaxZoom = 26;
    private const int MaxLeafDepth = 4;
    private const int CopyBufferSize = 81_920;

    private readonly SafeFileHandle handle;
    private readonly long fileLength;

    private PmTilesArchive(SafeFileHandle handle, PmTilesHeader header)
    {
        this.handle = handle;
        Header = header;
        fileLength = RandomAccess.GetLength(handle);
    }

    public PmTilesHeader Header { get; }

    /// <exception cref="PmTilesFormatException">The file is not a PMTiles v3 archive.</exception>
    public static PmTilesArchive Open(string path)
    {
        var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.RandomAccess);
        try
        {
            var bytes = new byte[PmTilesHeader.Size];
            var header = RandomAccess.Read(handle, bytes, 0) == PmTilesHeader.Size ? PmTilesHeader.Parse(bytes) : null;
            return new PmTilesArchive(handle, header ?? throw new PmTilesFormatException("The file is not a PMTiles v3 archive."));
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The first tile id of zoom level <paramref name="zoom"/>: tiles of all lower zooms come first.
    /// </summary>
    public static ulong FirstTileId(int zoom)
    {
        ulong total = 0;
        for (var z = 0; z < zoom; z++)
        {
            total += 1UL << (2 * z);
        }

        return total;
    }

    /// <summary>
    /// The zoom, column and row of a tile id: past the lower zooms, the position along zoom z's Hilbert curve.
    /// </summary>
    public static (int Z, int X, int Y) ToZxy(ulong tileId)
    {
        ulong first = 0;
        for (var z = 0; z <= MaxZoom; z++)
        {
            var count = 1UL << (2 * z);
            if (tileId < first + count)
            {
                var (x, y) = HilbertToXy(z, tileId - first);
                return (z, x, y);
            }

            first += count;
        }

        throw new PmTilesFormatException($"Tile id {tileId} is beyond zoom {MaxZoom}.");
    }

    /// <summary>
    /// The tile entries (never leaf pointers) with ids below <paramref name="endTileId"/>, in id order. Leaf directories
    /// that start at or past the end are not read.
    /// </summary>
    public async IAsyncEnumerable<PmTilesEntry> EntriesAsync(
        ulong endTileId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var root = await ReadDirectoryAsync(Header.RootDirectoryOffset, Header.RootDirectoryLength, ct);
        await foreach (var entry in EntriesAsync(root, endTileId, 0, ct))
        {
            yield return entry;
        }
    }

    /// <returns>The decompressed tile; <see langword="null"/> when it is larger than <see cref="MaxTileBytes"/>.</returns>
    public async Task<byte[]?> ReadTileAsync(PmTilesEntry entry, CancellationToken ct = default)
    {
        if (entry.Length > MaxTileBytes)
        {
            return null;
        }

        var bytes = await ReadAsync(Header.TileDataOffset + entry.Offset, (ulong)entry.Length, ct);
        return Decompress(bytes, Header.TileCompression, MaxTileBytes);
    }

    public void Dispose() => handle.Dispose();

    private async IAsyncEnumerable<PmTilesEntry> EntriesAsync(
        IReadOnlyList<PmTilesEntry> directory,
        ulong endTileId,
        int depth,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var entry in directory)
        {
            if (entry.TileId >= endTileId)
            {
                yield break;
            }

            if (entry.RunLength > 0)
            {
                yield return entry;
                continue;
            }

            if (depth >= MaxLeafDepth)
            {
                throw new PmTilesFormatException("The archive's leaf directories are nested too deeply.");
            }

            var leaf = await ReadDirectoryAsync(Header.LeafDirectoryOffset + entry.Offset, (ulong)entry.Length, ct);
            await foreach (var inner in EntriesAsync(leaf, endTileId, depth + 1, ct))
            {
                yield return inner;
            }
        }
    }

    private async Task<IReadOnlyList<PmTilesEntry>> ReadDirectoryAsync(ulong offset, ulong length, CancellationToken ct)
    {
        if (length > MaxDirectoryBytes)
        {
            throw new PmTilesFormatException("A directory of the archive is implausibly large.");
        }

        var bytes = Decompress(await ReadAsync(offset, length, ct), Header.InternalCompression, MaxDirectoryBytes)
            ?? throw new PmTilesFormatException("A directory of the archive decompresses to an implausible size.");
        return ParseDirectory(bytes);
    }

    private async Task<byte[]> ReadAsync(ulong offset, ulong length, CancellationToken ct)
    {
        if (offset > (ulong)fileLength || length > (ulong)fileLength - offset)
        {
            throw new PmTilesFormatException("The archive points past its own end; the file is truncated or damaged.");
        }

        var buffer = new byte[length];
        var read = 0;
        while (read < buffer.Length)
        {
            var n = await RandomAccess.ReadAsync(handle, buffer.AsMemory(read), (long)offset + read, ct);
            if (n == 0)
            {
                throw new PmTilesFormatException("The archive ended early.");
            }

            read += n;
        }

        return buffer;
    }

    private static IReadOnlyList<PmTilesEntry> ParseDirectory(ReadOnlySpan<byte> bytes)
    {
        var position = 0;
        var count = ReadVarint(bytes, ref position);

        // Every entry takes at least four bytes, so a larger count is a damaged directory, not a huge allocation.
        if (count > (ulong)bytes.Length / 4)
        {
            throw new PmTilesFormatException("A directory of the archive is damaged.");
        }

        var entries = new PmTilesEntry[(int)count];
        ulong tileId = 0;
        for (var i = 0; i < entries.Length; i++)
        {
            tileId += ReadVarint(bytes, ref position);
            entries[i] = entries[i] with { TileId = tileId };
        }

        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = entries[i] with { RunLength = checked((uint)ReadVarint(bytes, ref position)) };
        }

        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = entries[i] with { Length = checked((int)ReadVarint(bytes, ref position)) };
        }

        for (var i = 0; i < entries.Length; i++)
        {
            var value = ReadVarint(bytes, ref position);

            // 0 means "right after the previous entry"; anything else is the offset plus one.
            var offset = value == 0 && i > 0 ? entries[i - 1].Offset + (ulong)entries[i - 1].Length : value - 1;
            entries[i] = entries[i] with { Offset = offset };
        }

        return entries;
    }

    private static ulong ReadVarint(ReadOnlySpan<byte> bytes, ref int position)
    {
        ulong value = 0;
        for (var shift = 0; shift < 64; shift += 7)
        {
            if (position >= bytes.Length)
            {
                throw new PmTilesFormatException("A directory of the archive is truncated.");
            }

            var b = bytes[position++];
            value |= (ulong)(b & 0x7F) << shift;
            if (b < 0x80)
            {
                return value;
            }
        }

        throw new PmTilesFormatException("A directory of the archive is damaged.");
    }

    private static byte[]? Decompress(byte[] bytes, PmTilesCompression compression, int maxBytes)
    {
        if (compression is PmTilesCompression.None)
        {
            return bytes.Length > maxBytes ? null : bytes;
        }

        using var input = new MemoryStream(bytes, writable: false);
        using Stream stream = compression switch
        {
            PmTilesCompression.Gzip => new GZipStream(input, CompressionMode.Decompress),
            PmTilesCompression.Brotli => new BrotliStream(input, CompressionMode.Decompress),
            PmTilesCompression.Zstd => new DecompressionStream(input),
            _ => throw new PmTilesFormatException($"The archive's compression ({compression}) is not supported."),
        };

        using var output = new MemoryStream(Math.Min(maxBytes, bytes.Length * 4));
        var buffer = new byte[CopyBufferSize];
        try
        {
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + read > maxBytes)
                {
                    return null;
                }

                output.Write(buffer, 0, read);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or ZstdException)
        {
            throw new PmTilesFormatException("Part of the archive could not be decompressed.", ex);
        }

        return output.ToArray();
    }

    private static (int X, int Y) HilbertToXy(int zoom, ulong position)
    {
        var n = 1L << zoom;
        long x = 0;
        long y = 0;
        var t = (long)position;
        for (long s = 1; s < n; s *= 2)
        {
            var rx = 1 & (t / 2);
            var ry = 1 & (t ^ rx);
            if (ry == 0)
            {
                if (rx == 1)
                {
                    x = s - 1 - x;
                    y = s - 1 - y;
                }

                (x, y) = (y, x);
            }

            x += s * rx;
            y += s * ry;
            t /= 4;
        }

        return ((int)x, (int)y);
    }
}
