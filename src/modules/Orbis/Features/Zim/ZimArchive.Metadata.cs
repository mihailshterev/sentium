using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Sentium.Orbis.Features.Zim;

internal sealed partial class ZimArchive
{
    private const char MetadataNamespace = 'M';
    private const char IndexNamespace = 'X';
    private const string IllustrationName = "Illustration_48x48@1";
    private const string FrontArticleListing = "listing/titleOrdered/v1";

    private static readonly string[] MediaMimePrefixes = ["image/", "video/", "audio/"];

    /// <summary>
    /// One <c>M/</c> value as text; <see langword="null"/> when the archive does not set it.
    /// </summary>
    public string? GetMetadata(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var entry = FindEntry(MetadataNamespace, name);
        var content = entry is null ? null : ReadContent(entry);
        return content is { } bytes ? Encoding.UTF8.GetString(bytes.Span).Trim() : null;
    }

    /// <summary>
    /// The 48×48 PNG icon kiwix shows for the book; <see langword="null"/> when the archive has none.
    /// </summary>
    public byte[]? GetIllustration()
    {
        var entry = FindEntry(MetadataNamespace, IllustrationName)
            ?? (Header.UsesNewNamespaceScheme ? null : FindEntry('-', "favicon"));
        return entry is not null && ReadContent(entry) is { } bytes ? bytes.ToArray() : null;
    }

    public ZimMetadata ReadMetadata()
    {
        var counter = ParseCounter(GetMetadata("Counter"));

        return new ZimMetadata(
            Name: GetMetadata("Name") ?? Path.GetFileNameWithoutExtension(FilePath),
            Title: GetMetadata("Title") ?? Path.GetFileNameWithoutExtension(FilePath),
            Description: GetMetadata("Description") ?? string.Empty,
            Language: GetMetadata("Language") ?? string.Empty,
            Creator: GetMetadata("Creator") ?? string.Empty,
            Publisher: GetMetadata("Publisher") ?? string.Empty,
            Flavour: GetMetadata("Flavour") ?? string.Empty,
            Tags: GetMetadata("Tags") ?? string.Empty,
            Date: DateOnly.TryParseExact(GetMetadata("Date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date
                : null,
            ArticleCount: CountFrontArticles() ?? counter.Where(c => c.Key == "text/html").Sum(c => c.Value),
            MediaCount: counter
                .Where(c => MediaMimePrefixes.Any(prefix => c.Key.StartsWith(prefix, StringComparison.Ordinal)))
                .Sum(c => c.Value));
    }

    /// <summary>
    /// The entry indexes of the "front articles" (the pages a reader would call articles, as opposed to resources),
    /// from the title listing ZIM 6.1+ writers add; <see langword="null"/> for older files.
    /// </summary>
    internal uint[]? ReadFrontArticleIndexes()
    {
        var entry = FindEntry(IndexNamespace, FrontArticleListing);
        if (entry is null || ReadContent(entry) is not { } bytes)
        {
            return null;
        }

        var span = bytes.Span;
        var indexes = new uint[span.Length / sizeof(uint)];
        for (var i = 0; i < indexes.Length; i++)
        {
            indexes[i] = BinaryPrimitives.ReadUInt32LittleEndian(span[(i * sizeof(uint))..]);
        }

        return indexes;
    }

    private int? CountFrontArticles()
    {
        var entry = FindEntry(IndexNamespace, FrontArticleListing);
        return entry is not null && ReadContent(entry) is { } bytes ? bytes.Length / sizeof(uint) : null;
    }

    /// <summary>
    /// <c>M/Counter</c> is <c>mime=count;mime=count</c>.
    /// </summary>
    private static Dictionary<string, int> ParseCounter(string? counter)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var part in (counter ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.LastIndexOf('=');
            if (separator > 0 && int.TryParse(part[(separator + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
            {
                counts[part[..separator]] = count;
            }
        }

        return counts;
    }
}
