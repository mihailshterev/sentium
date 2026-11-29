using Sentium.Core.Constants;

namespace Sentium.Registry.Contracts.Settings;

/// <summary>
/// A user's own Daily Brief preferences. The brief is written once per local day, at <see cref="Time"/> in the
/// user's calendar time zone.
/// </summary>
[SettingsGroup(
    SettingsKeys.DailyBrief,
    SettingsScope.Personal,
    "daily-brief",
    "Daily brief",
    "A short summary of your day on the Home page: today's timeline, your Inbox, overnight runs, schedules and, for Sovereigns, system health.",
    Order = 4)]
public sealed class DailyBriefSettings
{
    [Setting(
        "Write a daily brief",
        "When off, no brief is written for you each morning; you can still generate one from Home.",
        Keywords = ["brief", "morning", "summary", "digest", "today"])]
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// The local time the brief is written; <see langword="null"/> uses the calendar's day start.
    /// </summary>
    [Setting(
        "Brief time",
        "When your brief is written. Leave empty to use when your day starts.",
        Keywords = ["brief", "morning", "time"])]
    public TimeOnly? Time { get; set; }
}
