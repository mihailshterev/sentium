namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// One directory entry. <see cref="ClusterNumber"/> and <see cref="BlobNumber"/> are set for content entries,
/// <see cref="RedirectIndex"/> for redirects. <see cref="Title"/> falls back to <see cref="Path"/> when the file stores
/// none.
/// </summary>
internal sealed record ZimDirectoryEntry(
    uint Index,
    ZimEntryKind Kind,
    ushort MimeTypeIndex,
    char Namespace,
    string Path,
    string Title,
    uint ClusterNumber,
    uint BlobNumber,
    uint RedirectIndex);
