using Sentium.Praxis.Contracts;

namespace Sentium.Orbis.Features.AgentTools;

internal static class LibraryToolMessages
{
    public const string Unavailable = "Error: The offline library could not be read right now.";
    public const string Empty = "The offline library has no books yet. A Sovereign can add Kiwix ZIM files on the Library page.";
    public const string NoMatches = "Nothing in the offline library matches this search. Try other words, or check the books with library_overview.";
    public const string NoQuery = "Error: No search query provided.";
    public const string NoArticle = "Error: Name the article by its title or path (as returned by library_search).";

    public const int DefaultTopK = 8;
    public const int MaxTopK = 20;
    public const int DefaultReadChars = 8_000;

    public static string ArticleNotFound(string article)
        => $"No article in the offline library matches \"{LibraryToolFormatter.OneLine(article, 120)}\". Use {ToolNames.SearchLibrary} to find it.";
}
