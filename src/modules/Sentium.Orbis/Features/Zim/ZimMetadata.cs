namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// The archive's <c>M/</c> metadata (openZIM metadata conventions). <see cref="Date"/> is the build date
/// (<c>YYYY-MM-DD</c>); <see cref="Language"/> holds ISO 639-3 codes, comma-separated.
/// </summary>
internal sealed record ZimMetadata(
    string Name,
    string Title,
    string Description,
    string Language,
    string Creator,
    string Publisher,
    string Flavour,
    string Tags,
    DateOnly? Date,
    int ArticleCount,
    int MediaCount);
