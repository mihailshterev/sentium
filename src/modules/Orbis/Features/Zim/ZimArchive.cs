using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// Read-only access to a ZIM archive (openZIM format, major versions 5 and 6). Reads are positional, so one instance
/// can serve concurrent callers. Only the header, MIME list and cluster pointers are loaded up front: a full Wikipedia
/// has tens of millions of entries, so directory entries are read on demand.
/// </summary>
internal sealed partial class ZimArchive : IDisposable
{
    private const int MaxRedirectHops = 16;
    private const int InitialEntryReadSize = 512;
    private const int MaxEntrySize = 64 * 1024;
    private const int MaxMimeListSize = 64 * 1024;
    private const int CachedClusters = 8;

    private const ushort RedirectMimeType = 0xFFFF;
    private const ushort LinkTargetMimeType = 0xFFFE;
    private const ushort DeletedMimeType = 0xFFFD;

    private readonly SafeFileHandle handle;
    private readonly ulong[] clusterOffsets;
    private readonly Lock cacheLock = new();
    private readonly LinkedList<(uint Number, ZimCluster Cluster)> clusterCache = new();

    private ZimArchive(string path, SafeFileHandle handle)
    {
        FilePath = path;
        this.handle = handle;
        FileSize = RandomAccess.GetLength(handle);

        Span<byte> headerBytes = stackalloc byte[ZimHeader.Size];
        ReadExactly(headerBytes, 0);
        Header = ZimHeader.Parse(headerBytes);

        if (Header.ChecksumPosition > (ulong)FileSize || Header.ClusterPointerPosition > (ulong)FileSize
            || Header.PathPointerPosition > (ulong)FileSize || Header.MimeListPosition > (ulong)FileSize)
        {
            throw new ZimFormatException("The ZIM header points past the end of the file; the file is truncated.");
        }

        // The pointer lists must fit in the file: a crafted header could otherwise ask for gigabytes of memory.
        if ((ulong)Header.ClusterCount * sizeof(ulong) > (ulong)FileSize - Header.ClusterPointerPosition
            || (ulong)Header.EntryCount * sizeof(ulong) > (ulong)FileSize - Header.PathPointerPosition)
        {
            throw new ZimFormatException("The ZIM header claims more entries or clusters than the file can hold.");
        }

        MimeTypes = ReadMimeTypes();
        clusterOffsets = ReadClusterOffsets();
    }

    public string FilePath { get; }

    public long FileSize { get; }

    public ZimHeader Header { get; }

    public IReadOnlyList<string> MimeTypes { get; }

    /// <summary>
    /// The namespace that holds articles: <c>C</c> in ZIM 6.1+, <c>A</c> before.
    /// </summary>
    public char ContentNamespace => Header.UsesNewNamespaceScheme ? 'C' : 'A';

