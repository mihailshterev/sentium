using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Sentium.Orbis.Features.Catalog;

/// <summary>
/// Reads the Kiwix OPDS v2 acquisition feed (<c>/catalog/v2/entries</c>) one entry at a time, so the whole catalog
/// (thousands of books) never sits in memory as one document. Entries without a ZIM acquisition link or a usable id
/// are skipped.
/// </summary>
internal static class OpdsCatalogParser
{
    private const string AcquisitionRelation = "http://opds-spec.org/acquisition/open-access";
    private const string ThumbnailRelation = "http://opds-spec.org/image/thumbnail";
    private const string ZimMimeType = "application/x-zim";
    private const string UuidPrefix = "urn:uuid:";

    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace Dc = "http://purl.org/dc/terms/";

    private static readonly XmlReaderSettings Settings = new()
    {
        Async = true,
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreWhitespace = true,
    };

    public static async IAsyncEnumerable<CatalogFeedEntry> ParseAsync(Stream feed, bool requireHttps = true, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(feed);

        using var reader = XmlReader.Create(feed, Settings);
        await reader.MoveToContentAsync();

        while (!reader.EOF)
        {
            ct.ThrowIfCancellationRequested();

            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "entry" && reader.NamespaceURI == Atom.NamespaceName)
            {
                var element = (XElement)await XNode.ReadFromAsync(reader, ct);
                if (TryParse(element, requireHttps, out var entry))
                {
                    yield return entry;
                }

                continue;
            }

            await reader.ReadAsync();
        }
    }

    internal static bool TryParse(XElement entry, bool requireHttps, out CatalogFeedEntry parsed)
    {
        parsed = null!;

        var id = Text(entry, "id");
        if (!id.StartsWith(UuidPrefix, StringComparison.OrdinalIgnoreCase) || !Guid.TryParse(id[UuidPrefix.Length..], out var uuid))
        {
            return false;
        }

        var acquisition = entry.Elements(Atom + "link").FirstOrDefault(l =>
            (string?)l.Attribute("rel") == AcquisitionRelation && (string?)l.Attribute("type") == ZimMimeType);
        var href = (string?)acquisition?.Attribute("href");
        if (href is null || !Uri.TryCreate(href, UriKind.Absolute, out var meta4) || (meta4.Scheme != Uri.UriSchemeHttps && (requireHttps || meta4.Scheme != Uri.UriSchemeHttp)))
        {
            return false;
        }

        var thumbnail = entry.Elements(Atom + "link").FirstOrDefault(l => (string?)l.Attribute("rel") == ThumbnailRelation);

        parsed = new CatalogFeedEntry(
            uuid,
            Text(entry, "name"),
            Text(entry, "flavour"),
            Text(entry, "title"),
            Text(entry, "summary"),
            Text(entry, "language"),
            Text(entry, "category"),
            Text(entry, "tags"),
            Number(Text(entry, "articleCount")),
            Number(Text(entry, "mediaCount")),
            Date(entry.Element(Dc + "issued")?.Value ?? Text(entry, "updated")),
            long.TryParse((string?)acquisition!.Attribute("length"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var length) ? length : 0,
            meta4.ToString(),
            (string?)thumbnail?.Attribute("href"));
        return true;
    }

    private static string Text(XElement entry, string name) => entry.Element(Atom + name)?.Value.Trim() ?? string.Empty;

    private static int Number(string value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;

    private static DateOnly? Date(string value)
        => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? DateOnly.FromDateTime(date.UtcDateTime) : null;
}
