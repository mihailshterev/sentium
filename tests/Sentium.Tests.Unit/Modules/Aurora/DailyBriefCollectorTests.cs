using Microsoft.Extensions.Logging.Abstractions;
using Sentium.Aurora.Common;
using Sentium.Aurora.Contracts;
using Sentium.Aurora.Features.Briefs;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Aurora;

public sealed class DailyBriefCollectorTests
{
    private static readonly DailyBriefContext Context = new(Guid.NewGuid(), new DateOnly(2026, 11, 29), TimeZoneInfo.Utc, DateTimeOffset.UnixEpoch);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OrdersSections_AndSkipsFailingOrEmptySources()
    {
        var collector = Collector(
            new FakeSource(30, Section("third")),
            new FakeSource(10, Section("first")),
            new FakeSource(20, () => throw new InvalidOperationException("boom")),
            new FakeSource(25, new DailyBriefSection("empty", "Empty", [])),
            new FakeSource(26, (DailyBriefSection?)null));

        var sections = await collector.CollectAsync(Context, Ct);

        Assert.Equal(["first", "third"], sections.Select(s => s.Key));
    }

    [Fact]
    public async Task ClampsItems_AndDropsLinksThatAreNotPortalPaths()
    {
        List<DailyBriefItem> items =
        [
            new(new string('x', 500)),
            new("Inbox", Link: "/inbox"),
            new("Absolute", Link: "https://evil.example"),
            new("Protocol relative", Link: "//evil.example"),
            .. Enumerable.Range(0, 20).Select(i => new DailyBriefItem($"Item {i}")),
        ];

        var collector = Collector(new FakeSource(1, new DailyBriefSection("many", "Many", items)));

        var section = Assert.Single(await collector.CollectAsync(Context, Ct));

        Assert.Equal(AuroraLimits.ItemsPerSectionMax, section.Items.Count);
        Assert.Equal(AuroraLimits.ItemTextMax, section.Items[0].Text.Length);
        Assert.Equal("/inbox", section.Items[1].Link);
        Assert.Null(section.Items[2].Link);
        Assert.Null(section.Items[3].Link);
    }

    private static DailyBriefSection Section(string key) => new(key, key, [new DailyBriefItem($"{key} item")]);

    private static DailyBriefCollector Collector(params IDailyBriefSource[] sources) => new(sources, NullLogger<DailyBriefCollector>.Instance);

    private sealed class FakeSource(int order, Func<DailyBriefSection?> collect) : IDailyBriefSource
    {
        public FakeSource(int order, DailyBriefSection? section) : this(order, () => section)
        {
        }

        public int Order => order;

        public Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct) => Task.FromResult(collect());
    }
}
