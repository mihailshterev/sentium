namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// A named point of a vector tile's <c>places</c> layer, in tile coordinates (0..<see cref="Extent"/>).
/// </summary>
internal sealed record TilePlace(
    string Name,
    string? NameEn,
    string Kind,
    string? KindDetail,
    int PopulationRank,
    string? Wikidata,
    int X,
    int Y,
    int Extent);
