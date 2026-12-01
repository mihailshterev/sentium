using System.Buffers.Binary;
using ZstdSharp;

namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// A decompressed cluster: a table of blob offsets followed by the blobs themselves. The first offset doubles as the
/// table's size, so the blob count is <c>firstOffset / offsetSize - 1</c>.
/// </summary>
internal sealed class ZimCluster
{
    public const byte CompressionMask = 0x0F;
    public const byte ExtendedFlag = 0x10;
    public const byte CompressionDefault = 0;
    public const byte CompressionNone = 1;
    public const byte CompressionZstd = 5;

    /// <summary>
    /// The most a single cluster may hold once decompressed. Real ZIM writers make clusters of a few megabytes; the cap
    /// stops a crafted file (a "decompression bomb") from exhausting Sentium.Web's memory.
    /// </summary>
    public const int MaxClusterBytes = 256 * 1024 * 1024;

    private const int CopyBufferSize = 81_920;

    private readonly byte[] data;
    private readonly int offsetSize;
    private readonly int blobCount;

    private ZimCluster(byte[] data, int offsetSize)
    {
        this.data = data;
        this.offsetSize = offsetSize;

        var firstOffset = ReadOffset(0);
        var size = (ulong)offsetSize;
        if (firstOffset < size || firstOffset % size != 0 || firstOffset > (ulong)data.Length)
        {
            throw new ZimFormatException("A cluster's offset table is damaged.");
        }

        blobCount = (int)(firstOffset / size) - 1;
    }

    public int BlobCount => blobCount;

    public static bool IsCompressed(byte info) => (info & CompressionMask) is not (CompressionDefault or CompressionNone);

    public static int OffsetSize(byte info) => (info & ExtendedFlag) != 0 ? sizeof(ulong) : sizeof(uint);

    /// <summary>
    /// Decompresses a whole cluster (<paramref name="payload"/> is everything after the info byte).
    /// </summary>
    /// <exception cref="ZimFormatException">The cluster is damaged, or larger than <paramref name="maxBytes"/>.</exception>
    public static ZimCluster Decompress(byte info, ReadOnlySpan<byte> payload, int maxBytes = MaxClusterBytes)
    {
        var compression = info & CompressionMask;
        var data = compression switch
        {
            CompressionDefault or CompressionNone => payload.ToArray(),
            CompressionZstd => DecompressZstd(payload, maxBytes),
            _ => throw new ZimUnsupportedCompressionException(
                $"Cluster compression {compression} is not supported (only zstd and uncompressed clusters are)."),
        };

        return new ZimCluster(data, OffsetSize(info));
    }

    public ReadOnlyMemory<byte> GetBlob(uint blobNumber)
    {
        if (blobNumber >= blobCount)
        {
            throw new ZimFormatException($"Blob {blobNumber} is outside a cluster of {blobCount} blobs.");
        }

        var start = ReadOffset((int)blobNumber);
        var end = ReadOffset((int)blobNumber + 1);
        if (end < start || end > (ulong)data.Length)
        {
            throw new ZimFormatException("A cluster's blob offsets are damaged.");
        }

        return data.AsMemory((int)start, (int)(end - start));
    }

    private static byte[] DecompressZstd(ReadOnlySpan<byte> payload, int maxBytes)
    {
        // libzim streams its clusters, so the frame header carries no content size and Decompressor.Unwrap cannot size
        // its buffer; the streaming decoder has no such need, and is read in steps so the size limit holds.
        using var input = new MemoryStream(payload.ToArray(), writable: false);
        using var zstd = new DecompressionStream(input);
        using var output = new MemoryStream(Math.Min(maxBytes, payload.Length * 4));
        var buffer = new byte[CopyBufferSize];

        try
        {
            int read;
            while ((read = zstd.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + read > maxBytes)
                {
                    throw new ZimFormatException($"A cluster decompresses to more than {maxBytes / (1024 * 1024)} MB; the file is not a normal ZIM archive.");
                }

                output.Write(buffer, 0, read);
            }
        }
        catch (ZstdException ex)
        {
            throw new ZimFormatException("A zstd cluster could not be decompressed.", ex);
        }

        return output.ToArray();
    }

    private ulong ReadOffset(int index)
    {
        var position = index * offsetSize;
        if (position + offsetSize > data.Length)
        {
            throw new ZimFormatException("A cluster's offset table is truncated.");
        }

        var span = data.AsSpan(position, offsetSize);
        return offsetSize == sizeof(ulong)
            ? BinaryPrimitives.ReadUInt64LittleEndian(span)
            : BinaryPrimitives.ReadUInt32LittleEndian(span);
    }
}
