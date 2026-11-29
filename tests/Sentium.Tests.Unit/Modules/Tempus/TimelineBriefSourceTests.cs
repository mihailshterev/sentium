using NSubstitute;
using Sentium.Aurora.Contracts;
using Sentium.Tempus.Contracts.Models;
using Sentium.Tempus.Features.DailyBrief;
using Sentium.Tempus.Features.Overview;
using Sentium.Tempus.Features.Tasks;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Tempus;

public sealed class TimelineBriefSourceTests
{
    private static readonly DateOnly Today = new(2026, 11, 29);
    private static readonly DailyBriefContext Context = new(Guid.NewGuid(), Today, TimeZoneInfo.Utc, DateTimeOffset.UnixEpoch);

    private readonly ITimelineOverviewService _overview = Substitute.For<ITimelineOverviewService>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AClearDay_GivesNoSection()
    {
        Upcoming(new UpcomingDto(Today, 1, [], 0, [], 0, []));

        Assert.Null(await new TimelineBriefSource(_overview).CollectAsync(Context, Ct));
    }

    [Fact]
    public async Task ListsEventsTasksOverdueAndProposals()
    {
        Upcoming(new UpcomingDto(
            Today,
            1,
            Overdue: [Entry("Tax return", TimelineEntryKind.Task, date: new DateOnly(2026, 11, 20))],
            OverdueCount: 2,
            Next: [Entry("Pay rent", TimelineEntryKind.Task, priority: TimelineTaskPriority.Urgent)],
            PendingProposals: 1,
            Events: [Entry("Dentist", TimelineEntryKind.CalendarEvent, new TimeOnly(9, 30)), Entry("Holiday", TimelineEntryKind.CalendarEvent)]));

        var section = await new TimelineBriefSource(_overview).CollectAsync(Context, Ct);

        Assert.NotNull(section);
        Assert.Equal(
            ["Dentist", "Holiday", "Pay rent", "Tax return", "1 more overdue task", "1 suggestion waiting for your answer"],
            section.Items.Select(i => i.Text));
        Assert.Equal(["09:30", "All day", "Urgent", "Overdue since 20 Nov", null, null], section.Items.Select(i => i.Detail));
        Assert.Equal(
            [DailyBriefTone.Neutral, DailyBriefTone.Neutral, DailyBriefTone.Warning, DailyBriefTone.Warning, DailyBriefTone.Warning, DailyBriefTone.Neutral],
            section.Items.Select(i => i.Tone));
        Assert.All(section.Items, i => Assert.Equal("/timeline", i.Link));
    }

    private void Upcoming(UpcomingDto upcoming)
    {
        _overview.GetUpcomingAsync(Today, 1, Arg.Any<CancellationToken>()).Returns(upcoming);
    }

    private static TimelineTaskDto Entry(
        string title,
        TimelineEntryKind kind,
        TimeOnly? start = null,
        TimelineTaskPriority priority = TimelineTaskPriority.Normal,
        DateOnly? date = null)
    {
        var day = date ?? Today;
        return new TimelineTaskDto(
            Guid.NewGuid(), kind, title, null, day.Year, day.Month, day, start, null, null, priority,
            TimelineTaskStatus.Todo, null, [], null, TimelineAuthorKind.User, null, 0, null, null, false, null, null, false,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
    }
}
