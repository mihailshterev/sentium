using System.Threading.Channels;

namespace Sentium.Praxis.Features.Assistant;

/// <summary>
/// In-memory FIFO between the chat endpoints and <see cref="AssistantTurnProcessor"/>, bounded by the admission rules
/// of <see cref="AssistantTurnRegistry"/>. Turns queued when the process stops are ended with an error frame, never
/// resumed.
/// </summary>
internal sealed class AssistantTurnQueue(AssistantTurnRegistry registry)
{
    private readonly Channel<AssistantTurn> _channel = Channel.CreateUnbounded<AssistantTurn>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public ChannelReader<AssistantTurn> Reader => _channel.Reader;

    public TurnAdmission Enqueue(AssistantTurn turn)
    {
        ArgumentNullException.ThrowIfNull(turn);

        var admission = registry.TryTrack(turn.TurnId, turn.UserId, turn.ConversationId, isResume: turn.Approval is not null);
        if (admission.Result != TurnAdmissionResult.Accepted)
        {
            return admission;
        }

        if (!_channel.Writer.TryWrite(turn))
        {
            registry.Release(turn.TurnId);
            throw new InvalidOperationException("The assistant is shutting down and accepts no new turns.");
        }

        return admission;
    }
}
