using System.Text.Json.Serialization;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// The PMTiles v3 tile types. <see cref="Mvt"/> (vector, e.g. the Protomaps basemap) and the raster image types are
/// what the portal can draw.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PmTilesTileType>))]
internal enum PmTilesTileType : byte
{
    Unknown = 0,
    Mvt = 1,
    Png = 2,
    Jpeg = 3,
    Webp = 4,
    Avif = 5
}
