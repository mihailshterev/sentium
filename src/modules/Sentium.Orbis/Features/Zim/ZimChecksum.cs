using System.Buffers;
using System.Security.Cryptography;

namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// Every ZIM file ends with the MD5 of everything before it (at <see cref="ZimHeader.ChecksumPosition"/>), so a book can
/// be checked for bit rot or truncation without any external checksum.
/// </summary>
internal static class ZimChecksum
{
    private const int BufferSize = 1024 * 1024;
    private const int Md5Length = 16;

    /// <param name="progress">Receives the number of bytes hashed so far.</param>
    /// <returns><see langword="true"/> when the stored checksum matches the file's content.</returns>
    /// <exception cref="ZimFormatException">The file has no readable header or checksum.</exception>
    public static async Task<bool> VerifyAsync(string path, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan | FileOptions.Asynchronous);

        var headerBytes = new byte[ZimHeader.Size];
        await stream.ReadExactlyAsync(headerBytes, ct);
        var header = ZimHeader.Parse(headerBytes);

        var checksumPosition = (long)header.ChecksumPosition;
        if (checksumPosition <= 0 || checksumPosition + Md5Length > stream.Length)
        {
            throw new ZimFormatException("The ZIM checksum is missing; the file is truncated.");
        }

        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        md5.AppendData(headerBytes);

        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            var remaining = checksumPosition - headerBytes.Length;
            while (remaining > 0)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), ct);
                if (read == 0)
                {
                    throw new ZimFormatException("Unexpected end of file while verifying the checksum.");
                }

                md5.AppendData(buffer, 0, read);
                remaining -= read;
                progress?.Report(checksumPosition - remaining);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        var stored = new byte[Md5Length];
        await stream.ReadExactlyAsync(stored, ct);

        return CryptographicOperations.FixedTimeEquals(md5.GetHashAndReset(), stored);
    }
}
