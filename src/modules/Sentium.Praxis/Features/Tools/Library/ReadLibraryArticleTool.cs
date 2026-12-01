using System.ComponentModel;
using Microsoft.Extensions.AI;
using Sentium.Orbis.Contracts;
using Sentium.Orbis.Contracts.Models;
using Sentium.Praxis.Contracts;

namespace Sentium.Praxis.Features.Tools.Library;

[AgentToolPolicy(RiskLevel = ToolRiskLevel.Low, Resource = ToolResource.Library, Action = ToolAction.Read)]
internal sealed class ReadLibraryArticleTool(ILibraryAgentAccess library, ILogger<ReadLibraryArticleTool> logger) : IAgentTool
{
    public AIFunction CreateFunction()
    {
        return AgentToolFunction.Create(
            this,
            ReadAsync,
            ToolNames.ReadLibraryArticle,
            "Read an article from the household's offline library as plain text, from the top or one section. Name it by " +
            "the book and article from library_search, or just by its title. Long articles are cut; the result lists the " +
            "sections, so ask for one to read further.");
    }

    public async Task<string> ReadAsync(
        [Description("The article's title or path, e.g. 'Water purification' or 'Water_purification'.")] string article,
        [Description("Optional book name from library_search or library_overview; without it every book is tried.")] string? book = null,
        [Description("Optional section heading to read, e.g. 'Boiling'.")] string? section = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(article))
        {
            return LibraryToolMessages.NoArticle;
        }

        try
        {
            var result = await library.ReadAsync(
                new LibraryReadRequest(article.Trim(), Blank(book), Blank(section), LibraryToolMessages.DefaultReadChars),
                ct);

            return result is null ? LibraryToolMessages.ArticleNotFound(article) : LibraryToolFormatter.FormatArticle(result);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Library article read failed");
            return LibraryToolMessages.Unavailable;
        }
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
