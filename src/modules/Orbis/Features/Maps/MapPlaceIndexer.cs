using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// Reads the place names of every map file into <c>orbis.map_places</c>, so the map can be searched offline. A map
/// is indexed again when its file changes, and its rows go when the file does.
/// </summary>
internal sealed class MapPlaceIndexer(OrbisDbContext db, MapLibrary maps, TimeProvider timeProvider, ILogger<MapPlaceIndexer> logger)
{
    /// <summary>
    /// The Protomaps basemap thins place labels per zoom level, so no single zoom has them all; together, zooms 0 to
    /// 13 have practically all of them (measured on Bulgaria: all but 7 of 15,652) while skipping zooms 14 and 15,
    /// which hold over 90% of an archive's tiles.
    /// </summary>
    public const int MaxIndexZoom = 13;

    private const int BatchSize = 5_000;
    private const double DuplicateGrid = 20;

    private const string CopyCommand =
        "COPY orbis.map_places (\"MapFile\", \"Name\", \"NameEn\", \"Kind\", \"KindDetail\", \"Rank\", \"Latitude\", \"Longitude\", \"SearchText\") FROM STDIN (FORMAT BINARY)";

    /// <summary>
    /// Forgets maps that were removed, then indexes the first map that is new or changed.
    /// </summary>
    /// <returns><see langword="true"/> when there was work, so the caller looks again right away.</returns>
    public async Task<bool> IndexNextAsync(CancellationToken ct = default)
    {
        var files = maps.Files();
        var indexes = await db.MapPlaceIndexes.ToDictionaryAsync(i => i.MapFile, StringComparer.Ordinal, ct);

        var removed = indexes.Keys.Where(name => files.All(f => f.Name != name)).ToList();
        foreach (var name in removed)
        {
            await db.MapPlaces.Where(p => p.MapFile == name).ExecuteDeleteAsync(ct);
            db.MapPlaceIndexes.Remove(indexes[name]);
        }

        if (removed.Count > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        var next = files.FirstOrDefault(f => !indexes.TryGetValue(f.Name, out var index) || IsStale(index, f));
        if (next is null)
        {
            return removed.Count > 0;
        }

        await IndexAsync(next, indexes.GetValueOrDefault(next.Name), ct);
        return true;
    }

    /// <summary>
    /// Postgres keeps microseconds, the file system 100 ns ticks: compare whole seconds.
    /// </summary>
    internal static DateTimeOffset ModifiedAt(FileInfo file)
    {
        var ticks = file.LastWriteTimeUtc.Ticks;
        return new DateTimeOffset(ticks - (ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
    }

    /// <summary>
    /// The latitude and longitude of a point given in a tile's own coordinates.
    /// </summary>
    internal static (double Latitude, double Longitude) ToLatLon(int z, int x, int y, double tileX, double tileY)
    {
        var size = Math.Pow(2, z);
        var fx = (x + tileX) / size;
        var fy = Math.Clamp((y + tileY) / size, 0, 1);
        var longitude = (fx * 360) - 180;
        var latitude = Math.Atan(Math.Sinh(Math.PI * (1 - (2 * fy)))) * 180 / Math.PI;
        return (latitude, longitude);
    }

    internal static int RankOf(TilePlace place) => place.Kind switch
    {
        "country" => 100,
        "region" => 80,
        "locality" => 40 + Math.Min(place.PopulationRank, 30),
        "macrohood" => 20,
        "neighbourhood" => 10,
        _ => 0,
    };

    private static bool IsStale(MapPlaceIndex index, FileInfo file)
        => index.SizeBytes != file.Length || index.ModifiedAt != ModifiedAt(file) || index.State == MapPlaceIndexState.Running;

    private async Task IndexAsync(FileInfo file, MapPlaceIndex? index, CancellationToken ct)
    {
        if (index is null)
        {
            index = new MapPlaceIndex { MapFile = file.Name };
            db.MapPlaceIndexes.Add(index);
        }

        index.SizeBytes = file.Length;
        index.ModifiedAt = ModifiedAt(file);
        index.State = MapPlaceIndexState.Running;
        index.PlaceCount = 0;
        index.LastError = null;
        index.UpdatedAt = timeProvider.GetUtcNow();
        await db.SaveChangesAsync(ct);
        await db.MapPlaces.Where(p => p.MapFile == file.Name).ExecuteDeleteAsync(ct);

        logger.LogInformation("Reading the place names of map {MapFile}", file.Name);
        try
        {
            using var archive = PmTilesArchive.Open(file.FullName);
            if (archive.Header.TileType != PmTilesTileType.Mvt)
            {
                await FinishAsync(index, MapPlaceIndexState.Unsupported, 0, "This map is made of pictures (raster tiles), which carry no place names.", ct);
                return;
            }

            var count = await ReadPlacesAsync(archive, file.Name, ct);
            if (count == 0)
            {
                await FinishAsync(index, MapPlaceIndexState.Unsupported, 0, "This map has no place names (no \"places\" layer).", ct);
                return;
            }

            await FinishAsync(index, MapPlaceIndexState.Completed, count, null, ct);
            logger.LogInformation("Indexed {Count} places of map {MapFile}", count, file.Name);
        }
        catch (Exception ex) when (ex is PmTilesFormatException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The places of map {MapFile} could not be read", file.Name);
            await db.MapPlaces.Where(p => p.MapFile == file.Name).ExecuteDeleteAsync(ct);
            await FinishAsync(index, MapPlaceIndexState.Failed, 0, ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message, ct);
        }
    }

    /// <summary>
    /// The same place appears on many zoom levels (and in the edge buffers of neighbouring tiles); only the first is
    /// kept. Only hashes of the keys stay in memory, so a planet build (millions of places) is streamed in batches.
    /// </summary>
    private async Task<int> ReadPlacesAsync(PmTilesArchive archive, string mapFile, CancellationToken ct)
    {
        var seen = new HashSet<ulong>();
        var batch = new List<MapPlace>(BatchSize);
        var count = 0;

        // A run repeats one tile over consecutive ids (open sea); its first tile stands for all of them.
        await foreach (var entry in archive.EntriesAsync(PmTilesArchive.FirstTileId(MaxIndexZoom + 1), ct))
        {
            var tile = await archive.ReadTileAsync(entry, ct);
            if (tile is null)
            {
                continue;
            }

            var places = VectorTilePlaces.Read(tile);
            if (places.Count == 0)
            {
                continue;
            }

            var (z, x, y) = PmTilesArchive.ToZxy(entry.TileId);
            foreach (var place in places)
            {
                var (latitude, longitude) = ToLatLon(z, x, y, (double)place.X / place.Extent, (double)place.Y / place.Extent);
                if (!seen.Add(DuplicateKey(place, latitude, longitude)))
                {
                    continue;
                }

                batch.Add(ToEntity(mapFile, place, latitude, longitude));
                if (batch.Count == BatchSize)
                {
                    count += await InsertAsync(batch, ct);
                    batch.Clear();
                }
            }
        }

        return count + await InsertAsync(batch, ct);
    }

    private static ulong DuplicateKey(TilePlace place, double latitude, double longitude)
    {
        var key = string.IsNullOrEmpty(place.Wikidata)
            ? $"{place.Kind}|{place.Name}|{Math.Round(latitude * DuplicateGrid)}|{Math.Round(longitude * DuplicateGrid)}"
            : $"wikidata|{place.Wikidata}";
        return Fnv1a64(key);
    }

    /// <summary>
    /// A stable 64-bit hash: with a few million places a collision (which would drop one place) is a one-in-a-million
    /// chance, where <see cref="string.GetHashCode()"/>'s 32 bits would drop thousands.
    /// </summary>
    private static ulong Fnv1a64(string text)
    {
        const ulong offsetBasis = 14695981039346656037;
        const ulong prime = 1099511628211;

        var hash = offsetBasis;
        foreach (var c in text)
        {
            hash = (hash ^ c) * prime;
        }

        return hash;
    }

    private static MapPlace ToEntity(string mapFile, TilePlace place, double latitude, double longitude)
    {
        var nameEn = string.IsNullOrWhiteSpace(place.NameEn) || place.NameEn == place.Name ? null : place.NameEn;
        return new MapPlace
        {
            MapFile = mapFile,
            Name = Clip(place.Name),
            NameEn = nameEn is null ? null : Clip(nameEn),
            Kind = ClipKind(place.Kind),
            KindDetail = place.KindDetail is null ? null : ClipKind(place.KindDetail),
            Rank = RankOf(place),
            Latitude = latitude,
            Longitude = longitude,
            SearchText = PlaceNames.SearchText(place.Name, nameEn),
        };
    }

    private async Task<int> InsertAsync(List<MapPlace> places, CancellationToken ct)
    {
        if (places.Count == 0)
        {
            return 0;
        }

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            var connection = (NpgsqlConnection)db.Database.GetDbConnection();
            await using var writer = await connection.BeginBinaryImportAsync(CopyCommand, ct);
            foreach (var place in places)
            {
                await writer.StartRowAsync(ct);
                await writer.WriteAsync(place.MapFile, NpgsqlDbType.Varchar, ct);
                await writer.WriteAsync(place.Name, NpgsqlDbType.Varchar, ct);
                await WriteNullableAsync(writer, place.NameEn, ct);
                await writer.WriteAsync(place.Kind, NpgsqlDbType.Varchar, ct);
                await WriteNullableAsync(writer, place.KindDetail, ct);
                await writer.WriteAsync(place.Rank, NpgsqlDbType.Integer, ct);
                await writer.WriteAsync(place.Latitude, NpgsqlDbType.Double, ct);
                await writer.WriteAsync(place.Longitude, NpgsqlDbType.Double, ct);
                await writer.WriteAsync(place.SearchText, NpgsqlDbType.Text, ct);
            }

            await writer.CompleteAsync(ct);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        return places.Count;
    }

    private static async Task WriteNullableAsync(NpgsqlBinaryImporter writer, string? value, CancellationToken ct)
    {
        if (value is null)
        {
            await writer.WriteNullAsync(ct);
        }
        else
        {
            await writer.WriteAsync(value, NpgsqlDbType.Varchar, ct);
        }
    }

    private async Task FinishAsync(MapPlaceIndex index, MapPlaceIndexState state, int count, string? error, CancellationToken ct)
    {
        index.State = state;
        index.PlaceCount = count;
        index.LastError = error;
        index.UpdatedAt = timeProvider.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private static string Clip(string text) => text.Length > OrbisLimits.TitleMax ? text[..OrbisLimits.TitleMax] : text;

    private static string ClipKind(string text) => text.Length > OrbisLimits.PlaceKindMax ? text[..OrbisLimits.PlaceKindMax] : text;
}
