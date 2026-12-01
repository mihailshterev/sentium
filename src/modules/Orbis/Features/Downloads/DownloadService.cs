using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Core.Results;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// The download queue as Sovereigns (and the update check) drive it. The transfer itself is
/// <see cref="DownloadRunner"/>'s, one at a time in <see cref="DownloadWorker"/>.
/// </summary>
internal sealed class DownloadService(
    OrbisDbContext db,
    DownloadSignal signal,
    DownloadCancellations cancellations,
    LibraryEvents events,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider)
{
    public const int RecentLimit = 50;

    private static readonly DownloadState[] OpenStates = [DownloadState.Queued, DownloadState.Running, DownloadState.Verifying, DownloadState.Paused];
    private static readonly BookStatus[] InstalledStatuses = [BookStatus.Active, BookStatus.Superseded];

    public async Task<IReadOnlyList<BookDownloadDto>> ListAsync(CancellationToken ct = default)
    {
        var downloads = await db.Downloads.AsNoTracking()
            .OrderByDescending(d => d.CreatedAt)
            .Take(RecentLimit)
            .ToListAsync(ct);

        return [.. downloads.Select(BookDownloadDto.From)];
    }

    public async Task<Result<BookDownloadDto>> QueueAsync(Guid catalogEntryId, Guid? requestedBy, CancellationToken ct = default)
    {
        if (!options.Value.IsConfigured)
        {
            return Result<BookDownloadDto>.Conflict("The offline library is not set up.");
        }

        var entry = await db.CatalogEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == catalogEntryId, ct);
        if (entry is null)
        {
            return Result<BookDownloadDto>.NotFound("That book is not in the catalog.");
        }

        if (await db.Books.AnyAsync(b => b.ZimId == entry.Id && InstalledStatuses.Contains(b.Status), ct))
        {
            return Result<BookDownloadDto>.Conflict("This build of the book is already in the library.");
        }

        if (await db.Downloads.AnyAsync(d => d.Name == entry.Name && d.Flavour == entry.Flavour && OpenStates.Contains(d.State), ct))
        {
            return Result<BookDownloadDto>.Conflict("This book is already being downloaded.");
        }

        var now = timeProvider.GetUtcNow();
        var download = new BookDownload
        {
            Id = Guid.CreateVersion7(),
            CatalogEntryId = entry.Id,
            Name = entry.Name,
            Flavour = entry.Flavour,
            Title = entry.Title,
            Language = entry.Language,
            Date = entry.Date,
            Meta4Url = entry.Meta4Url,
            TotalBytes = entry.SizeBytes,
            State = DownloadState.Queued,
            IsUpdate = await db.Books.AnyAsync(b => b.Name == entry.Name && b.Flavour == entry.Flavour && InstalledStatuses.Contains(b.Status), ct),
            RequestedBy = requestedBy,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Downloads.Add(download);
        await db.SaveChangesAsync(ct);

        signal.Notify();
        events.Changed();
        return Result<BookDownloadDto>.Success(BookDownloadDto.From(download));
    }

    public Task<Result<BookDownloadDto>> PauseAsync(Guid id, CancellationToken ct = default)
        => TransitionAsync(id, [DownloadState.Queued, DownloadState.Running], DownloadState.Paused, ct);

    /// <summary>
    /// Resumes a paused download, or retries a failed one where it stopped.
    /// </summary>
    public Task<Result<BookDownloadDto>> ResumeAsync(Guid id, CancellationToken ct = default)
        => TransitionAsync(id, [DownloadState.Paused, DownloadState.Failed], DownloadState.Queued, ct);

    public Task<Result<BookDownloadDto>> CancelAsync(Guid id, CancellationToken ct = default)
        => TransitionAsync(id, [DownloadState.Queued, DownloadState.Running, DownloadState.Paused, DownloadState.Failed], DownloadState.Cancelled, ct);

    private async Task<Result<BookDownloadDto>> TransitionAsync(Guid id, DownloadState[] from, DownloadState to, CancellationToken ct)
    {
        var download = await db.Downloads.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (download is null)
        {
            return Result<BookDownloadDto>.NotFound();
        }

        if (!from.Contains(download.State))
        {
            return Result<BookDownloadDto>.Conflict($"A {download.State.ToString().ToLowerInvariant()} download cannot be {Verb(to)}.");
        }

        var wasRunning = download.State == DownloadState.Running;
        download.State = to;
        download.UpdatedAt = timeProvider.GetUtcNow();
        if (to == DownloadState.Queued)
        {
            download.Attempts = 0;
            download.LastError = null;
        }

        await db.SaveChangesAsync(ct);

        // A running transfer notices the new state when it is stopped; the runner then keeps or deletes its partial file.
        if (!(wasRunning && cancellations.Stop(id)) && to == DownloadState.Cancelled)
        {
            DeletePartialFile(download);
        }

        if (to == DownloadState.Queued)
        {
            signal.Notify();
        }

        events.Changed();
        return Result<BookDownloadDto>.Success(BookDownloadDto.From(download));
    }

    private void DeletePartialFile(BookDownload download)
    {
        if (download.FileName is null)
        {
            return;
        }

        var part = new OrbisPaths(options.Value.LibraryPath).BookFile(download.FileName) + OrbisPaths.PartialExtension;
        if (File.Exists(part))
        {
            File.Delete(part);
        }
    }

    private static string Verb(DownloadState state) => state switch
    {
        DownloadState.Paused => "paused",
        DownloadState.Queued => "resumed",
        _ => "cancelled",
    };
}
