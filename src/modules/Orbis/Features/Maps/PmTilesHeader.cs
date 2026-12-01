using System.Buffers.Binary;
using System.Text;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// The fixed 127-byte header of a PMTiles v3 archive: enough to list a map (zoom range, bounds, tile type), and where
/// its directories and tiles are for <see cref="PmTilesArchive"/>.
/// </summary>
internal sealed record PmTilesHeader(
    PmTilesTileType TileType,
    PmTilesCompression InternalCompression,
    PmTilesCompression TileCompression,
    ulong RootDirectoryOffset,
    ulong RootDirectoryLength,
    ulong LeafDirectoryOffset,
    ulong TileDataOffset,
    int MinZoom,
    int MaxZoom,
    double MinLongitude,
    double MinLatitude,
    double MaxLongitude,
    double MaxLatitude,
    int CenterZoom,
    double CenterLongitude,
    double CenterLatitude)
{
    public const int Size = 127;

    private const string Magic = "PMTiles";
    private const byte SupportedVersion = 3;
    private const double CoordinateScale = 10_000_000d;

    /// <returns><see langword="null"/> when the bytes are not a PMTiles v3 header.</returns>
    public static PmTilesHeader? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Size || Encoding.ASCII.GetString(bytes[..7]) != Magic || bytes[7] != SupportedVersion)
        {
            return null;
        }

        return new PmTilesHeader(
            TileType: Enum.IsDefined((PmTilesTileType)bytes[99]) ? (PmTilesTileType)bytes[99] : PmTilesTileType.Unknown,
            InternalCompression: Compression(bytes[97]),
            TileCompression: Compression(bytes[98]),
            RootDirectoryOffset: BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]),
            RootDirectoryLength: BinaryPrimitives.ReadUInt64LittleEndian(bytes[16..]),
            LeafDirectoryOffset: BinaryPrimitives.ReadUInt64LittleEndian(bytes[40..]),
            TileDataOffset: BinaryPrimitives.ReadUInt64LittleEndian(bytes[56..]),
            MinZoom: bytes[100],
            MaxZoom: bytes[101],
            MinLongitude: Coordinate(bytes[102..]),
            MinLatitude: Coordinate(bytes[106..]),
            MaxLongitude: Coordinate(bytes[110..]),
            MaxLatitude: Coordinate(bytes[114..]),
            CenterZoom: bytes[118],
            CenterLongitude: Coordinate(bytes[119..]),
            CenterLatitude: Coordinate(bytes[123..]));
    }

    public static async Task<PmTilesHeader?> ReadAsync(string path, CancellationToken ct = default)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, Size, FileOptions.Asynchronous);
        var buffer = new byte[Size];
        var read = await stream.ReadAtLeastAsync(buffer, Size, throwOnEndOfStream: false, ct);
        return read < Size ? null : Parse(buffer);
    }

    private static PmTilesCompression Compression(byte value)
        => Enum.IsDefined((PmTilesCompression)value) ? (PmTilesCompression)value : PmTilesCompression.Unknown;

    private static double Coordinate(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadInt32LittleEndian(bytes) / CoordinateScale;
}
