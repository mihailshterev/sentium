using System.Text;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Html;
using Sentium.Orbis.Features.Kiwix;
using Sentium.Orbis.Features.Zim;

namespace Sentium.Orbis.Features.Search;

/// <summary>
/// Reads one article as text, straight from the archive: no HTTP round trip, and it works while kiwix-serve is down.
/// Archives this reader cannot decompress (xz, pre-2021) are read through kiwix instead. An article named by title
/// rather than path is resolved through kiwix' title index.
/// </summary>
internal sealed class ArticleReader(
    LibraryCatalog catalog,
    KiwixClient kiwix,
    IOptions<OrbisOptions> options,
    ILogger<ArticleReader> logger)
{
    private const string HtmlMimeType = "text/html";

    public async Task<LibraryArticle?> ReadAsync(LibraryReadRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var article = request.Article.Trim();
        if (article.Length == 0)
        {
            return null;
        }

        var books = (await catalog.GetActiveAsync(ct))
            .Where(b => request.Book is null || string.Equals(b.Slug, request.Book, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var book in books)
        {
            var found = await FindAsync(book, article, ct);
            if (found is not null)
            {
                return Compose(book, found, request);
            }
        }

        return null;
    }

    internal static LibraryArticle Compose(Book book, FoundArticle found, LibraryReadRequest request)
    {
        var text = HtmlTextExtractor.Extract(found.Html);
        var sections = SelectSections(text.Sections, request.Section);
        var maxChars = Math.Clamp(request.MaxChars, 500, OrbisLimits.MaxReadChars);

        var builder = new StringBuilder();
        foreach (var section in sections)
        {
            if (section.Heading.Length > 0)
            {
                builder.Append(section.Level > 2 ? "### " : "## ").Append(section.Heading).Append('\n');
            }

            if (section.Text.Length > 0)
            {
                builder.Append(section.Text).Append("\n\n");
            }
        }

        var full = builder.ToString().Trim();
        var body = HtmlTextExtractor.Truncate(full, maxChars);
        var anchor = request.Section is null ? null : sections.FirstOrDefault()?.Anchor;

        return new LibraryArticle(
            book.Slug,
            book.Title,
            found.Path,
            found.Title,
            body,
            [.. text.Sections.Where(s => s.Heading.Length > 0).Select(s => s.Heading)],
            body.Length < full.Length,
            OrbisLinks.Article(book.Slug, found.Path, anchor));
    }

    /// <summary>
    /// The named section with its subsections; the whole article when no section is named or none matches.
    /// </summary>
    internal static IReadOnlyList<ArticleTextSection> SelectSections(IReadOnlyList<ArticleTextSection> sections, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return sections;
        }

        var wanted = name.Trim();
        var start = IndexOf(sections, s => string.Equals(s.Heading, wanted, StringComparison.OrdinalIgnoreCase)
            || string.Equals(s.Anchor, wanted, StringComparison.OrdinalIgnoreCase));
        if (start < 0)
        {
            start = IndexOf(sections, s => s.Heading.Contains(wanted, StringComparison.OrdinalIgnoreCase));
        }

        if (start < 0)
        {
            return sections;
        }

        var level = sections[start].Level;
        var end = start + 1;
        while (end < sections.Count && sections[end].Level > level)
        {
            end++;
        }

        return [.. sections.Skip(start).Take(end - start)];
    }

    private static int IndexOf(IReadOnlyList<ArticleTextSection> sections, Func<ArticleTextSection, bool> match)
    {
        for (var i = 0; i < sections.Count; i++)
        {
            if (match(sections[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static IEnumerable<string> PathCandidates(string article)
    {
        yield return article;

        var underscored = article.Replace(' ', '_');
        yield return underscored;

        if (underscored.Length > 0 && char.IsLower(underscored[0]))
        {
            yield return char.ToUpperInvariant(underscored[0]) + underscored[1..];
        }
    }

    private async Task<FoundArticle?> FindAsync(Book book, string article, CancellationToken ct)
    {
        var path = new OrbisPaths(options.Value.LibraryPath).BookFile(book.FileName);

        var direct = await ReadByPathAsync(book, path, PathCandidates(article).Distinct(StringComparer.Ordinal), ct);
        if (direct is not null)
        {
            return direct;
        }

        var suggestions = await kiwix.SuggestAsync(book.Slug, article, 1, ct);
        return suggestions is [var best, ..] ? await ReadByPathAsync(book, path, [best.Path], ct) : null;
    }

    private async Task<FoundArticle?> ReadByPathAsync(Book book, string file, IEnumerable<string> candidates, CancellationToken ct)
    {
        try
        {
            using var archive = ZimArchive.Open(file);
            foreach (var candidate in candidates)
            {
                if (archive.FindEntry(archive.ContentNamespace, candidate) is not { } entry || archive.Resolve(entry) is not { } content)
                {
                    continue;
                }

                if (!string.Equals(archive.GetMimeType(content), HtmlMimeType, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    var html = archive.ReadContent(content) is { } bytes ? Encoding.UTF8.GetString(bytes.Span) : null;
                    return html is null ? null : new FoundArticle(content.Path, content.Title, html);
                }
                catch (ZimUnsupportedCompressionException)
                {
                    var html = await kiwix.GetArticleHtmlAsync(BookNaming.FileStem(book.FileName), content.Path, ct);
                    return html is null ? null : new FoundArticle(content.Path, content.Title, html);
                }
            }
        }
        catch (Exception ex) when (ex is ZimFormatException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Book {FileName} could not be read", book.FileName);
        }

        return null;
    }

    internal sealed record FoundArticle(string Path, string Title, string Html);
}
