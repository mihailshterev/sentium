using Sentium.Aurora.Features.Briefs;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Aurora;

public sealed class DailyBriefTimingTests
{
    private static readonly TimeZoneInfo Sofia = TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia");
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    [Fact]
    public void LocalDate_FollowsTheUsersZone()
    {
        var timing = new DailyBriefTiming(true, Sofia, new TimeOnly(7, 30));

        // 23:30 UTC on the 29th is already the 30th in Sofia (UTC+2).
        Assert.Equal(new DateOnly(2026, 11, 30), timing.LocalDate(new DateTimeOffset(2026, 11, 29, 23, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void IsDue_OnlyOnceTheLocalBriefTimeHasPassed()
    {
        var timing = new DailyBriefTiming(true, NewYork, new TimeOnly(7, 30));

        // 07:30 in New York (UTC-5 in November) is 12:30 UTC.
        Assert.False(timing.IsDue(new DateTimeOffset(2026, 11, 29, 12, 29, 0, TimeSpan.Zero)));
        Assert.True(timing.IsDue(new DateTimeOffset(2026, 11, 29, 12, 30, 0, TimeSpan.Zero)));
        Assert.True(timing.IsDue(new DateTimeOffset(2026, 11, 29, 22, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void IsDue_IsFalseWhenDisabled()
    {
        var timing = new DailyBriefTiming(false, Sofia, new TimeOnly(0, 0));

        Assert.False(timing.IsDue(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void IsDue_AfterMidnight_WaitsForTheNewDaysBriefTime()
    {
        var timing = new DailyBriefTiming(true, Sofia, new TimeOnly(8, 0));

        // 00:30 local on the 30th: the previous day's brief time has passed, but this day's has not.
        Assert.False(timing.IsDue(new DateTimeOffset(2026, 11, 29, 22, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void ScheduledFor_UsesTheOffsetInForceThatDay()
    {
        var timing = new DailyBriefTiming(true, Sofia, new TimeOnly(8, 0));

        Assert.Equal(new DateTimeOffset(2026, 7, 1, 5, 0, 0, TimeSpan.Zero), timing.ScheduledFor(new DateOnly(2026, 7, 1)));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero), timing.ScheduledFor(new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void ScheduledFor_InsideTheSpringForwardGap_MovesToTheFirstValidMinute()
    {
        // Sofia skips 03:00-04:00 on 29 March 2026, so 03:30 does not exist that day.
        var timing = new DailyBriefTiming(true, Sofia, new TimeOnly(3, 30));

        var scheduled = timing.ScheduledFor(new DateOnly(2026, 3, 29));

        Assert.Equal(new DateTimeOffset(2026, 3, 29, 4, 0, 0, TimeSpan.FromHours(3)), scheduled);
    }
}
