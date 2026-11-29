using Sentium.Aurora.Common;
using Sentium.Aurora.Entities;
using Sentium.Infrastructure.Security;

namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// The signed-in user's own brief; there is no view of anyone else's, not even for a Sovereign.
/// </summary>
internal sealed class DailyBriefService(
    ICurrentUser currentUser,
    DailyBriefSettingsReader settingsReader,
    DailyBriefStore store,
    DailyBriefQueue queue,
    TimeProvider timeProvider)
{
    public async Task<DailyBriefResponse> GetTodayAsync(CancellationToken ct)
    {
        var userId = RequireUserId();
        var now = timeProvider.GetUtcNow();
        var timing = await settingsReader.GetAsync(userId, ct);
        var today = timing.LocalDate(now);
        var brief = await store.GetAsync(userId, today, ct);

        return new DailyBriefResponse(
            today,
            StateOf(brief, now),
            brief?.Narrative,
            brief?.Sections ?? [],
            brief?.GeneratedAt,
            timing.ScheduledFor(today),
            timing.IsEnabled);
    }

    public async Task<RegenerateOutcome> RequestRegenerateAsync(CancellationToken ct)
    {
        var userId = RequireUserId();
        var now = timeProvider.GetUtcNow();
        var timing = await settingsReader.GetAsync(userId, ct);
        var brief = await store.GetAsync(userId, timing.LocalDate(now), ct);

        if (StateOf(brief, now) == DailyBriefState.Generating)
        {
            return RegenerateOutcome.AlreadyGenerating;
        }

        return queue.TryEnqueue(userId) ? RegenerateOutcome.Queued : RegenerateOutcome.Busy;
    }

    /// <summary>
    /// A stale claim (a crashed generation) reads as the brief it had before, or as none.
    /// </summary>
    private static DailyBriefState StateOf(DailyBrief? brief, DateTimeOffset now)
    {
        if (brief is null)
        {
            return DailyBriefState.Pending;
        }

        var isLiveClaim = brief.Status == DailyBriefStatus.Generating && brief.ClaimedAt >= now - AuroraLimits.StaleClaimAfter;
        if (isLiveClaim)
        {
            return DailyBriefState.Generating;
        }

        return brief.GeneratedAt is null ? DailyBriefState.Pending : DailyBriefState.Ready;
    }

    private Guid RequireUserId() => currentUser.UserId ?? throw new InvalidOperationException("The Daily Brief needs a signed-in user.");
}
