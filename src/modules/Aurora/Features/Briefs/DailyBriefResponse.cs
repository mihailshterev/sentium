using Sentium.Aurora.Contracts;

namespace Sentium.Aurora.Features.Briefs;

/// <param name="Date">Today in the user's time zone.</param>
/// <param name="Narrative">The model's summary; <see langword="null"/> when it was unavailable or there is no brief yet.</param>
/// <param name="ScheduledFor">When today's brief is (or was) due to be written.</param>
/// <param name="IsScheduled">Whether a brief is written each day; when off, one is only written on request.</param>
internal sealed record DailyBriefResponse(
    DateOnly Date,
    DailyBriefState State,
    string? Narrative,
    IReadOnlyList<DailyBriefSection> Sections,
    DateTimeOffset? GeneratedAt,
    DateTimeOffset ScheduledFor,
    bool IsScheduled);
