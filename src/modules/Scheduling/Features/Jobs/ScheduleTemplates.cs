namespace Sentium.Scheduling.Features.Jobs;

/// <summary>
/// The shipped templates. They are prompts only; the timeline planner agent has the read-only timeline tools they rely on.
/// There is no morning one: the Daily Brief (Aurora) covers the morning on Home.
/// </summary>
internal static class ScheduleTemplates
{
    private const string TimelineAgent = "TimelinePlanner";

    public static IReadOnlyList<ScheduleTemplate> All { get; } =
    [
        new(
            "weekly-digest",
            "Weekly digest",
            "Sunday at 18:00: what was completed, what slipped and what is coming next week.",
            TimelineAgent,
            "0 0 18 ? * SUN",
            """
            Write my weekly household digest using the timeline tools.
            1. What was completed in the last seven days.
            2. What slipped: tasks that became overdue or were rescheduled this week.
            3. What is coming in the next seven days, by day.
            End with at most three suggestions for the week ahead. Use headings and bullet points.
            """),
    ];
}
