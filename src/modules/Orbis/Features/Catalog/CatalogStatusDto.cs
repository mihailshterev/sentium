namespace Sentium.Orbis.Features.Catalog;

/// <summary>
/// <see cref="LastError"/> is set when the last attempt failed (typically: offline); the cached catalog is then still
/// the one from <see cref="RefreshedAt"/>.
/// </summary>
internal sealed record CatalogStatusDto(DateTimeOffset? RefreshedAt, DateTimeOffset? LastAttemptAt, string? LastError, int EntryCount);
