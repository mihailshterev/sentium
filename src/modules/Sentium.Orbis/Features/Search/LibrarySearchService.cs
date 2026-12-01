using Sentium.Orbis.Common;
using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Kiwix;

namespace Sentium.Orbis.Features.Search;

/// <summary>
/// Hybrid search across the library: kiwix' full-text index (one query per language, since kiwix cannot mix languages
/// in one query), Orbis' meaning-based intro index, and kiwix' title index, which also covers books without a full-text
/// index. An article whose title is exactly the query comes first; full-text and meaning hits are merged by reciprocal
/// rank fusion; remaining title matches follow.
/// </summary>
internal sealed class LibrarySearchService(LibraryCatalog catalog, KiwixClient kiwix, IntroSemanticSearch semantic)
{
    private const int SuggestionsPerBook = 3;

    /// <summary>
    /// The usual reciprocal-rank-fusion constant: damps the advantage of the very top ranks.
    /// </summary>
    private const int FusionK = 60;

    public async Task<IReadOnlyList<LibrarySearchHit>> SearchAsync(LibrarySearchQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var text = query.Text.Trim();
        if (text.Length == 0)
        {
            return [];
        }

        var books = Filter(await catalog.GetActiveAsync(ct), query);
        if (books.Count == 0)
        {
            return [];
        }

        var topK = Math.Clamp(query.TopK, 1, OrbisLimits.MaxSearchResults);
        var byStem = books.ToDictionary(b => BookNaming.FileStem(b.FileName), StringComparer.Ordinal);

        var titleSearches = books.Select(b => SuggestAsync(b, text, ct)).ToList();
        var fullTextSearches = books
            .Where(b => b.HasFullTextIndex && b.ZimId is not null)
            .GroupBy(b => b.Language, StringComparer.Ordinal)
            .Select(g => kiwix.SearchAsync([.. g.Select(b => b.ZimId!.Value)], text, topK, ct))
            .ToList();

        var meaningSearch = semantic.SearchAsync(text, [.. books.Select(b => b.Id)], topK, ct);

        var titleHits = (await Task.WhenAll(titleSearches)).SelectMany(h => h).ToList();
        var fullTextPages = await Task.WhenAll(fullTextSearches);
        var byId = books.ToDictionary(b => b.Id);
        var meaningHits = (await meaningSearch)
            .Where(h => byId.ContainsKey(h.BookId))
            .Select(h => ToHit(byId[h.BookId], h.Path, h.Title, h.Snippet))
            .ToList();

        var fullTextHits = Interleave(fullTextPages.Select(p => p?.Items ?? []))
            .Where(item => byStem.ContainsKey(item.BookStem))
            .Select(item => ToHit(byStem[item.BookStem], item.Path, item.Title, item.Snippet))
            .ToList();

        var exactTitles = titleHits.Where(h => string.Equals(h.Title, text, StringComparison.OrdinalIgnoreCase));

        return [.. exactTitles
            .Concat(Fuse([fullTextHits, meaningHits]))
            .Concat(titleHits)
            .DistinctBy(h => (h.Book, h.Article))
            .Take(topK)];
    }

    /// <summary>
    /// Reciprocal rank fusion: each list adds <c>1 / (k + rank)</c> to a hit's score, so an article found by both
    /// keyword and meaning rises above one found by either alone. The snippet of the first list that has one is kept.
    /// </summary>
    internal static IReadOnlyList<LibrarySearchHit> Fuse(IEnumerable<IReadOnlyList<LibrarySearchHit>> lists)
    {
        var scores = new Dictionary<(string Book, string Article), (LibrarySearchHit Hit, double Score, int Order)>();
        var order = 0;

        foreach (var list in lists)
        {
            for (var rank = 0; rank < list.Count; rank++)
            {
                var hit = list[rank];
                var key = (hit.Book, hit.Article);
                var gain = 1.0 / (FusionK + rank + 1);

                scores[key] = scores.TryGetValue(key, out var seen)
                    ? (seen.Hit.Snippet.Length > 0 ? seen.Hit : hit, seen.Score + gain, seen.Order)
                    : (hit, gain, order++);
            }
        }

        return [.. scores.Values.OrderByDescending(s => s.Score).ThenBy(s => s.Order).Select(s => s.Hit)];
    }

    internal static IEnumerable<T> Interleave<T>(IEnumerable<IReadOnlyList<T>> lists)
    {
        var all = lists.ToList();
        for (var rank = 0; all.Any(l => rank < l.Count); rank++)
        {
            foreach (var list in all.Where(l => rank < l.Count))
            {
                yield return list[rank];
            }
        }
    }

    private static List<Book> Filter(IReadOnlyList<Book> books, LibrarySearchQuery query)
    {
        return [.. books.Where(b =>
            (query.Book is null || string.Equals(b.Slug, query.Book, StringComparison.OrdinalIgnoreCase))
            && (query.Language is null || b.Language.Split(',').Contains(query.Language, StringComparer.OrdinalIgnoreCase)))];
    }

    private static LibrarySearchHit ToHit(Book book, string path, string title, string snippet)
        => new(book.Slug, book.Title, path, title, snippet, OrbisLinks.Article(book.Slug, path));

    private async Task<IEnumerable<LibrarySearchHit>> SuggestAsync(Book book, string text, CancellationToken ct)
    {
        var suggestions = await kiwix.SuggestAsync(book.Slug, text, SuggestionsPerBook, ct) ?? [];
        return suggestions.Select(s => ToHit(book, s.Path, s.Title, string.Empty));
    }
}
