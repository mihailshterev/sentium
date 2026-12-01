using Microsoft.Extensions.AI;
using Sentium.Orbis.Contracts;
using Sentium.Praxis.Contracts;

namespace Sentium.Praxis.Features.Tools.Library;

[AgentToolPolicy(RiskLevel = ToolRiskLevel.Low, Resource = ToolResource.Library, Action = ToolAction.Read)]
internal sealed class LibraryOverviewTool(ILibraryAgentAccess library, ILogger<LibraryOverviewTool> logger) : IAgentTool
{
    public AIFunction CreateFunction()
    {
        return AgentToolFunction.Create(
            this,
            GetAsync,
            ToolNames.LibraryOverview,
            "List the books in the household's offline library (Wikipedia, Stack Exchange, Gutenberg and other Kiwix " +
            "archives that work without internet): title, book name, language, article count and date.");
    }

    public async Task<string> GetAsync(CancellationToken ct = default)
    {
        try
        {
            var overview = await library.GetOverviewAsync(ct);
            return overview.Books.Count == 0 ? LibraryToolMessages.Empty : LibraryToolFormatter.FormatOverview(overview);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Library overview failed");
            return LibraryToolMessages.Unavailable;
        }
    }
}
