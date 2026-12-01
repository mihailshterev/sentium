using System.Text.Json.Serialization;

namespace Sentium.Orbis.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<MapPlaceIndexState>))]
internal enum MapPlaceIndexState
{
    Running,
    Completed,

    /// <summary>
    /// Raster tiles, or vector tiles without a <c>places</c> layer: the map draws, but has no names to search.
    /// </summary>
    Unsupported,

    /// <summary>
    /// The file could not be read; <see cref="MapPlaceIndex.LastError"/> says why.
    /// </summary>
    Failed
}
