namespace Sentium.Orbis.Contracts.Models;

/// <summary>
/// <see cref="Article"/> is the article's path inside the book; <see cref="Link"/> opens it in the portal's reader.
/// </summary>
public sealed record LibrarySearchHit(string Book, string BookTitle, string Article, string Title, string Snippet, string Link);
