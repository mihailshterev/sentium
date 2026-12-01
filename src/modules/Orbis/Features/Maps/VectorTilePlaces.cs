using System.Text;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// Reads the named points of the <c>places</c> layer (Protomaps basemap schema: countries, regions, cities, towns,
/// villages, neighbourhoods) from a Mapbox Vector Tile, skipping every other layer undecoded. A small protobuf reader;
/// no library.
/// </summary>
internal static class VectorTilePlaces
{
    public const string LayerName = "places";

    private const int WireVarint = 0;
    private const int Wire64Bit = 1;
    private const int WireBytes = 2;
    private const int Wire32Bit = 5;
    private const int PointType = 1;
    private const int MoveTo = 1;
    private const int DefaultExtent = 4096;

    /// <exception cref="PmTilesFormatException">The tile is damaged.</exception>
    public static IReadOnlyList<TilePlace> Read(ReadOnlySpan<byte> tile)
    {
        try
        {
            var reader = new Reader(tile);
            while (!reader.Done)
            {
                var (field, wire) = reader.Tag();
                if (field == 3 && wire == WireBytes)
                {
                    var (start, length) = reader.Bytes();
                    var layer = tile.Slice(start, length);
                    if (LayerNameOf(layer) == LayerName)
                    {
                        return ReadLayer(layer);
                    }
                }
                else
                {
                    reader.Skip(wire);
                }
            }

            return [];
        }
        catch (Exception ex) when (ex is IndexOutOfRangeException or ArgumentOutOfRangeException or OverflowException)
        {
            throw new PmTilesFormatException("A map tile is damaged.", ex);
        }
    }

    private static string? LayerNameOf(ReadOnlySpan<byte> layer)
    {
        var reader = new Reader(layer);
        while (!reader.Done)
        {
            var (field, wire) = reader.Tag();
            if (field == 1 && wire == WireBytes)
            {
                return reader.String();
            }

            reader.Skip(wire);
        }

        return null;
    }

    private static List<TilePlace> ReadLayer(ReadOnlySpan<byte> layer)
    {
        var keys = new List<string>();
        var values = new List<object?>();
        var features = new List<(int Start, int Length)>();
        var extent = DefaultExtent;

        var reader = new Reader(layer);
        while (!reader.Done)
        {
            var (field, wire) = reader.Tag();
            switch (field)
            {
                case 2 when wire == WireBytes:
                    features.Add(reader.Bytes());
                    break;
                case 3 when wire == WireBytes:
                    keys.Add(reader.String());
                    break;
                case 4 when wire == WireBytes:
                    var (start, length) = reader.Bytes();
                    values.Add(ReadValue(layer.Slice(start, length)));
                    break;
                case 5 when wire == WireVarint:
                    extent = (int)Math.Clamp(reader.Varint(), 1, int.MaxValue);
                    break;
                default:
                    reader.Skip(wire);
                    break;
            }
        }

        var places = new List<TilePlace>(features.Count);
        foreach (var (start, length) in features)
        {
            var place = ReadFeature(layer.Slice(start, length), keys, values, extent);
            if (place is not null)
            {
                places.Add(place);
            }
        }

        return places;
    }

