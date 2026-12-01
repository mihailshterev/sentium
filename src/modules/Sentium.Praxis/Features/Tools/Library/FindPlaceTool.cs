using System.ComponentModel;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.AI;
using Sentium.Orbis.Contracts;
using Sentium.Orbis.Contracts.Models;
using Sentium.Praxis.Contracts;

namespace Sentium.Praxis.Features.Tools.Library;

[AgentToolPolicy(RiskLevel = ToolRiskLevel.Low, Resource = ToolResource.Library, Action = ToolAction.Search)]
internal sealed class FindPlaceTool(ILibraryAgentAccess library, ILogger<FindPlaceTool> logger) : IAgentTool
{
    private const int MaxPlaces = 5;

    public AIFunction CreateFunction()
    {
        return AgentToolFunction.Create(
            this,
            FindAsync,
            ToolNames.FindPlace,
            "Find a place (country, city, village, neighbourhood, mountain, building, …) on the household's offline maps " +
            "and in its offline library: its coordinates, a link that opens it on the offline map and, when the library " +
            "has one, its article. Works without internet.");
    }

    public async Task<string> FindAsync(
        [Description("The place's name, e.g. 'Sofia' or 'Mount Everest'.")] string name,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Error: Name the place to find.";
        }

        try
        {
            var places = await library.FindPlacesAsync(name.Trim(), MaxPlaces, ct);
            if (places.Count == 0)
            {
                return $"No place named \"{LibraryToolFormatter.OneLine(name, 120)}\" is on the offline maps or in the offline library. Try {ToolNames.SearchLibrary}.";
            }

            var builder = new StringBuilder();
            builder.AppendLine(CultureInfo.InvariantCulture, $"[Places - {places.Count}]");
            foreach (var place in places)
            {
                builder.AppendLine(Describe(place));
            }

            return builder.ToString().TrimEnd();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Library place search failed");
            return LibraryToolMessages.Unavailable;
        }
    }

    private static string Describe(LibraryPlace place)
    {
        var title = $"\"{LibraryToolFormatter.OneLine(place.Title, 160)}\"";
        var at = string.Create(CultureInfo.InvariantCulture, $"at {place.Latitude:0.#####}, {place.Longitude:0.#####}");
        if (place.Link is not null)
        {
            return $"- {title} {at} (article in book {place.Book}: {LibraryToolFormatter.OneLine(place.Article ?? string.Empty, 200)}) - Article: {place.Link} - Map: {place.MapLink}";
        }

        var kind = place.KindDetail ?? place.Kind;
        var local = place.LocalName is null ? string.Empty : $", locally \"{LibraryToolFormatter.OneLine(place.LocalName, 160)}\"";
        return $"- {title} ({kind}{local}) {at} - Map: {place.MapLink}";
    }
}
