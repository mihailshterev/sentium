using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Sentium.Orbis.Features.Kiwix;

/// <summary>
/// kiwix-serve's search and suggestion endpoints. Failures (kiwix down, a book without a full-text index) are logged
/// and come back as <see langword="null"/>, so a search degrades instead of failing the caller.
/// </summary>
internal sealed partial class KiwixClient(HttpClient http, ILogger<KiwixClient> logger)
{
    public const string HttpClientName = "orbis-kiwix";

    private const string ContentPrefix = OrbisRoutes.KiwixRoot + "/content/";
    private const string PathSuggestionKind = "path";

    private static readonly XNamespace OpenSearch = "http://a9.com/-/spec/opensearch/1.1/";

    /// <summary>
    /// Full-text search over the given books. kiwix searches several books in one query only when they share a
    /// language, so callers group by language.
    /// </summary>
    public async Task<KiwixSearchPage?> SearchAsync(IReadOnlyCollection<Guid> bookIds, string pattern, int pageLength, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(bookIds);

        if (bookIds.Count == 0)
        {
            return new KiwixSearchPage(0, []);
        }

        var books = string.Join('&', bookIds.Select(id => $"books.id={id}"));
        var url = $"{OrbisRoutes.KiwixRoot}/search?{books}&pattern={Uri.EscapeDataString(pattern)}&format=xml&start=0&pageLength={pageLength}";

        var xml = await GetStringAsync(url, ct);
        if (xml is null)
        {
            return null;
        }

        try
        {
            return ParseSearch(xml);
        }
        catch (System.Xml.XmlException ex)
        {
            logger.LogWarning(ex, "kiwix returned unreadable search results");
            return null;
        }
    }

    /// <summary>
    /// Article titles matching <paramref name="term"/> in one book (kiwix' title index, present even in books without a
    /// full-text index).
    /// </summary>
    public async Task<IReadOnlyList<KiwixSuggestion>?> SuggestAsync(string book, string term, int count, CancellationToken ct = default)
    {
        var url = $"{OrbisRoutes.KiwixRoot}/suggest?content={Uri.EscapeDataString(book)}&term={Uri.EscapeDataString(term)}&count={count}";
        var json = await GetStringAsync(url, ct);
        if (json is null)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return [.. document.RootElement.EnumerateArray()
                .Where(e => e.TryGetProperty("kind", out var kind) && kind.GetString() == PathSuggestionKind)
                .Select(e => new KiwixSuggestion(e.GetProperty("value").GetString() ?? string.Empty, e.GetProperty("path").GetString() ?? string.Empty))
                .Where(s => s.Path.Length > 0)];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            logger.LogWarning(ex, "kiwix returned unreadable suggestions");
            return null;
        }
    }

    /// <summary>
    /// The HTML of one article as kiwix renders it; <see langword="null"/> when it does not exist or kiwix is down.
    /// </summary>
    public Task<string?> GetArticleHtmlAsync(string bookStem, string path, CancellationToken ct = default)
        => GetStringAsync($"{ContentPrefix}{Uri.EscapeDataString(bookStem)}/{EscapePath(path)}", ct);

    public async Task<bool> IsReachableAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await http.GetAsync($"{OrbisRoutes.KiwixRoot}/catalog/v2/root.xml", HttpCompletionOption.ResponseHeadersRead, ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }

    internal static KiwixSearchPage ParseSearch(string xml)
    {
        var document = XDocument.Parse(xml);
        var channel = document.Root?.Element("channel");
        if (channel is null)
        {
            return new KiwixSearchPage(0, []);
        }

        var total = int.TryParse(channel.Element(OpenSearch + "totalResults")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
            ? count
            : 0;

        var items = new List<KiwixSearchItem>();
        foreach (var item in channel.Elements("item"))
        {
            var link = item.Element("link")?.Value ?? string.Empty;
            if (!link.StartsWith(ContentPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var rest = link[ContentPrefix.Length..];
            var slash = rest.IndexOf('/', StringComparison.Ordinal);
            if (slash <= 0)
            {
                continue;
            }

            items.Add(new KiwixSearchItem(
                Uri.UnescapeDataString(rest[..slash]),
                Uri.UnescapeDataString(rest[(slash + 1)..]),
                item.Element("title")?.Value.Trim() ?? string.Empty,
                CleanSnippet(item.Element("description")?.Value ?? string.Empty)));
        }

        return new KiwixSearchPage(total, items);
    }

    private static string CleanSnippet(string snippet)
    {
        var text = WebUtility.HtmlDecode(Tags().Replace(snippet, string.Empty));
        return Whitespace().Replace(text, " ").Trim().Trim('.').Trim();
    }

    private static string EscapePath(string path)
        => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    private async Task<string?> GetStringAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("kiwix answered {Status} for {Url}", (int)response.StatusCode, url);
                return null;
            }

            return await response.Content.ReadAsStringAsync(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "kiwix could not be reached");
            return null;
        }
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
