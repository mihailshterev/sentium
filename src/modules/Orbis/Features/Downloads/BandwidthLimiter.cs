namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// Paces a transfer to an average rate: after each chunk it waits until the bytes so far are no longer ahead of the
/// limit. A limit of 0 never waits.
/// </summary>
internal sealed class BandwidthLimiter(int megabitsPerSecond, TimeProvider timeProvider)
{
    private readonly long startedAt = timeProvider.GetTimestamp();
    private long transferred;

    public async ValueTask ThrottleAsync(int bytes, CancellationToken ct)
    {
        transferred += bytes;
        if (megabitsPerSecond <= 0)
        {
            return;
        }

        var bytesPerSecond = megabitsPerSecond * 1_000_000d / 8;
        var due = TimeSpan.FromSeconds(transferred / bytesPerSecond);
        var ahead = due - timeProvider.GetElapsedTime(startedAt);

        if (ahead > TimeSpan.FromMilliseconds(10))
        {
            await Task.Delay(ahead, timeProvider, ct);
        }
    }
}
