using Sentium.Nuntius.Contracts;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// A download stopped for a reason a Sovereign should read (the message is shown as is) at the given severity.
/// </summary>
internal sealed class DownloadFailedException : Exception
{
    public DownloadFailedException()
    {
    }

    public DownloadFailedException(string message) : base(message)
    {
    }

    public DownloadFailedException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public DownloadFailedException(string message, NotificationSeverity severity, Exception? innerException = null) : base(message, innerException)
    {
        Severity = severity;
    }

    public NotificationSeverity Severity { get; } = NotificationSeverity.Warning;
}
