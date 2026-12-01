namespace Sentium.Orbis.Contracts.Models;

/// <summary>
/// <see cref="Text"/> is plain text with <c>##</c> section headings. <see cref="Sections"/> lists every section heading,
/// so a caller can ask for one by name; <see cref="Truncated"/> says the text was cut at the requested size.
/// </summary>
public sealed record LibraryArticle(
    string Book,
    string BookTitle,
    string Article,
    string Title,
    string Text,
    IReadOnlyList<string> Sections,
    bool Truncated,
    string Link);
