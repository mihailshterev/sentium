using Microsoft.EntityFrameworkCore;
using Sentium.Aurora.Common;
using Sentium.Aurora.Contracts;
using Sentium.Aurora.Data;
using Sentium.Aurora.Entities;

namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// Reads and writes briefs for explicitly named users. The raw statements bypass the query filter by design, so every
/// one of them names its user.
/// </summary>
internal sealed class DailyBriefStore(AuroraDbContext db, TimeProvider timeProvider)
{
    private static readonly string GeneratingStatus = nameof(DailyBriefStatus.Generating);
    private static readonly string ReadyStatus = nameof(DailyBriefStatus.Ready);

    public async Task<DailyBrief?> GetAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        return await db.DailyBriefs
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.UserId == userId && b.Date == date, ct);
    }

    public async Task<bool> ExistsAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        return await db.DailyBriefs.AnyAsync(b => b.UserId == userId && b.Date == date, ct);
    }

    /// <summary>
    /// When the brief before <paramref name="date"/> was last generated, if there is one.
    /// </summary>
    public async Task<DateTimeOffset?> GetPreviousGeneratedAtAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        return await db.DailyBriefs
            .Where(b => b.UserId == userId && b.Date < date && b.GeneratedAt != null)
            .OrderByDescending(b => b.Date)
            .Select(b => b.GeneratedAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Marks the user's brief for <paramref name="date"/> as generating, in one statement against the unique
    /// (user, date) index: it adds the row, or takes over one whose earlier generation crashed (a stale claim). A ready
    /// brief is taken over only when <paramref name="replaceReady"/>, so a scheduled run never rewrites a regenerated one.
    /// </summary>
    /// <returns><see langword="false"/> when another generation holds the brief, or it is ready and kept.</returns>
    public async Task<bool> TryClaimAsync(Guid userId, DateOnly date, DailyBriefTrigger trigger, bool replaceReady, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var staleBefore = now - AuroraLimits.StaleClaimAfter;
        var triggerName = trigger.ToString();
        var emptySections = AuroraDbContext.SerializeSections([]);

        // The table name is literal because ExecuteSql parameterizes every interpolated value, and an identifier
        // cannot be a parameter.
        var claimed = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO aurora."DailyBriefs" ("Id", "UserId", "Date", "Status", "Trigger", "Narrative", "Sections", "ClaimedAt", "GeneratedAt")
            VALUES ({Guid.CreateVersion7()}, {userId}, {date}, {GeneratingStatus}, {triggerName}, NULL, CAST({emptySections} AS jsonb), {now}, NULL)
            ON CONFLICT ("UserId", "Date") DO UPDATE SET
                "Status" = EXCLUDED."Status",
                "Trigger" = EXCLUDED."Trigger",
                "ClaimedAt" = EXCLUDED."ClaimedAt"
            WHERE ({replaceReady} AND "DailyBriefs"."Status" = {ReadyStatus})
               OR ("DailyBriefs"."Status" = {GeneratingStatus} AND "DailyBriefs"."ClaimedAt" < {staleBefore})
            """,
            ct);

        return claimed > 0;
    }

    public async Task CompleteAsync(Guid userId, DateOnly date, string? narrative, IReadOnlyList<DailyBriefSection> sections, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();

        await db.DailyBriefs
            .Where(b => b.UserId == userId && b.Date == date)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(b => b.Status, DailyBriefStatus.Ready)
                    .SetProperty(b => b.Narrative, narrative)
                    .SetProperty(b => b.Sections, sections)
                    .SetProperty(b => b.GeneratedAt, now),
                ct);
    }

    /// <summary>
    /// Gives up a claim after a failed generation: a brief generated before goes back to ready with its old content, and
    /// a row that never had any is removed.
    /// </summary>
    public async Task ReleaseAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        var claim = db.DailyBriefs.Where(b => b.UserId == userId && b.Date == date && b.Status == DailyBriefStatus.Generating);

        await claim.Where(b => b.GeneratedAt == null).ExecuteDeleteAsync(ct);
        await claim.ExecuteUpdateAsync(set => set.SetProperty(b => b.Status, DailyBriefStatus.Ready), ct);
    }
}
