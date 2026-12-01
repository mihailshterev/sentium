using System.ComponentModel;
using Microsoft.Extensions.AI;
using Sentium.Orbis.Contracts;
using Sentium.Orbis.Contracts.Models;
using Sentium.Praxis.Contracts;

namespace Sentium.Praxis.Features.Tools.Library;

[AgentToolPolicy(RiskLevel = ToolRiskLevel.Low, Resource = ToolResource.Library, Action = ToolAction.Search)]
internal sealed class SearchLibraryTool(ILibraryAgentAccess library, ILogger<SearchLibraryTool> logger) : IAgentTool
{
    public AIFunction CreateFunction()
    {
        return AgentToolFunction.Create(
            this,
            SearchAsync,
            ToolNames.SearchLibrary,
            "Search the household's offline library of world knowledge (Wikipedia and other Kiwix archives, available " +
            "without internet) by meaning and keywords. Returns matching articles with a snippet, their book and article " +
            "name, and a link. Use it for general knowledge, facts, history, science, medicine, how-tos and reference questions.");
    }

    public async Task<string> SearchAsync(
        [Description("What to look for, as a question or keywords, e.g. 'how to make water safe to drink' or 'Treaty of Versailles'.")] string query,
        [Description("Optional book name (from library_overview) to search only that book.")] string? book = null,
        [Description("Maximum number of results (1-20).")] int? topK = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return LibraryToolMessages.NoQuery;
        }

        try
        {
            var limit = Math.Clamp(topK ?? LibraryToolMessages.DefaultTopK, 1, LibraryToolMessages.MaxTopK);
            var hits = await library.SearchAsync(
                new LibrarySearchQuery(query.Trim(), limit, string.IsNullOrWhiteSpace(book) ? null : book.Trim()),
                ct);

            return hits.Count == 0 ? LibraryToolMessages.NoMatches : LibraryToolFormatter.FormatHits(hits);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Library search failed");
            return LibraryToolMessages.Unavailable;
        }
    }
}
