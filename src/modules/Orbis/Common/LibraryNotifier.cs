using Sentium.Nuntius.Contracts;

namespace Sentium.Orbis.Common;

/// <summary>
/// Sovereign notifications about the library. Each carries a dedupe key, so a retrying download or a repeated update
/// check updates its unread notification instead of piling up new ones.
/// </summary>
internal sealed class LibraryNotifier(INotifier notifier)
{
    private const string BooksLink = "/orbis/books";

    public Task NotifyAsync(NotificationSeverity severity, string title, string body, string dedupeKey, CancellationToken ct = default)
    {
        return notifier.NotifyAsync(
            NotificationRecipient.Sovereigns,
            new NotificationMessage(NotificationCategories.SystemLibrary, severity, title, body, BooksLink, $"{NotificationCategories.SystemLibrary}:{dedupeKey}"),
            ct);
    }
}
