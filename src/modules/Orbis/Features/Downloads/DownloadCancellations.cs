using System.Collections.Concurrent;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// The cancellation source of the transfer that is running, so a pause or cancel from the portal stops it at once
/// instead of after the current 100 GB.
/// </summary>
internal sealed class DownloadCancellations
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> running = new();

    public CancellationTokenSource Register(Guid downloadId, CancellationToken stopping)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        running[downloadId] = source;
        return source;
    }

    public void Unregister(Guid downloadId)
    {
        if (running.TryRemove(downloadId, out var source))
        {
            source.Dispose();
        }
    }

    public void StopAll()
    {
        foreach (var id in running.Keys)
        {
            Stop(id);
        }
    }

    /// <returns><see langword="true"/> when the download was running.</returns>
    public bool Stop(Guid downloadId)
    {
        if (!running.TryGetValue(downloadId, out var source))
        {
            return false;
        }

        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
            return false;
        }

        return true;
    }
}
