using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Zim;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Reconciles the books folder with the catalogue: new or changed files are read (metadata only, a few small reads
/// even for a 100 GB archive), vanished files become <see cref="BookStatus.Missing"/>, and of several versions of the
/// same book only the newest stays active. Then the manifest is rewritten if the active set changed.
/// </summary>
internal sealed class LibraryScanner(
    OrbisDbContext db,
    IOptions<OrbisOptions> options,
    LibraryManifestWriter manifestWriter,
    LibraryScanLock scanLock,
    TimeProvider timeProvider,
    ILogger<LibraryScanner> logger)
{
    private const string FullTextIndexPath = "fulltext/xapian";

    public async Task<LibraryScanResult> ScanAsync(CancellationToken ct = default)
    {
        using var exclusive = await scanLock.AcquireAsync(ct);

        var paths = new OrbisPaths(options.Value.LibraryPath);
        Directory.CreateDirectory(paths.Books);

        var now = timeProvider.GetUtcNow();
        var books = await db.Books.ToListAsync(ct);
        var byFile = books.ToDictionary(b => b.FileName, StringComparer.Ordinal);
        var present = new HashSet<string>(StringComparer.Ordinal);
        int added = 0, updated = 0;

        foreach (var file in new DirectoryInfo(paths.Books).EnumerateFiles("*" + OrbisPaths.ZimExtension))
        {
            ct.ThrowIfCancellationRequested();
            present.Add(file.Name);

            var modifiedAt = WholeSeconds(file.LastWriteTimeUtc);
            if (byFile.TryGetValue(file.Name, out var book) && book.SizeBytes == file.Length && book.FileModifiedAt == modifiedAt && book.Status != BookStatus.Missing)
            {
                book.LastSeenAt = now;
                continue;
            }

            if (book is null)
            {
                book = new Book { Id = Guid.CreateVersion7(), FileName = file.Name, Source = BookSource.Sideloaded, AddedAt = now };
                db.Books.Add(book);
                books.Add(book);
                added++;
            }
            else
            {
                updated++;
            }

            book.SizeBytes = file.Length;
            book.FileModifiedAt = modifiedAt;
            book.LastSeenAt = now;
            ReadArchive(book, file.FullName);
        }

        var missing = 0;
        foreach (var book in books.Where(b => !present.Contains(b.FileName)))
        {
            if (book.Status != BookStatus.Missing)
            {
                logger.LogWarning("Book file {FileName} is gone from the library", book.FileName);
                book.Status = BookStatus.Missing;
            }

            missing++;
        }

        AssignStatuses(books.Where(b => present.Contains(b.FileName)));
        await db.SaveChangesAsync(ct);

        var active = books.Where(b => b.Status == BookStatus.Active).ToList();
        var manifestChanged = await manifestWriter.WriteAsync(paths, active, ct);

        return new LibraryScanResult(active.Count, added, updated, missing, books.Count(b => b.Status == BookStatus.Invalid), manifestChanged);
    }

    /// <summary>
    /// Re-decided on every scan, so removing the newer copy of a book brings the older one back. A file is only served
    /// once its checksum has been verified. Of files sharing an archive id the first added wins (kiwix cannot serve
    /// both); of versions sharing a slug the newest build wins.
    /// </summary>
    internal static void AssignStatuses(IEnumerable<Book> presentBooks)
    {
        var readable = new List<Book>();
        foreach (var book in presentBooks)
        {
            if (book.ZimId is null)
            {
                book.Status = BookStatus.Invalid;
            }
            else if (book.ChecksumFailed)
            {
                book.Status = BookStatus.Corrupt;
            }
            else if (book.LastVerifiedAt is null)
            {
                book.Status = BookStatus.Verifying;
            }
            else
            {
                readable.Add(book);
            }
        }

        var unique = new List<Book>();
        foreach (var group in readable.GroupBy(b => b.ZimId))
        {
            var ordered = group.OrderBy(b => b.AddedAt).ThenBy(b => b.FileName, StringComparer.Ordinal).ToList();
            unique.Add(ordered[0]);
            foreach (var duplicate in ordered.Skip(1))
            {
                duplicate.Status = BookStatus.Invalid;
                duplicate.LastError = $"Same archive as {ordered[0].FileName}.";
            }
        }

        foreach (var group in unique.GroupBy(b => b.Slug, StringComparer.Ordinal))
        {
            var ordered = group
                .OrderByDescending(b => b.Date ?? DateOnly.MinValue)
                .ThenByDescending(b => b.FileModifiedAt)
                .ToList();

            ordered[0].Status = BookStatus.Active;
            ordered[0].LastError = null;
            foreach (var older in ordered.Skip(1))
            {
                older.Status = BookStatus.Superseded;
                older.LastError = null;
            }
        }
    }

    private static DateTimeOffset WholeSeconds(DateTime utc)
        => new(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);

    private void ReadArchive(Book book, string path)
    {
        book.Slug = BookNaming.Slug(book.FileName);

        try
        {
            using var archive = ZimArchive.Open(path);
            var metadata = archive.ReadMetadata();

            book.ZimId = archive.Header.Uuid;
            book.Name = Clip(metadata.Name, OrbisLimits.NameMax);
            book.Flavour = Clip(metadata.Flavour, OrbisLimits.NameMax);
            book.Title = Clip(metadata.Title, OrbisLimits.TitleMax);
            book.Description = Clip(metadata.Description, OrbisLimits.DescriptionMax);
            book.Language = Clip(metadata.Language, OrbisLimits.LanguageMax);
            book.Creator = Clip(metadata.Creator, OrbisLimits.NameMax);
            book.Publisher = Clip(metadata.Publisher, OrbisLimits.NameMax);
            book.Tags = Clip(metadata.Tags, OrbisLimits.TagsMax);
            book.Date = metadata.Date;
            book.ArticleCount = metadata.ArticleCount;
            book.MediaCount = metadata.MediaCount;
            book.Illustration = archive.GetIllustration();
            book.HasFullTextIndex = archive.FindEntry('X', FullTextIndexPath) is not null;
            book.LastError = null;

            // A changed file is a different file: whatever was known about the old one's checksum no longer applies.
            book.ChecksumFailed = false;
            book.LastVerifiedAt = null;

            logger.LogInformation("Found book {Title} ({FileName}, {ArticleCount} articles)", book.Title, book.FileName, book.ArticleCount);
        }
        catch (Exception ex) when (ex is ZimFormatException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Book file {FileName} is not a readable ZIM archive", book.FileName);

            book.ZimId = null;
            book.Title = book.Title.Length > 0 ? book.Title : BookNaming.FileStem(book.FileName);
            book.LastError = Clip(ex.Message, OrbisLimits.ErrorMax);
        }
    }

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];
}
