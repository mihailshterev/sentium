using Sentium.Aurora.Contracts;
using Sentium.Identity.Contracts;
using Sentium.Vigil.Features.Monitoring;

namespace Sentium.Vigil.Features.DailyBrief;

/// <summary>
/// The system-health part of the Daily Brief, for Sovereigns only (they look after the server, as Vigil's incident
/// notifications assume): open incidents, targets that are degraded or down without one, else that all is well. The
/// backup probe is one of the targets, so a failing backup shows here too.
/// </summary>
internal sealed class SystemHealthBriefSource(
    IUserDirectory users,
    IServiceHealthStateStore healthStates,
    IIncidentStore incidents) : IDailyBriefSource
{
    private const string VigilLink = "/vigil";
    private const int RecentIncidentScan = 50;

    public int Order => 50;

    public async Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct)
    {
        // The worker acts as the user without their role claims, so the role is looked up rather than read from the scope.
        if (!(await users.GetSovereignIdsAsync(ct)).Contains(context.UserId))
        {
            return null;
        }

        var targets = healthStates.GetAll();
        if (targets.Count == 0)
        {
            return null;
        }

        var open = (await incidents.GetRecentAsync(RecentIncidentScan, ct))
            .Where(i => i.Status == IncidentStatus.Open)
            .ToList();

        var withIncident = open.Select(i => i.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unwell = targets
            .Where(t => t.Status is ServiceStatus.Degraded or ServiceStatus.Unhealthy && !withIncident.Contains(t.ServiceName))
            .ToList();

        if (open.Count == 0 && unwell.Count == 0)
        {
            var healthy = new DailyBriefItem($"All {targets.Count} monitored services are healthy", DailyBriefTone.Good, Link: VigilLink);
            return new DailyBriefSection("system", "System", [healthy]);
        }

        IReadOnlyList<DailyBriefItem> items =
        [
            .. open.OrderByDescending(i => i.Severity).Select(ToItem),
            .. unwell.Select(ToItem),
        ];

        return new DailyBriefSection("system", "System", items);
    }

    private static DailyBriefItem ToItem(Incident incident)
    {
        var tone = incident.Severity == IncidentSeverity.Critical ? DailyBriefTone.Critical : DailyBriefTone.Warning;
        return new DailyBriefItem($"Open incident on {incident.Target}", tone, incident.Description, VigilLink);
    }

    private static DailyBriefItem ToItem(ServiceHealthStatus target)
    {
        var unhealthy = target.Status == ServiceStatus.Unhealthy;
        return new DailyBriefItem(
            $"{target.ServiceName} is {(unhealthy ? "down" : "degraded")}",
            unhealthy ? DailyBriefTone.Critical : DailyBriefTone.Warning,
            target.Details,
            VigilLink);
    }
}
