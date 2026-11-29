using Microsoft.EntityFrameworkCore;
using Sentium.Aurora.Contracts;
using Sentium.Praxis.Data;
using Sentium.Praxis.Features.Workflows.Squad;

namespace Sentium.Praxis.Features.DailyBrief;

/// <summary>
/// The workflow-run part of the Daily Brief: how many runs finished since the last brief, and those whose answer was
/// rated high or critical risk. A run that failed is not told apart here - its failure already reaches the Inbox as a
/// warning, which the Inbox section lists.
/// </summary>
internal sealed class WorkflowRunsBriefSource(PraxisDbContext db) : IDailyBriefSource
{
    private const string OrchestrationLink = "/orchestration";
    private const string UntitledRun = "Workflow run";
    private const int FlaggedMax = 5;

    private static readonly string[] FlaggedRisks = [nameof(RiskLevel.High), nameof(RiskLevel.Critical)];

    public int Order => 30;

    public async Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct)
    {
        var since = context.Since.UtcDateTime;
        var runs = db.WorkflowRuns.AsNoTracking().Where(r => r.UserId == context.UserId && r.CompletedAt >= since);

        var finished = await runs.CountAsync(ct);
        if (finished == 0)
        {
            return null;
        }

        var flagged = await runs
            .Where(r => FlaggedRisks.Contains(r.Risk))
            .OrderByDescending(r => r.CompletedAt)
            .Take(FlaggedMax)
            .Select(r => new { r.Id, r.Title, r.Risk })
            .ToListAsync(ct);

        var summary = new DailyBriefItem(
            finished == 1 ? "1 workflow run finished since your last brief" : $"{finished} workflow runs finished since your last brief",
            DailyBriefTone.Good,
            Link: OrchestrationLink);

        var items = flagged.Select(r => new DailyBriefItem(
            r.Title ?? UntitledRun,
            r.Risk == nameof(RiskLevel.Critical) ? DailyBriefTone.Critical : DailyBriefTone.Warning,
            $"Answer rated {r.Risk.ToLowerInvariant()} risk",
            $"{OrchestrationLink}/runs/{r.Id}"));

        return new DailyBriefSection("runs", "Overnight runs", [summary, .. items]);
    }
}
