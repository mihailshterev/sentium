using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Sentium.Tests.Unit.Modules.Orbis;

/// <summary>
/// Writes small PMTiles v3 archives of gzip-compressed vector tiles whose <c>places</c> layer holds the given points
/// (plus a <c>water</c> layer, which readers must skip). With <see cref="UseLeafDirectory"/> the tile entries sit in a
/// leaf directory the root points to, as in large real archives.
/// </summary>
internal sealed class TestMapBuilder
{
    private const int Extent = 4096;

    private readonly SortedDictionary<ulong, List<Place>> tiles = [];

    public bool UseLeafDirectory { get; init; }

    public TestMapBuilder AddPlace(int z, int x, int y, string name, string kind, string? nameEn = null, string? kindDetail = null, int populationRank = 0, int tileX = Extent / 2, int tileY = Extent / 2)
    {
        var id = TileId(z, x, y);
        if (!tiles.TryGetValue(id, out var places))
        {
            tiles[id] = places = [];
        }

        places.Add(new Place(name, nameEn, kind, kindDetail, populationRank, tileX, tileY));
        return this;
    }

    public byte[] Build()
    {
        var data = new MemoryStream();
        var entries = new List<(ulong Id, ulong Offset, int Length)>();
        foreach (var (id, places) in tiles)
        {
            var tile = Gzip(Tile(places));
            entries.Add((id, (ulong)data.Length, tile.Length));
            data.Write(tile);
        }

        byte[] root;
        byte[] leaves = [];
        var tileEntries = Directory(entries.Select(e => (e.Id, e.Offset, e.Length, RunLength: 1u)));
        if (UseLeafDirectory)
        {
            leaves = Gzip(tileEntries);
            root = Gzip(Directory([(entries[0].Id, 0UL, leaves.Length, 0u)]));
        }
        else
        {
            root = Gzip(tileEntries);
        }

        var header = new byte[127];
        Encoding.ASCII.GetBytes("PMTiles").CopyTo(header, 0);
        header[7] = 3;
        var rootOffset = 127UL;
        var leafOffset = rootOffset + (ulong)root.Length;
        var dataOffset = leafOffset + (ulong)leaves.Length;
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(8), rootOffset);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(16), (ulong)root.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(24), dataOffset + (ulong)data.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(40), leafOffset);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(48), (ulong)leaves.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(56), dataOffset);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(64), (ulong)data.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(72), (ulong)entries.Count);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(80), (ulong)entries.Count);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(88), (ulong)entries.Count);
        header[96] = 1;
        header[97] = 2;
        header[98] = 2;
        header[99] = 1;
        header[100] = 0;
        header[101] = 15;

        return [.. header, .. root, .. leaves, .. data.ToArray()];
    }

    /// <summary>
    /// The PMTiles tile id: tiles of lower zooms first, then the position along zoom z's Hilbert curve.
    /// </summary>
    public static ulong TileId(int z, int x, int y)
    {
        ulong first = 0;
        for (var level = 0; level < z; level++)
        {
            first += 1UL << (2 * level);
        }

        long n = 1L << z;
        long tx = x;
        long ty = y;
        ulong d = 0;
        for (var s = n / 2; s > 0; s /= 2)
        {
            var rx = (tx & s) > 0 ? 1L : 0L;
            var ry = (ty & s) > 0 ? 1L : 0L;
            d += (ulong)(s * s * ((3 * rx) ^ ry));
            if (ry == 0)
            {
                if (rx == 1)
                {
                    tx = s - 1 - tx;
                    ty = s - 1 - ty;
                }

                (tx, ty) = (ty, tx);
            }
        }

        return first + d;
    }

    /// <summary>
    /// A vector tile: a water layer with one polygon, then the places layer.
    /// </summary>
    public static byte[] Tile(IReadOnlyList<Place> places)
    {
        var water = Concat(
            StringField(1, "water"),
            BytesField(2, Concat(Varint(3 << 3), Varint(3), Packed(4, [9, 0, 0, 26, 8, 0, 0, 8, 15]))),
            Varint(5 << 3),
            Varint(Extent));

        var keys = new List<string>();
        var values = new List<object>();
        int Key(string key) => Index(keys, key);
        int Value(object value) => Index(values, value);

        var features = new List<byte[]>();
        foreach (var place in places)
        {
            var tags = new List<ulong> { (ulong)Key("name"), (ulong)Value(place.Name), (ulong)Key("kind"), (ulong)Value(place.Kind) };
            if (place.NameEn is not null)
            {
                tags.AddRange([(ulong)Key("name:en"), (ulong)Value(place.NameEn)]);
            }

            if (place.KindDetail is not null)
            {
                tags.AddRange([(ulong)Key("kind_detail"), (ulong)Value(place.KindDetail)]);
            }

            tags.AddRange([(ulong)Key("population_rank"), (ulong)Value((long)place.PopulationRank)]);
            features.Add(Concat(
                Packed(2, tags),
                Varint(3 << 3),
                Varint(1),
                Packed(4, [9, Zigzag(place.TileX), Zigzag(place.TileY)])));
        }

        var layer = Concat(
            [
                StringField(1, "places"),
                .. features.Select(f => BytesField(2, f)),
                .. keys.Select(k => StringField(3, k)),
                .. values.Select(v => BytesField(4, v is string text ? StringField(1, text) : Concat(Varint(4 << 3), Varint((ulong)(long)v)))),
                Varint(5 << 3),
                Varint(Extent),
            ]);

        return Concat(BytesField(3, water), BytesField(3, layer));
    }

    private static int Index<T>(List<T> list, T item)
        where T : notnull
    {
        var index = list.IndexOf(item);
        if (index >= 0)
        {
            return index;
        }

        list.Add(item);
        return list.Count - 1;
    }

    private static byte[] Directory(IEnumerable<(ulong Id, ulong Offset, int Length, uint RunLength)> entries)
    {
        var list = entries.ToList();
        var bytes = new List<byte>(Varint((ulong)list.Count));
        ulong last = 0;
        foreach (var entry in list)
        {
            bytes.AddRange(Varint(entry.Id - last));
            last = entry.Id;
        }

        bytes.AddRange(list.SelectMany(e => Varint(e.RunLength)));
        bytes.AddRange(list.SelectMany(e => Varint((ulong)e.Length)));
        bytes.AddRange(list.SelectMany(e => Varint(e.Offset + 1)));
        return [.. bytes];
    }

    private static byte[] Gzip(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest))
        {
            gzip.Write(bytes);
        }

        return output.ToArray();
    }

    private static ulong Zigzag(int value) => (ulong)((value << 1) ^ (value >> 31));

    private static byte[] Varint(ulong value)
    {
        var bytes = new List<byte>();
        while (value >= 0x80)
        {
            bytes.Add((byte)(value | 0x80));
            value >>= 7;
        }

        bytes.Add((byte)value);
        return [.. bytes];
    }

    private static byte[] BytesField(int field, byte[] payload) => Concat(Varint((ulong)((field << 3) | 2)), Varint((ulong)payload.Length), payload);

    private static byte[] StringField(int field, string text) => BytesField(field, Encoding.UTF8.GetBytes(text));

    private static byte[] Packed(int field, IEnumerable<ulong> values) => BytesField(field, [.. values.SelectMany(Varint)]);

    private static byte[] Concat(params byte[][] parts) => [.. parts.SelectMany(p => p)];

    internal sealed record Place(string Name, string? NameEn, string Kind, string? KindDetail, int PopulationRank, int TileX, int TileY);
}
