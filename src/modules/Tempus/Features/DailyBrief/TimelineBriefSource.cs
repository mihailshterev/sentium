using System.Globalization;
using Sentium.Aurora.Contracts;
using Sentium.Tempus.Contracts.Models;
using Sentium.Tempus.Features.Overview;
using Sentium.Tempus.Features.Tasks;

namespace Sentium.Tempus.Features.DailyBrief;

/// <summary>
/// The timeline part of the Daily Brief: today's Calendar Events and open Tasks, what is overdue, and the agent
/// suggestions still waiting for an answer.
/// </summary>
internal sealed class TimelineBriefSource(ITimelineOverviewService overview) : IDailyBriefSource
{
    private const string TimelineLink = "/timeline";
    private const int TodayOnly = 1;
    private const int OverdueListedMax = 3;

    public int Order => 10;

    public async Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct)
    {
        var upcoming = await overview.GetUpcomingAsync(context.Today, TodayOnly, ct);
        var items = new List<DailyBriefItem>();

        items.AddRange(upcoming.Events.Select(ToEventItem));
        items.AddRange(upcoming.Next.Select(ToTaskItem));

        var overdue = upcoming.Overdue.Take(OverdueListedMax).ToList();
        items.AddRange(overdue.Select(ToOverdueItem));

        var unlisted = upcoming.OverdueCount - overdue.Count;
        if (unlisted > 0)
        {
            items.Add(new DailyBriefItem(
                unlisted == 1 ? "1 more overdue task" : $"{unlisted} more overdue tasks",
                DailyBriefTone.Warning,
                Link: TimelineLink));
        }

        if (upcoming.PendingProposals > 0)
        {
            items.Add(new DailyBriefItem(
                upcoming.PendingProposals == 1 ? "1 suggestion waiting for your answer" : $"{upcoming.PendingProposals} suggestions waiting for your answer",
                Link: TimelineLink));
        }

        return items.Count == 0 ? null : new DailyBriefSection("timeline", "Today", items);
    }

    private static DailyBriefItem ToEventItem(TimelineTaskDto calendarEvent)
    {
        var detail = calendarEvent.StartTime is { } start ? FormatTime(start) : "All day";
        return new DailyBriefItem(calendarEvent.Title, Detail: detail, Link: TimelineLink);
    }

    private static DailyBriefItem ToTaskItem(TimelineTaskDto task)
    {
        var detail = task.Priority switch
        {
            TimelineTaskPriority.Urgent => "Urgent",
            TimelineTaskPriority.High => "High priority",
            _ => task.StartTime is { } start ? FormatTime(start) : null,
        };

        var tone = task.Priority == TimelineTaskPriority.Urgent ? DailyBriefTone.Warning : DailyBriefTone.Neutral;
        return new DailyBriefItem(task.Title, tone, detail, TimelineLink);
    }

    /// <summary>
    /// A task pinned to a month has no day of its own, so it shows just "Overdue".
    /// </summary>
    private static DailyBriefItem ToOverdueItem(TimelineTaskDto task)
    {
        var detail = (task.DueDate ?? task.Date) is { } due
            ? $"Overdue since {due.ToString("d MMM", CultureInfo.InvariantCulture)}"
            : "Overdue";

        return new DailyBriefItem(task.Title, DailyBriefTone.Warning, detail, TimelineLink);
    }

    private static string FormatTime(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}
