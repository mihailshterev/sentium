using Sentium.Aurora.Contracts;
using Sentium.Nuntius.Contracts;
using Sentium.Nuntius.Features.Inbox;

namespace Sentium.Nuntius.Features.DailyBrief;

/// <summary>
/// The Inbox part of the Daily Brief: how much is unread, and the unread warnings and critical messages themselves.
/// </summary>
internal sealed class InboxBriefSource(IInboxService inbox) : IDailyBriefSource
{
    private const string InboxLink = "/inbox";
    private const int ScanLimit = 50;
    private const int ListedMax = 5;

    public int Order => 20;

    public async Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct)
    {
        var unread = await inbox.CountUnreadAsync(ct);
        if (unread == 0)
        {
            return null;
        }

        var urgent = (await inbox.ListAsync(unreadOnly: true, ScanLimit, ct))
            .Where(n => n.Severity != NotificationSeverity.Info)
            .OrderByDescending(n => n.Severity)
            .ThenByDescending(n => n.UpdatedAt)
            .Take(ListedMax)
            .Select(ToItem);

        var summary = new DailyBriefItem(unread == 1 ? "1 unread notification" : $"{unread} unread notifications", Link: InboxLink);
        return new DailyBriefSection("inbox", "Inbox", [summary, .. urgent]);
    }

    private static DailyBriefItem ToItem(NotificationDto notification)
    {
        var tone = notification.Severity == NotificationSeverity.Critical ? DailyBriefTone.Critical : DailyBriefTone.Warning;
        return new DailyBriefItem(notification.Title, tone, notification.Body, notification.Link ?? InboxLink);
    }
}
