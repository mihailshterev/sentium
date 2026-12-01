using Microsoft.EntityFrameworkCore;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Read side of the book catalogue.
/// </summary>
internal sealed class LibraryCatalog(OrbisDbContext db)
{
    /// <summary>
    /// Largest first: the order in which a lookup without a book name tries the books.
    /// </summary>
    public async Task<IReadOnlyList<Book>> GetActiveAsync(CancellationToken ct = default)
    {
        return await db.Books.AsNoTracking()
            .Where(b => b.Status == BookStatus.Active)
            .OrderByDescending(b => b.ArticleCount)
            .ThenBy(b => b.Title)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Book>> ListAllAsync(CancellationToken ct = default)
    {
        return await db.Books.AsNoTracking()
            .OrderBy(b => b.Status)
            .ThenBy(b => b.Title)
            .ThenBy(b => b.FileName)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, IntroIndexProgress>> GetIndexProgressAsync(CancellationToken ct = default)
    {
        return await db.IntroProgress.AsNoTracking().ToDictionaryAsync(p => p.BookId, ct);
    }

    public async Task<byte[]?> GetIllustrationAsync(Guid id, CancellationToken ct = default)
    {
        return await db.Books.AsNoTracking()
            .Where(b => b.Id == id)
            .Select(b => b.Illustration)
            .FirstOrDefaultAsync(ct);
    }
}
