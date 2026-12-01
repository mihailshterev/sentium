using Microsoft.EntityFrameworkCore;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// Finds places by name in two sources: the place names read from the map files (every city, town, village and
/// neighbourhood the map labels), and library articles whose infobox carries coordinates. No geocoder is needed.
/// </summary>
internal sealed class PlaceSearch(OrbisDbContext db)
{
    public const int MaxResults = 200;
    public const string ArticleKind = "article";

    private const int CandidatesPerResult = 4;
    private const int ArticleZoom = 13;
    private const double DuplicateGrid = 10;

    /// <summary>
    /// Exact names first, then names starting with the text, then names with a later word starting with it; among
    /// equals, map places before articles and larger places first. Matching ignores case and accents, and covers the
    /// local and the English name (София and Sofia).
    /// </summary>
    /// <param name="mapFile">Only places of this map (the one on screen); <see langword="null"/> for every map.</param>
    public async Task<IReadOnlyList<PlaceDto>> FindAsync(string text, int limit, string? mapFile = null, CancellationToken ct = default)
    {
        var query = PlaceNames.Normalize(text);
        if (query.Length == 0)
        {
            return [];
        }

        limit = Math.Clamp(limit, 1, MaxResults);
        var candidates = limit * CandidatesPerResult;

        var wordPrefix = $"% {query}%";
        var mapPlaces = await db.MapPlaces.AsNoTracking()
            .Where(p => mapFile == null || p.MapFile == mapFile)
            .Where(p => EF.Functions.Like(p.SearchText, wordPrefix))
            .OrderByDescending(p => p.Rank)
            .Take(candidates)
            .ToListAsync(ct);

        var titlePattern = SqlLike.Contains(text.Trim());
        var articles = await Articles()
            .Where(x => EF.Functions.ILike(x.Intro.Title, titlePattern, SqlLike.EscapeCharacter))
            .OrderBy(x => x.Intro.Title.Length)
            .Take(candidates)
            .ToListAsync(ct);

        var ranked = mapPlaces
            .Select(p => (Match: MatchOf(query, p.Name, p.NameEn), Source: 0, p.Rank, Place: ToDto(p)))
            .Concat(articles.Select(a => (Match: MatchOf(query, a.Intro.Title, null), Source: 1, Rank: 0, Place: ToDto(a.Slug, a.Intro))));

        return [.. ranked
            .OrderBy(r => r.Match)
            .ThenBy(r => r.Source)
            .ThenByDescending(r => r.Rank)
            .ThenBy(r => r.Place.Title.Length)
            .Select(r => r.Place)
            .DistinctBy(DuplicateKey)
            .Take(limit)];
    }

    /// <summary>
    /// The articles inside a bounding box, for the markers of the visible map.
    /// </summary>
    public async Task<IReadOnlyList<PlaceDto>> InBoundsAsync(double west, double south, double east, double north, int limit, CancellationToken ct = default)
    {
        var rows = await Articles()
            .Where(x => x.Intro.Latitude >= south && x.Intro.Latitude <= north && x.Intro.Longitude >= west && x.Intro.Longitude <= east)
            .OrderBy(x => x.Intro.Id)
            .Take(Math.Clamp(limit, 1, MaxResults))
            .ToListAsync(ct);

        return [.. rows.Select(x => ToDto(x.Slug, x.Intro))];
    }

    /// <summary>
    /// 0: the whole name matches; 1: the name starts with the text; 2: a later word does (or, for articles, any part).
    /// </summary>
    private static int MatchOf(string query, string name, string? nameEn)
    {
        var local = PlaceNames.Normalize(name);
        var english = PlaceNames.Normalize(nameEn);
        if (local == query || english == query)
        {
            return 0;
        }

        return local.StartsWith(query, StringComparison.Ordinal) || english.StartsWith(query, StringComparison.Ordinal) ? 1 : 2;
    }

    /// <summary>
    /// The same town on two maps (a country and a city extract) is listed once; an article about it is kept beside
    /// it, since it opens something the map place does not.
    /// </summary>
    private static (bool, string, double, double) DuplicateKey(PlaceDto place)
        => (place.Kind == ArticleKind, PlaceNames.Normalize(place.Title), Math.Round(place.Latitude * DuplicateGrid), Math.Round(place.Longitude * DuplicateGrid));

    private static int ZoomOf(MapPlace place) => place.Kind switch
    {
        "country" => 5,
        "region" => 7,
        "locality" => place.KindDetail switch
        {
            "city" => 11,
            "town" => 12,
            "village" => 13,
            _ => 14,
        },
        "macrohood" => 13,
        _ => 14,
    };

    private IQueryable<ArticleRow> Articles()
    {
        return db.Intros.AsNoTracking()
            .Where(i => i.Latitude != null && i.Longitude != null)
            .Join(
                db.Books.AsNoTracking().Where(b => b.Status == BookStatus.Active),
                i => i.BookId,
                b => b.Id,
                (i, b) => new ArticleRow { Intro = i, Slug = b.Slug });
    }

    private static PlaceDto ToDto(MapPlace place)
        => new(
            place.NameEn ?? place.Name,
            place.NameEn is null ? null : place.Name,
            place.Kind,
            place.KindDetail,
            place.Latitude,
            place.Longitude,
            ZoomOf(place),
            null,
            null,
            null);

    private static PlaceDto ToDto(string slug, ArticleIntro intro)
        => new(
            intro.Title,
            null,
            ArticleKind,
            null,
            intro.Latitude!.Value,
            intro.Longitude!.Value,
            ArticleZoom,
            slug,
            intro.Path,
            OrbisLinks.Article(slug, intro.Path));

    private sealed class ArticleRow
    {
        public ArticleIntro Intro { get; init; } = null!;

        public string Slug { get; init; } = string.Empty;
    }
}
