namespace Sentium.Orbis.Features.Kiwix;

/// <summary>
/// <see cref="BookStem"/> is the book's file name without <c>.zim</c> (kiwix' name for it in URLs); <see cref="Path"/>
/// is the article path inside the archive, unescaped.
/// </summary>
internal sealed record KiwixSearchItem(string BookStem, string Path, string Title, string Snippet);
