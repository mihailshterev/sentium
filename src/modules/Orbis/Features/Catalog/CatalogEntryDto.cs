namespace Sentium.Orbis.Features.Catalog;

/// <summary>
/// <see cref="InstalledDate"/> is the build date of the installed version of the same book, when there is one.
/// </summary>
internal sealed record CatalogEntryDto(
    Guid Id,
    string Name,
    string Flavour,
    string Title,
    string Summary,
    string Language,
    string Category,
    int ArticleCount,
    int MediaCount,
    DateOnly? Date,
    long SizeBytes,
    bool HasIllustration,
    CatalogInstallState Install,
    DateOnly? InstalledDate,
    Guid? DownloadId);
