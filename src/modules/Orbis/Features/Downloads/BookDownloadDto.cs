using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Downloads;

internal sealed record BookDownloadDto(
    Guid Id,
    Guid CatalogEntryId,
    string Name,
    string Flavour,
    string Title,
    string Language,
    DateOnly? Date,
    string? FileName,
    long TotalBytes,
    long DownloadedBytes,
    DownloadState State,
    int Attempts,
    string? LastError,
    bool IsUpdate,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt)
{
    public static BookDownloadDto From(BookDownload download)
    {
        ArgumentNullException.ThrowIfNull(download);

        return new BookDownloadDto(
            download.Id, download.CatalogEntryId, download.Name, download.Flavour, download.Title, download.Language,
            download.Date, download.FileName, download.TotalBytes, download.DownloadedBytes, download.State,
            download.Attempts, download.LastError, download.IsUpdate, download.CreatedAt, download.UpdatedAt,
            download.CompletedAt);
    }
}
