using NSubstitute;
using Sentium.Aurora.Contracts;
using Sentium.Nuntius.Contracts;
using Sentium.Nuntius.Features.DailyBrief;
using Sentium.Nuntius.Features.Inbox;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Nuntius;

public sealed class InboxBriefSourceTests
{
    private static readonly DailyBriefContext Context = new(Guid.NewGuid(), new DateOnly(2026, 11, 29), TimeZoneInfo.Utc, DateTimeOffset.UnixEpoch);

    private readonly IInboxService _inbox = Substitute.For<IInboxService>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NothingUnread_GivesNoSection()
    {
        _inbox.CountUnreadAsync(Arg.Any<CancellationToken>()).Returns(0);

        Assert.Null(await new InboxBriefSource(_inbox).CollectAsync(Context, Ct));
    }

    [Fact]
    public async Task CountsUnread_AndListsWarningsCriticalFirst()
    {
        _inbox.CountUnreadAsync(Arg.Any<CancellationToken>()).Returns(3);
        _inbox.ListAsync(true, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(
        [
            Notification("Run finished", NotificationSeverity.Info),
            Notification("Disk almost full", NotificationSeverity.Warning, "/vigil"),
            Notification("Backup failed", NotificationSeverity.Critical),
        ]);

        var section = await new InboxBriefSource(_inbox).CollectAsync(Context, Ct);

        Assert.NotNull(section);
        Assert.Equal(["3 unread notifications", "Backup failed", "Disk almost full"], section.Items.Select(i => i.Text));
        Assert.Equal(DailyBriefTone.Critical, section.Items[1].Tone);
        Assert.Equal("/inbox", section.Items[1].Link);
        Assert.Equal("/vigil", section.Items[2].Link);
    }

    private static NotificationDto Notification(string title, NotificationSeverity severity, string? link = null)
    {
        var at = DateTimeOffset.UnixEpoch;
        return new NotificationDto(Guid.NewGuid(), "test", severity, title, null, link, 1, at, at, null);
    }
}
