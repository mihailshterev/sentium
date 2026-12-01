using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Deletes older builds of a book once a newer one is active and verified, keeping the newest
/// <c>keepPreviousVersions</c> of them. A book whose newer build has not been verified yet keeps every old one: it may
/// still be needed if the new file turns out damaged.
/// </summary>
internal sealed class LibraryPruner(OrbisDbContext db, IOptions<OrbisOptions> options, ILogger<LibraryPruner> logger)
{
    public async Task<int> PruneAsync(int keepPreviousVersions, CancellationToken ct = default)
    {
        var books = await db.Books.Where(b => b.Status == BookStatus.Active || b.Status == BookStatus.Superseded).ToListAsync(ct);
        var paths = new OrbisPaths(options.Value.LibraryPath);
        var removed = 0;

        foreach (var book in SelectPrunable(books, keepPreviousVersions))
        {
            var file = paths.BookFile(book.FileName);
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }

                db.Books.Remove(book);
                removed++;
                logger.LogInformation("Removed {FileName}, an older build of {Title}", book.FileName, book.Title);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not remove the older build {FileName}", book.FileName);
            }
        }

        await db.SaveChangesAsync(ct);
        return removed;
    }

    internal static IEnumerable<Book> SelectPrunable(IEnumerable<Book> books, int keepPreviousVersions)
    {
        foreach (var group in books.GroupBy(b => b.Slug, StringComparer.Ordinal))
        {
            var active = group.FirstOrDefault(b => b.Status == BookStatus.Active);
            if (active?.LastVerifiedAt is null)
            {
                continue;
            }

            var older = group
                .Where(b => b.Status == BookStatus.Superseded)
                .OrderByDescending(b => b.Date ?? DateOnly.MinValue)
                .ThenByDescending(b => b.FileModifiedAt);

            foreach (var book in older.Skip(Math.Max(0, keepPreviousVersions)))
            {
                yield return book;
            }
        }
    }
}
