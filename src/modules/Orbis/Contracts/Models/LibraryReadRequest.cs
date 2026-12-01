namespace Sentium.Orbis.Contracts.Models;

/// <summary>
/// <see cref="Article"/> is a path or a title. Without <see cref="Book"/> every book is tried, largest first. Without
/// <see cref="Section"/> the article is read from the top.
/// </summary>
public sealed record LibraryReadRequest(string Article, string? Book, string? Section, int MaxChars);
