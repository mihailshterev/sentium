namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// A place to show on the map: a named place from the map itself (<see cref="Kind"/> country, region, locality,
/// macrohood or neighbourhood), or a library article with coordinates (<see cref="Kind"/> <c>article</c>, with
/// <see cref="Link"/> opening it in the reader). <see cref="Zoom"/> frames it: a country whole, a village close up.
/// </summary>
internal sealed record PlaceDto(
    string Title,
    string? LocalName,
    string Kind,
    string? KindDetail,
    double Latitude,
    double Longitude,
    int Zoom,
    string? Book,
    string? Article,
    string? Link);
