namespace Sentium.Orbis.Entities;

/// <summary>
/// A named place read from a map file's <c>places</c> layer, so the map can be searched without a geocoder.
/// </summary>
internal sealed class MapPlace
{
    public long Id { get; set; }

    public string MapFile { get; set; } = string.Empty;

    /// <summary>
    /// The local name (София).
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The English name when it differs from <see cref="Name"/> (Sofia).
    /// </summary>
    public string? NameEn { get; set; }

    /// <summary>
    /// country, region, locality, macrohood or neighbourhood.
    /// </summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// city, town, village, hamlet… where the map says.
    /// </summary>
    public string? KindDetail { get; set; }

    /// <summary>
    /// Higher is more important: countries, then regions, then localities by population.
    /// </summary>
    public int Rank { get; set; }

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    /// <summary>
    /// Both names, lower-cased without accents, each word preceded by a space, so a word-prefix search is a plain
    /// <c>LIKE '% sof%'</c>.
    /// </summary>
    public string SearchText { get; set; } = string.Empty;
}
