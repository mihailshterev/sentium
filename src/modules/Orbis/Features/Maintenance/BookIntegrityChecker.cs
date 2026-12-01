using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Nuntius.Contracts;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Zim;

namespace Sentium.Orbis.Features.Maintenance;

/// <summary>
/// Verifies books against their built-in MD5: hand-copied books before they are first served, and every served book
/// again on a schedule, one per call and oldest verification first, since a full Wikipedia takes minutes to read. A
/// mismatch takes the book out of the manifest.
/// </summary>
internal sealed class BookIntegrityChecker(
    OrbisDbContext db,
    LibraryScanner scanner,
    LibraryNotifier notifier,
    LibraryEvents events,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<BookIntegrityChecker> logger)
{
    /// <summary>
    /// Verifies every book waiting for its first check (copied in by hand), then rescans so the good ones are served.
    /// </summary>
    /// <returns>The number of books checked.</returns>
    public async Task<int> VerifyPendingAsync(CancellationToken ct = default)
    {
        var pending = await db.Books.Where(b => b.Status == BookStatus.Verifying).OrderBy(b => b.SizeBytes).ToListAsync(ct);
        foreach (var book in pending)
        {
            await VerifyAsync(book, ct);
        }

        if (pending.Count > 0)
        {
            await scanner.ScanAsync(ct);
            events.Changed();
        }

        return pending.Count;
    }

    /// <returns>The book that was checked, or <see langword="null"/> when none was due.</returns>
    public async Task<Book?> VerifyNextDueAsync(TimeSpan interval, CancellationToken ct = default)
    {
        var dueBefore = timeProvider.GetUtcNow() - interval;
        var book = await db.Books
            .Where(b => b.Status == BookStatus.Active && (b.LastVerifiedAt == null || b.LastVerifiedAt < dueBefore))
            .OrderBy(b => b.LastVerifiedAt.HasValue)
            .ThenBy(b => b.LastVerifiedAt)
            .FirstOrDefaultAsync(ct);

        if (book is null)
        {
            return null;
        }

        if (!await VerifyAsync(book, ct))
        {
            await scanner.ScanAsync(ct);
            events.Changed();
        }

        return book;
    }

    /// <returns><see langword="true"/> when the archive is intact.</returns>
    private async Task<bool> VerifyAsync(Book book, CancellationToken ct)
    {
        var path = new OrbisPaths(options.Value.LibraryPath).BookFile(book.FileName);
        bool intact;
        try
        {
            intact = await ZimChecksum.VerifyAsync(path, ct: ct);
        }
        catch (Exception ex) when (ex is ZimFormatException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Book {FileName} could not be verified", book.FileName);
            intact = false;
        }

        if (intact)
        {
            book.LastVerifiedAt = timeProvider.GetUtcNow();
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Verified {FileName}", book.FileName);
            return true;
        }

        book.ChecksumFailed = true;
        book.LastError = "The archive's checksum does not match: the file is damaged or was altered. Replace it (download it again).";
        await db.SaveChangesAsync(ct);

        logger.LogError("Book {FileName} failed its integrity check and is not served", book.FileName);
        await notifier.NotifyAsync(
            NotificationSeverity.Critical,
            $"{book.Title} is damaged",
            $"{book.FileName} does not match its built-in checksum (a disk error, an incomplete copy or an altered file), so it is not served. Download it again from the Library page.",
            $"corrupt:{book.FileName}",
            ct);
        return false;
    }
}