    private static TilePlace? ReadFeature(ReadOnlySpan<byte> feature, List<string> keys, List<object?> values, int extent)
    {
        var type = 0;
        (int Start, int Length) tags = default;
        (int Start, int Length) geometry = default;

        var reader = new Reader(feature);
        while (!reader.Done)
        {
            var (field, wire) = reader.Tag();
            switch (field)
            {
                case 2 when wire == WireBytes:
                    tags = reader.Bytes();
                    break;
                case 3 when wire == WireVarint:
                    type = (int)reader.Varint();
                    break;
                case 4 when wire == WireBytes:
                    geometry = reader.Bytes();
                    break;
                default:
                    reader.Skip(wire);
                    break;
            }
        }

        if (type != PointType || geometry.Length == 0)
        {
            return null;
        }

        string? name = null;
        string? nameEn = null;
        string? kind = null;
        string? kindDetail = null;
        string? wikidata = null;
        var populationRank = 0;

        var tagReader = new Reader(feature.Slice(tags.Start, tags.Length));
        while (!tagReader.Done)
        {
            var keyIndex = tagReader.Varint();
            if (tagReader.Done)
            {
                break;
            }

            var valueIndex = tagReader.Varint();
            if (keyIndex >= (ulong)keys.Count || valueIndex >= (ulong)values.Count)
            {
                continue;
            }

            var value = values[(int)valueIndex];
            switch (keys[(int)keyIndex])
            {
                case "name":
                    name = value as string;
                    break;
                case "name:en":
                    nameEn = value as string;
                    break;
                case "kind":
                    kind = value as string;
                    break;
                case "kind_detail":
                    kindDetail = value as string;
                    break;
                case "wikidata":
                    wikidata = value as string;
                    break;
                case "population_rank":
                    populationRank = value is long rank ? (int)Math.Clamp(rank, 0, 100) : 0;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(nameEn))
        {
            return null;
        }

        var point = new Reader(feature.Slice(geometry.Start, geometry.Length));
        var command = point.Varint();
        if ((command & 7) != MoveTo || command >> 3 == 0)
        {
            return null;
        }

        var x = Zigzag(point.Varint());
        var y = Zigzag(point.Varint());
        return new TilePlace((name ?? nameEn)!.Trim(), nameEn?.Trim(), kind ?? string.Empty, kindDetail, populationRank, wikidata, x, y, extent);
    }

    private static object? ReadValue(ReadOnlySpan<byte> value)
    {
        object? result = null;
        var reader = new Reader(value);
        while (!reader.Done)
        {
            var (field, wire) = reader.Tag();
            switch (field)
            {
                case 1 when wire == WireBytes:
                    result = reader.String();
                    break;
                case 4 or 5 when wire == WireVarint:
                    result = (long)reader.Varint();
                    break;
                case 6 when wire == WireVarint:
                    result = (long)Zigzag(reader.Varint());
                    break;
                default:
                    reader.Skip(wire);
                    break;
            }
        }

        return result;
    }

    private static int Zigzag(ulong value) => (int)((long)(value >> 1) ^ -(long)(value & 1));

    /// <summary>
    /// Positions are relative to the span the reader was made from.
    /// </summary>
    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        private readonly ReadOnlySpan<byte> bytes = bytes;
        private int position;

        public readonly bool Done => position >= bytes.Length;

        public (int Field, int Wire) Tag()
        {
            var key = Varint();
            return ((int)(key >> 3), (int)(key & 7));
        }

        public ulong Varint()
        {
            ulong value = 0;
            for (var shift = 0; shift < 64; shift += 7)
            {
                var b = bytes[position++];
                value |= (ulong)(b & 0x7F) << shift;
                if (b < 0x80)
                {
                    return value;
                }
            }

            throw new PmTilesFormatException("A map tile is damaged.");
        }

        public (int Start, int Length) Bytes()
        {
            var length = Varint();
            if (length > (ulong)(bytes.Length - position))
            {
                throw new PmTilesFormatException("A map tile is damaged.");
            }

            var start = position;
            position += (int)length;
            return (start, (int)length);
        }

        public string String()
        {
            var (start, length) = Bytes();
            return Encoding.UTF8.GetString(bytes.Slice(start, length));
        }

        public void Skip(int wire)
        {
            switch (wire)
            {
                case WireVarint:
                    Varint();
                    break;
                case Wire64Bit:
                    Advance(8);
                    break;
                case WireBytes:
                    Bytes();
                    break;
                case Wire32Bit:
                    Advance(4);
                    break;
                default:
                    throw new PmTilesFormatException("A map tile is damaged.");
            }
        }

        private void Advance(int count)
        {
            if (count > bytes.Length - position)
            {
                throw new PmTilesFormatException("A map tile is damaged.");
            }

            position += count;
        }
    }
}
