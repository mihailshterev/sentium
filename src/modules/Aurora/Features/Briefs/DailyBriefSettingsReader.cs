using Sentium.Core.Constants;
using Sentium.Registry.Contracts;
using Sentium.Registry.Contracts.Settings;

namespace Sentium.Aurora.Features.Briefs;

internal sealed class DailyBriefSettingsReader(ISettingsService settings, ILogger<DailyBriefSettingsReader> logger)
{
    /// <summary>
    /// The user's brief time, else their calendar's day start. A failed read disables the scheduled brief for this
    /// attempt (in UTC) rather than writing one at the wrong hour.
    /// </summary>
    public async Task<DailyBriefTiming> GetAsync(Guid userId, CancellationToken ct)
    {
        try
        {
            var brief = await settings.GetValueAsync<DailyBriefSettings>(SettingsKeys.DailyBrief, userId, ct) ?? new DailyBriefSettings();
            var calendar = await settings.GetEffectiveCalendarAsync(userId, ct);

            return new DailyBriefTiming(brief.IsEnabled, calendar.TimeZone, brief.Time ?? calendar.DayStart);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not read the Daily Brief settings of {UserId}; skipping its scheduled brief", userId);
            return new DailyBriefTiming(false, TimeZoneInfo.Utc, CalendarSettings.DefaultDayStart);
        }
    }
}
