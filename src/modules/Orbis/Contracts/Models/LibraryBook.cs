namespace Sentium.Orbis.Contracts.Models;

/// <summary>
/// <see cref="Slug"/> names the book in tool calls and links. <see cref="FullTextSearch"/> is <see langword="false"/>
/// for books built without a full-text index; they are still searched by title.
/// </summary>
public sealed record LibraryBook(
    string Slug,
    string Title,
    string Description,
    string Language,
    int ArticleCount,
    DateOnly? Date,
    bool FullTextSearch);
