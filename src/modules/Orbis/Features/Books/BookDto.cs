using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Maintenance;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// <see cref="Slug"/> is also the name kiwix serves the book under, so the portal builds reader URLs from it.
/// </summary>
internal sealed record BookDto(
    Guid Id,
    string Slug,
    string FileName,
    string Title,
    string Description,
    string Language,
    string Flavour,
    DateOnly? Date,
    int ArticleCount,
    int MediaCount,
    long SizeBytes,
    bool HasIllustration,
    bool FullTextSearch,
    BookStatus Status,
    BookSource Source,
    string? LastError,
    DateTimeOffset AddedAt,
    DateTimeOffset? LastVerifiedAt,
    IntroIndexState? IndexState,
    int IndexedArticles,
    int IndexTotal,
    BookUpdateDto? Update)
{
    public static BookDto From(Book book, IntroIndexProgress? index = null, BookUpdateDto? update = null)
    {
        ArgumentNullException.ThrowIfNull(book);

        return new BookDto(
            book.Id,
            book.Slug,
            book.FileName,
            book.Title,
            book.Description,
            book.Language,
            book.Flavour,
            book.Date,
            book.ArticleCount,
            book.MediaCount,
            book.SizeBytes,
            book.Illustration is { Length: > 0 },
            book.HasFullTextIndex,
            book.Status,
            book.Source,
            book.LastError,
            book.AddedAt,
            book.LastVerifiedAt,
            index?.State,
            index?.Indexed ?? 0,
            index?.TotalArticles ?? 0,
            update);
    }
}
