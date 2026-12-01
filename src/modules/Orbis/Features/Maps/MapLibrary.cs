using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// The offline maps: PMTiles archives in the library's <c>maps/</c> folder (a Protomaps planet build, or regional
/// extracts made with <c>pmtiles extract</c>), copied there by hand like sideloaded books. Files without a valid PMTiles
/// v3 header are not listed.
/// </summary>
internal sealed class MapLibrary(IOptions<OrbisOptions> options, OrbisDbContext db, ILogger<MapLibrary> logger)
{
    public const string MapsFolder = "maps";
    public const string Extension = ".pmtiles";

    /// <summary>
    /// The map files on disk, largest first.
    /// </summary>
    public IReadOnlyList<FileInfo> Files()
    {
        var folder = Folder();
        if (folder is null || !Directory.Exists(folder))
        {
            return [];
        }

        return [.. new DirectoryInfo(folder).EnumerateFiles("*" + Extension).OrderByDescending(f => f.Length)];
    }

    public async Task<IReadOnlyList<MapFileDto>> ListAsync(CancellationToken ct = default)
    {
        var files = Files();
        if (files.Count == 0)
        {
            return [];
        }

        var indexes = await db.MapPlaceIndexes.AsNoTracking().ToDictionaryAsync(i => i.MapFile, StringComparer.Ordinal, ct);
        var maps = new List<MapFileDto>();
        foreach (var file in files)
        {
            try
            {
                var header = await PmTilesHeader.ReadAsync(file.FullName, ct);
                if (header is null)
                {
                    logger.LogWarning("Map file {FileName} is not a PMTiles v3 archive", file.Name);
                    continue;
                }

                var index = indexes.GetValueOrDefault(file.Name);
                var current = index is not null && index.SizeBytes == file.Length && index.ModifiedAt == MapPlaceIndexer.ModifiedAt(file);
                maps.Add(new MapFileDto(
                    Path.GetFileNameWithoutExtension(file.Name),
                    file.Name,
                    file.Length,
                    header.TileType,
                    (byte)header.TileCompression,
                    header.MinZoom,
                    header.MaxZoom,
                    [header.MinLongitude, header.MinLatitude, header.MaxLongitude, header.MaxLatitude],
                    [header.CenterLongitude, header.CenterLatitude],
                    header.CenterZoom,
                    $"/{OrbisRoutes.Prefix}/maps/{Uri.EscapeDataString(file.Name)}",
                    current ? index!.State : null,
                    current ? index!.PlaceCount : 0));
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Map file {FileName} could not be read", file.Name);
            }
        }

        return maps;
    }

    /// <summary>
    /// The full path of a map file by its file name; <see langword="null"/> for anything that is not a plain
    /// <c>.pmtiles</c> name inside the maps folder.
    /// </summary>
    public string? Resolve(string fileName)
    {
        var folder = Folder();
        if (folder is null
            || !fileName.EndsWith(Extension, StringComparison.Ordinal)
            || fileName.IndexOfAny(['/', '\\', ':', '\0']) >= 0
            || fileName.StartsWith('.')
            || Path.GetFileName(fileName) != fileName)
        {
            return null;
        }

        var path = Path.Combine(folder, fileName);
        return File.Exists(path) ? path : null;
    }

    private string? Folder() => options.Value.IsConfigured ? Path.Combine(options.Value.LibraryPath, MapsFolder) : null;
}
