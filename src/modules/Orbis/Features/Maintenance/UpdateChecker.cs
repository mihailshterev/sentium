using Microsoft.EntityFrameworkCore;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Maintenance;

/// <summary>
/// Compares the installed books with the cached catalog: a newer build of the same book (same name and flavour) is an
/// update. Nothing is checked or downloaded on its own: a Sovereign refreshes the catalog and starts each update.
/// </summary>
internal sealed class UpdateChecker(OrbisDbContext db)
{
    private static readonly DownloadState[] OpenDownloadStates = [DownloadState.Queued, DownloadState.Running, DownloadState.Verifying, DownloadState.Paused];

    /// <returns>The available update of each active book that has one, by book id.</returns>
    public async Task<IReadOnlyDictionary<Guid, BookUpdateDto>> FindUpdatesAsync(CancellationToken ct = default)
    {
        var books = await db.Books.AsNoTracking().Where(b => b.Status == BookStatus.Active).ToListAsync(ct);
        var names = books.Select(b => b.Name).Distinct().ToList();
        var entries = await db.CatalogEntries.AsNoTracking().Where(e => names.Contains(e.Name)).ToListAsync(ct);
        var downloads = await db.Downloads.AsNoTracking()
            .Where(d => names.Contains(d.Name) && OpenDownloadStates.Contains(d.State))
            .Select(d => new { d.Id, d.CatalogEntryId })
            .ToListAsync(ct);

        return Match(books, entries).ToDictionary(
            u => u.Book.Id,
            u => new BookUpdateDto(u.Entry.Id, u.Entry.Date, u.Entry.SizeBytes, downloads.FirstOrDefault(d => d.CatalogEntryId == u.Entry.Id)?.Id));
    }

    internal static IReadOnlyList<UpdateCandidate> Match(IEnumerable<Book> activeBooks, IReadOnlyCollection<CatalogEntry> entries)
    {
        var updates = new List<UpdateCandidate>();
        foreach (var book in activeBooks)
        {
            var newest = entries
                .Where(e => e.Name == book.Name && e.Flavour == book.Flavour && e.Id != book.ZimId)
                .Where(e => (e.Date ?? DateOnly.MinValue) > (book.Date ?? DateOnly.MinValue))
                .OrderByDescending(e => e.Date)
                .FirstOrDefault();

            if (newest is not null)
            {
                updates.Add(new UpdateCandidate(book, newest));
            }
        }

        return updates;
    }
}
