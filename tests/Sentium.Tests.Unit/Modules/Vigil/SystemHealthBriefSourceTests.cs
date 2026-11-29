using NSubstitute;
using Sentium.Aurora.Contracts;
using Sentium.Identity.Contracts;
using Sentium.Vigil.Features.DailyBrief;
using Sentium.Vigil.Features.Monitoring;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Vigil;

public sealed class SystemHealthBriefSourceTests
{
    private static readonly Guid Sovereign = Guid.NewGuid();

    private readonly IUserDirectory _users = Substitute.For<IUserDirectory>();
    private readonly IServiceHealthStateStore _health = Substitute.For<IServiceHealthStateStore>();
    private readonly IIncidentStore _incidents = Substitute.For<IIncidentStore>();

    public SystemHealthBriefSourceTests()
    {
        _users.GetSovereignIdsAsync(Arg.Any<CancellationToken>()).Returns([Sovereign]);
        _incidents.GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AHouseholdMember_GetsNoSection()
    {
        _health.GetAll().Returns([Target("llm", ServiceStatus.Unhealthy)]);

        Assert.Null(await Source().CollectAsync(ContextFor(Guid.NewGuid()), Ct));
    }

    [Fact]
    public async Task AllHealthy_SaysSo()
    {
        _health.GetAll().Returns([Target("llm", ServiceStatus.Healthy), Target("postgres", ServiceStatus.Healthy)]);

        var section = await Source().CollectAsync(ContextFor(Sovereign), Ct);

        var item = Assert.Single(section!.Items);
        Assert.Equal("All 2 monitored services are healthy", item.Text);
        Assert.Equal(DailyBriefTone.Good, item.Tone);
    }

    [Fact]
    public async Task ListsOpenIncidents_ThenUnwellTargetsWithoutOne()
    {
        _health.GetAll().Returns(
        [
            Target("llm", ServiceStatus.Unhealthy),
            Target("backup", ServiceStatus.Degraded),
            Target("postgres", ServiceStatus.Healthy),
        ]);
        _incidents.GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(
        [
            Incident("llm", IncidentStatus.Open),
            Incident("postgres", IncidentStatus.Resolved),
        ]);

        var section = await Source().CollectAsync(ContextFor(Sovereign), Ct);

        Assert.Equal(["Open incident on llm", "backup is degraded"], section!.Items.Select(i => i.Text));
        Assert.Equal(DailyBriefTone.Critical, section.Items[0].Tone);
        Assert.Equal(DailyBriefTone.Warning, section.Items[1].Tone);
    }

    private SystemHealthBriefSource Source() => new(_users, _health, _incidents);

    private static DailyBriefContext ContextFor(Guid userId) => new(userId, new DateOnly(2026, 11, 29), TimeZoneInfo.Utc, DateTimeOffset.UnixEpoch);

    private static ServiceHealthStatus Target(string name, ServiceStatus status)
    {
        return new ServiceHealthStatus { ServiceName = name, Status = status, LatencyMs = 1, CheckedAt = DateTimeOffset.UnixEpoch };
    }

    private static Incident Incident(string target, IncidentStatus status)
    {
        return new Incident
        {
            Id = Guid.NewGuid(),
            Target = target,
            Kind = ComponentKind.Service,
            Severity = IncidentSeverity.Critical,
            Status = status,
            OpenedAt = DateTimeOffset.UnixEpoch,
            LastObservedStatus = ServiceStatus.Unhealthy,
        };
    }
}
