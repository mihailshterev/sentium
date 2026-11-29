namespace Sentium.Aurora.Contracts;

/// <param name="Today">The brief's date in the user's time zone.</param>
/// <param name="Since">
/// Start of the "overnight" window: the previous day's brief, but never more than a day ago.
/// </param>
public sealed record DailyBriefContext(Guid UserId, DateOnly Today, TimeZoneInfo TimeZone, DateTimeOffset Since);
