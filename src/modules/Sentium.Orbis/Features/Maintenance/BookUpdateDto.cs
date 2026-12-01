namespace Sentium.Orbis.Features.Maintenance;

/// <summary>
/// A newer build of an installed book in the cached catalog; <see cref="DownloadId"/> is set while it is being
/// downloaded.
/// </summary>
internal sealed record BookUpdateDto(Guid CatalogEntryId, DateOnly? Date, long SizeBytes, Guid? DownloadId);
