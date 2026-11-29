using System.Globalization;
using Quartz;
using Quartz.Impl.Matchers;
using Sentium.Aurora.Contracts;
using Sentium.Praxis.Contracts;
using Sentium.Scheduling.Features.Jobs;

namespace Sentium.Scheduling.Features.DailyBrief;

/// <summary>
/// The Schedules part of the Daily Brief: the user's Schedules that fire during the rest of today, and those whose last
/// run since the previous brief did not complete.
/// </summary>
internal sealed class SchedulesBriefSource(ISchedulerFactory schedulerFactory, TimeProvider timeProvider) : IDailyBriefSource
{
    private const string SchedulerLink = "/scheduler";
    private const string UnnamedSchedule = "Unnamed schedule";

    public int Order => 40;

    public async Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct)
    {
        var scheduler = await schedulerFactory.GetScheduler(ct);
        var jobKeys = await scheduler.GetJobKeys(GroupMatcher<JobKey>.GroupEquals(SchedulerDefaults.GroupFor(context.UserId)), ct);

        var now = timeProvider.GetUtcNow();
        var endOfDay = StartOf(context.Today.AddDays(1), context.TimeZone);
        var upcoming = new List<(DateTimeOffset At, DailyBriefItem Item)>();
        var failed = new List<DailyBriefItem>();

        foreach (var jobKey in jobKeys)
        {
            if (await scheduler.GetJobDetail(jobKey, ct) is not { } detail)
            {
                continue;
            }

            var name = detail.JobDataMap.Find(ScheduledJobData.JobName) ?? UnnamedSchedule;

            if (await NextFireTodayAsync(scheduler, jobKey, now, endOfDay, ct) is { } next)
            {
                var local = TimeZoneInfo.ConvertTime(next, context.TimeZone);
                upcoming.Add((next, new DailyBriefItem(name, Detail: local.ToString("HH:mm", CultureInfo.InvariantCulture), Link: SchedulerLink)));
            }

            if (ScheduleLastRun.Read(detail.JobDataMap) is { } lastRun
                && lastRun.At >= context.Since
                && lastRun.Status != nameof(UnattendedRunStatus.Completed))
            {
                failed.Add(new DailyBriefItem(name, DailyBriefTone.Warning, $"Last run: {Describe(lastRun.Status)}", SchedulerLink));
            }
        }

        IReadOnlyList<DailyBriefItem> items = [.. failed, .. upcoming.OrderBy(u => u.At).Select(u => u.Item)];
        return items.Count == 0 ? null : new DailyBriefSection("schedules", "Schedules", items);
    }

    /// <summary>
    /// The next fire before the end of the local day, skipping a paused Schedule.
    /// </summary>
    private static async Task<DateTimeOffset?> NextFireTodayAsync(
        IScheduler scheduler,
        JobKey jobKey,
        DateTimeOffset now,
        DateTimeOffset endOfDay,
        CancellationToken ct)
    {
        foreach (var trigger in await scheduler.GetTriggersOfJob(jobKey, ct))
        {
            if (await scheduler.GetTriggerState(trigger.Key, ct) == TriggerState.Paused)
            {
                continue;
            }

            if (trigger.GetNextFireTimeUtc() is { } next && next >= now && next < endOfDay)
            {
                return next;
            }
        }

        return null;
    }

    private static DateTimeOffset StartOf(DateOnly date, TimeZoneInfo zone)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight));
    }

    private static string Describe(string status)
    {
        return status switch
        {
            nameof(UnattendedRunStatus.TimedOut) => "timed out",
            nameof(UnattendedRunStatus.Interrupted) => "interrupted",
            nameof(UnattendedRunStatus.Cancelled) => "cancelled",
            _ => "failed",
        };
    }
}