    /// <exception cref="ZimFormatException">The file is not a readable ZIM archive.</exception>
    public static ZimArchive Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.RandomAccess);
        try
        {
            return new ZimArchive(path, handle);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public string? GetMimeType(ZimDirectoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return entry.Kind == ZimEntryKind.Content && entry.MimeTypeIndex < MimeTypes.Count ? MimeTypes[entry.MimeTypeIndex] : null;
    }

    public ZimDirectoryEntry ReadEntry(uint index)
    {
        if (index >= Header.EntryCount)
        {
            throw new ZimFormatException($"Entry {index} is outside an archive of {Header.EntryCount} entries.");
        }

        Span<byte> pointer = stackalloc byte[sizeof(ulong)];
        ReadExactly(pointer, (long)(Header.PathPointerPosition + (index * (ulong)sizeof(ulong))));
        return ReadEntryAt(index, (long)BinaryPrimitives.ReadUInt64LittleEndian(pointer));
    }

    /// <summary>
    /// Binary search over the path-ordered entry list; <see langword="null"/> when no entry has that path.
    /// </summary>
    public ZimDirectoryEntry? FindEntry(char ns, string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var target = Encoding.UTF8.GetBytes(path);
        long low = 0;
        long high = (long)Header.EntryCount - 1;

        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            var entry = ReadEntry((uint)middle);

            var comparison = ((byte)entry.Namespace).CompareTo((byte)ns);
            if (comparison == 0)
            {
                comparison = Encoding.UTF8.GetBytes(entry.Path).AsSpan().SequenceCompareTo(target);
            }

            if (comparison == 0)
            {
                return entry;
            }

            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return null;
    }

    /// <summary>
    /// Follows redirects to the content entry they lead to; <see langword="null"/> for placeholders and redirect loops.
    /// </summary>
    public ZimDirectoryEntry? Resolve(ZimDirectoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var current = entry;
        for (var hop = 0; hop < MaxRedirectHops; hop++)
        {
            switch (current.Kind)
            {
                case ZimEntryKind.Content:
                    return current;
                case ZimEntryKind.Redirect:
                    current = ReadEntry(current.RedirectIndex);
                    break;
                default:
                    return null;
            }
        }

        return null;
    }

    /// <summary>
    /// The entry's content, following redirects; <see langword="null"/> when it resolves to nothing.
    /// </summary>
    public ReadOnlyMemory<byte>? ReadContent(ZimDirectoryEntry entry)
    {
        var content = Resolve(entry);
        return content is null ? null : ReadBlob(content.ClusterNumber, content.BlobNumber);
    }

    public ReadOnlyMemory<byte> ReadBlob(uint clusterNumber, uint blobNumber)
    {
        var (start, end) = ClusterRange(clusterNumber);

        Span<byte> info = stackalloc byte[1];
        ReadExactly(info, start);

        // An uncompressed cluster can be large (images, video), so only its offsets and the one blob are read.
        return ZimCluster.IsCompressed(info[0])
            ? GetCluster(clusterNumber).GetBlob(blobNumber)
            : ReadUncompressedBlob(start + 1, end, ZimCluster.OffsetSize(info[0]), blobNumber);
    }

    public void Dispose() => handle.Dispose();

    /// <summary>
    /// Reads and decompresses a whole cluster without touching the shared cache (bulk walks visit each cluster once).
    /// </summary>
    internal ZimCluster ReadCluster(uint clusterNumber)
    {
        var (start, end) = ClusterRange(clusterNumber);
        var length = end - start;
        if (length is < 1 or > int.MaxValue)
        {
            throw new ZimFormatException($"Cluster {clusterNumber} has an invalid size.");
        }

        if (length > ZimCluster.MaxClusterBytes)
        {
            throw new ZimFormatException($"Cluster {clusterNumber} is larger than any normal ZIM cluster.");
        }

        var raw = new byte[length];
        ReadExactly(raw, start);
        return ZimCluster.Decompress(raw[0], raw.AsSpan(1));
    }

    private ZimCluster GetCluster(uint clusterNumber)
    {
        lock (cacheLock)
        {
            for (var node = clusterCache.First; node is not null; node = node.Next)
            {
                if (node.Value.Number == clusterNumber)
                {
                    clusterCache.Remove(node);
                    clusterCache.AddFirst(node);
                    return node.Value.Cluster;
                }
            }
        }

        var cluster = ReadCluster(clusterNumber);

        lock (cacheLock)
        {
            clusterCache.AddFirst((clusterNumber, cluster));
            while (clusterCache.Count > CachedClusters)
            {
                clusterCache.RemoveLast();
            }
        }

        return cluster;
    }

    private ReadOnlyMemory<byte> ReadUncompressedBlob(long dataStart, long dataEnd, int offsetSize, uint blobNumber)
    {
        Span<byte> offsets = stackalloc byte[2 * sizeof(ulong)];
        var pair = offsets[..(2 * offsetSize)];
        ReadExactly(pair, dataStart + (blobNumber * (long)offsetSize));

        var start = ReadOffset(pair, offsetSize);
        var end = ReadOffset(pair[offsetSize..], offsetSize);
        if (end < start || dataStart + (long)end > dataEnd || end - start > ZimCluster.MaxClusterBytes)
        {
            throw new ZimFormatException("An uncompressed cluster's blob offsets are damaged or too large.");
        }

        var blob = new byte[end - start];
        ReadExactly(blob, dataStart + (long)start);
        return blob;
    }

    private (long Start, long End) ClusterRange(uint clusterNumber)
    {
        if (clusterNumber >= clusterOffsets.Length)
        {
            throw new ZimFormatException($"Cluster {clusterNumber} is outside an archive of {clusterOffsets.Length} clusters.");
        }

        var start = (long)clusterOffsets[clusterNumber];
        var end = clusterNumber + 1 < clusterOffsets.Length
            ? (long)clusterOffsets[clusterNumber + 1]
            : (long)Header.ChecksumPosition;

        if (end <= start || end > FileSize)
        {
            throw new ZimFormatException($"Cluster {clusterNumber} has an invalid position.");
        }

        return (start, end);
    }

    private ZimDirectoryEntry ReadEntryAt(uint index, long position)
    {
        for (var size = InitialEntryReadSize; size <= MaxEntrySize; size *= 2)
        {
            var available = (int)Math.Min(size, FileSize - position);
            if (available <= 0)
            {
                break;
            }

            var buffer = new byte[available];
            ReadExactly(buffer, position);

            if (TryParseEntry(index, buffer, out var entry))
            {
                return entry;
            }

            if (available < size)
            {
                break;
            }
        }

        throw new ZimFormatException($"Directory entry {index} is damaged.");
    }

    private static bool TryParseEntry(uint index, ReadOnlySpan<byte> buffer, out ZimDirectoryEntry entry)
    {
        entry = null!;
        if (buffer.Length < 8)
        {
            return false;
        }

        var mime = BinaryPrimitives.ReadUInt16LittleEndian(buffer);
        var ns = (char)buffer[3];

        var (kind, fixedSize) = mime switch
        {
            RedirectMimeType => (ZimEntryKind.Redirect, 12),
            LinkTargetMimeType or DeletedMimeType => (ZimEntryKind.Placeholder, 8),
            _ => (ZimEntryKind.Content, 16),
        };

        if (buffer.Length < fixedSize)
        {
            return false;
        }

        var strings = buffer[fixedSize..];
        var pathEnd = strings.IndexOf((byte)0);
        if (pathEnd < 0)
        {
            return false;
        }

        var titleBytes = strings[(pathEnd + 1)..];
        var titleEnd = titleBytes.IndexOf((byte)0);
        if (titleEnd < 0)
        {
            return false;
        }

        var path = Encoding.UTF8.GetString(strings[..pathEnd]);
        var title = titleEnd == 0 ? path : Encoding.UTF8.GetString(titleBytes[..titleEnd]);

        entry = new ZimDirectoryEntry(
            index,
            kind,
            kind == ZimEntryKind.Content ? mime : (ushort)0,
            ns,
            path,
            title,
            kind == ZimEntryKind.Content ? BinaryPrimitives.ReadUInt32LittleEndian(buffer[8..]) : 0,
            kind == ZimEntryKind.Content ? BinaryPrimitives.ReadUInt32LittleEndian(buffer[12..]) : 0,
            kind == ZimEntryKind.Redirect ? BinaryPrimitives.ReadUInt32LittleEndian(buffer[8..]) : 0);
        return true;
    }

    private string[] ReadMimeTypes()
    {
        var start = (long)Header.MimeListPosition;
        var buffer = new byte[(int)Math.Min(MaxMimeListSize, FileSize - start)];
        ReadExactly(buffer, start);

        var types = new List<string>();
        var span = buffer.AsSpan();
        while (true)
        {
            var end = span.IndexOf((byte)0);
            if (end < 0)
            {
                throw new ZimFormatException("The MIME type list is not terminated.");
            }

            if (end == 0)
            {
                return [.. types];
            }

            types.Add(Encoding.UTF8.GetString(span[..end]));
            span = span[(end + 1)..];
        }
    }

    private ulong[] ReadClusterOffsets()
    {
        var count = (int)Header.ClusterCount;
        var bytes = new byte[count * sizeof(ulong)];
        ReadExactly(bytes, (long)Header.ClusterPointerPosition);

        var offsets = new ulong[count];
        for (var i = 0; i < count; i++)
        {
            offsets[i] = BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(i * sizeof(ulong)));
        }

        return offsets;
    }

    private static ulong ReadOffset(ReadOnlySpan<byte> bytes, int offsetSize) => offsetSize == sizeof(ulong)
        ? BinaryPrimitives.ReadUInt64LittleEndian(bytes)
        : BinaryPrimitives.ReadUInt32LittleEndian(bytes);

    private void ReadExactly(Span<byte> buffer, long position)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var n = RandomAccess.Read(handle, buffer[read..], position + read);
            if (n == 0)
            {
                throw new ZimFormatException("Unexpected end of file; the ZIM archive is truncated.");
            }

            read += n;
        }
    }
}
