namespace Sentium.Orbis.Contracts.Models;

/// <summary>
/// <see cref="Book"/> (a slug) and <see cref="Language"/> (ISO 639-3, as books declare it) narrow the search; both
/// <see langword="null"/> searches every book.
/// </summary>
public sealed record LibrarySearchQuery(string Text, int TopK, string? Book = null, string? Language = null);
