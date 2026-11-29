using Sentium.Aurora.Contracts;
using Sentium.Aurora.Entities;
using Sentium.Infrastructure.Realtime;

namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// Writes one user's brief for their current local day. Must run in a scope acting as that user (see
/// <see cref="IDailyBriefSource"/>); the worker creates one per generation.
/// </summary>
internal sealed class DailyBriefGenerator(
    DailyBriefSettingsReader settingsReader,
    DailyBriefStore store,
    DailyBriefCollector collector,
    DailyBriefNarrator narrator,
    IRealtimePublisher realtime,
    TimeProvider timeProvider,
    ILogger<DailyBriefGenerator> logger)
{
    /// <summary>
    /// The longest look-back of the overnight window, when there was no brief yesterday.
    /// </summary>
    private static readonly TimeSpan MaxSinceWindow = TimeSpan.FromDays(1);

    /// <summary>
    /// A scheduled generation writes today's brief only once it is due and when none exists; a manual one also rewrites
    /// a ready brief.
    /// </summary>
    /// <returns><see langword="false"/> when nothing was generated (not due, already there, or held by another run).</returns>
    public async Task<bool> GenerateAsync(Guid userId, DailyBriefTrigger trigger, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var timing = await settingsReader.GetAsync(userId, ct);
        if (trigger == DailyBriefTrigger.Scheduled && !timing.IsDue(now))
        {
            return false;
        }

        var today = timing.LocalDate(now);
        if (!await store.TryClaimAsync(userId, today, trigger, replaceReady: trigger == DailyBriefTrigger.Manual, ct))
        {
            return false;
        }

        Publish(userId);

        try
        {
            await WriteAsync(userId, today, timing, now, ct);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Daily Brief generation for {UserId} failed; releasing its claim", userId);
            await store.ReleaseAsync(userId, today, CancellationToken.None);
            throw;
        }
        finally
        {
            Publish(userId);
        }
    }

    private async Task WriteAsync(Guid userId, DateOnly today, DailyBriefTiming timing, DateTimeOffset now, CancellationToken ct)
    {
        var previous = await store.GetPreviousGeneratedAtAsync(userId, today, ct);
        var earliest = now - MaxSinceWindow;
        var since = previous is { } generatedAt && generatedAt > earliest ? generatedAt : earliest;

        var context = new DailyBriefContext(userId, today, timing.TimeZone, since);
        var sections = await collector.CollectAsync(context, ct);
        var narrative = await narrator.WriteAsync(sections, context, ct);

        await store.CompleteAsync(userId, today, narrative, sections, ct);
        logger.LogInformation(
            "Daily Brief for {UserId} on {Date} written with {SectionCount} sections (summary: {HasSummary})",
            userId,
            today,
            sections.Count,
            narrative is not null);
    }

    private void Publish(Guid userId) => realtime.Publish(new RealtimeEvent(RealtimeTopics.DailyBrief, RealtimeAudience.User(userId)));
}
