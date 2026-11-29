using Microsoft.EntityFrameworkCore;
using Sentium.Aurora.Common;
using Sentium.Aurora.Data;
using Sentium.Infrastructure.Retention;

namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// Deletes briefs older than <see cref="AuroraLimits.RetentionDays"/> days.
/// </summary>
internal sealed class DailyBriefRetention(AuroraDbContext db, ILogger<DailyBriefRetention> logger) : IRetentionSweep
{
    public async Task<int> SweepAsync(DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-AuroraLimits.RetentionDays);

        var deleted = await db.DailyBriefs
            .Where(b => b.Date < cutoff)
            .ExecuteDeleteAsync(ct);

        if (deleted > 0)
        {
            logger.LogInformation("Deleted {Count} daily briefs older than {RetentionDays} days", deleted, AuroraLimits.RetentionDays);
        }

        return deleted;
    }
}
