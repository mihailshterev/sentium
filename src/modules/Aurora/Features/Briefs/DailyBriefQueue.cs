using System.Threading.Channels;

namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// Users who asked for their brief to be (re)generated now; <see cref="DailyBriefWorker"/> drains it one at a time.
/// </summary>
internal sealed class DailyBriefQueue
{
    private const int Capacity = 64;

    private readonly Channel<Guid> _requests = Channel.CreateBounded<Guid>(
        new BoundedChannelOptions(Capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    public ChannelReader<Guid> Reader => _requests.Reader;

    /// <returns><see langword="false"/> when the queue is full.</returns>
    public bool TryEnqueue(Guid userId) => _requests.Writer.TryWrite(userId);
}
