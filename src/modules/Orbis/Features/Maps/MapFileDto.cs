using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// One map in the library's <c>maps/</c> folder; <see cref="Url"/> serves the whole file with range support, the way
/// PMTiles readers fetch it. <see cref="PlaceIndex"/> is <see langword="null"/> until the map's place names are
/// being read (a new or replaced file waits up to a minute).
/// </summary>
internal sealed record MapFileDto(
    string Name,
    string FileName,
    long SizeBytes,
    PmTilesTileType TileType,
    byte TileCompression,
    int MinZoom,
    int MaxZoom,
    double[] Bounds,
    double[] Center,
    int CenterZoom,
    string Url,
    MapPlaceIndexState? PlaceIndex,
    int PlaceCount);
