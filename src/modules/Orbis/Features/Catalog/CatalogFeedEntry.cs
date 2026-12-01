namespace Sentium.Orbis.Features.Catalog;

/// <summary>
/// One <c>&lt;entry&gt;</c> of the Kiwix OPDS catalog. <see cref="Meta4Url"/> is the metalink of the ZIM file (size,
/// SHA-256 and mirrors); <see cref="IllustrationPath"/> is relative to the catalog host.
/// </summary>
internal sealed record CatalogFeedEntry(
    Guid Id,
    string Name,
    string Flavour,
    string Title,
    string Summary,
    string Language,
    string Category,
    string Tags,
    int ArticleCount,
    int MediaCount,
    DateOnly? Date,
    long SizeBytes,
    string Meta4Url,
    string? IllustrationPath);
