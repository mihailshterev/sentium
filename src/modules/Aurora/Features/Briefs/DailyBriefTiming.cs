namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// When a user's brief is written: <see cref="Time"/> on each local day in <see cref="TimeZone"/>.
/// </summary>
internal sealed record DailyBriefTiming(bool IsEnabled, TimeZoneInfo TimeZone, TimeOnly Time)
{
    /// <summary>
    /// Longest daylight-saving gap any zone has; a brief time inside one moves to the first valid minute after it.
    /// </summary>
    private const int MaxGapMinutes = 180;

    public DateOnly LocalDate(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZone).DateTime);

    /// <summary>
    /// The instant the brief for <paramref name="date"/> is due. In the hour a clock repeats, the first (standard-time)
    /// reading wins.
    /// </summary>
    public DateTimeOffset ScheduledFor(DateOnly date)
    {
        var local = date.ToDateTime(Time, DateTimeKind.Unspecified);
        for (var shifted = 0; TimeZone.IsInvalidTime(local) && shifted < MaxGapMinutes; shifted++)
        {
            local = local.AddMinutes(1);
        }

        return new DateTimeOffset(local, TimeZone.GetUtcOffset(local));
    }

    public bool IsDue(DateTimeOffset now) => IsEnabled && now >= ScheduledFor(LocalDate(now));
}
