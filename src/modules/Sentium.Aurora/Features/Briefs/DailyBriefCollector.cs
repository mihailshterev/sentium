using Sentium.Aurora.Common;
using Sentium.Aurora.Contracts;

namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// Gathers every module's section. Sources run one at a time: they share this scope's DbContexts, which are not
/// thread-safe.
/// </summary>
internal sealed class DailyBriefCollector(IEnumerable<IDailyBriefSource> sources, ILogger<DailyBriefCollector> logger)
{
    public async Task<IReadOnlyList<DailyBriefSection>> CollectAsync(DailyBriefContext context, CancellationToken ct)
    {
        var sections = new List<DailyBriefSection>();

        foreach (var source in sources.OrderBy(s => s.Order))
        {
            if (await CollectOneAsync(source, context, ct) is { } section)
            {
                sections.Add(section);
            }
        }

        return sections;
    }

    private async Task<DailyBriefSection?> CollectOneAsync(IDailyBriefSource source, DailyBriefContext context, CancellationToken ct)
    {
        try
        {
            var section = await source.CollectAsync(context, ct);
            return section is null ? null : Normalize(section);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Daily Brief source {Source} failed for {UserId}; leaving its section out", source.GetType().Name, context.UserId);
            return null;
        }
    }

    /// <summary>
    /// Clamps a section to what the card and the prompt can hold, and drops links that are not portal paths.
    /// </summary>
    private static DailyBriefSection? Normalize(DailyBriefSection section)
    {
        var items = section.Items
            .Where(item => !string.IsNullOrWhiteSpace(item.Text))
            .Take(AuroraLimits.ItemsPerSectionMax)
            .Select(item => new DailyBriefItem(
                AuroraLimits.Truncate(item.Text.Trim(), AuroraLimits.ItemTextMax),
                item.Tone,
                string.IsNullOrWhiteSpace(item.Detail) ? null : AuroraLimits.Truncate(item.Detail.Trim(), AuroraLimits.ItemDetailMax),
                IsPortalPath(item.Link) ? item.Link : null))
            .ToList();

        return items.Count == 0
            ? null
            : new DailyBriefSection(section.Key, AuroraLimits.Truncate(section.Title, AuroraLimits.SectionTitleMax), items);
    }

    private static bool IsPortalPath(string? link)
    {
        return link is { Length: > 0 and <= AuroraLimits.LinkMax }
            && link[0] == '/'
            && !link.StartsWith("//", StringComparison.Ordinal)
            && !link.Contains('\\', StringComparison.Ordinal);
    }
}
