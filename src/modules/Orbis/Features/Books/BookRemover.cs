using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Removes a book: its file, its intro index and its catalogue row. The file is first renamed away from <c>.zim</c>, so
/// the scan that rewrites the manifest cannot pick it up again, and deleted only after kiwix has been told to drop it.
/// An older build of the same book on disk takes over, as after any other change.
/// </summary>
internal sealed class BookRemover(
    OrbisDbContext db,
    LibraryScanner scanner,
    LibraryEvents events,
    IOptions<OrbisOptions> options,
    ILogger<BookRemover> logger)
{
    private const string RemovingExtension = ".removing";

    /// <returns><see langword="false"/> when no such book exists.</returns>
    public async Task<bool> RemoveAsync(Guid id, CancellationToken ct = default)
    {
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (book is null)
        {
            return false;
        }

        var file = new OrbisPaths(options.Value.LibraryPath).BookFile(book.FileName);
        var removing = file + RemovingExtension;
        if (File.Exists(file))
        {
            File.Move(file, removing, overwrite: true);
        }

        // A full Wikipedia has millions of intros; delete them in one statement rather than through the change tracker.
        await db.Intros.Where(i => i.BookId == id).ExecuteDeleteAsync(ct);
        db.Books.Remove(book);
        await db.SaveChangesAsync(ct);

        await scanner.ScanAsync(ct);

        try
        {
            File.Delete(removing);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The file of the removed book {FileName} could not be deleted; delete {Path} by hand", book.FileName, removing);
        }

        logger.LogInformation("Removed the book {Title} ({FileName})", book.Title, book.FileName);
        events.Changed();
        return true;
    }
}
