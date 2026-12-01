using Microsoft.Extensions.Options;

namespace Sentium.Praxis.Features.Assistant;

/// <summary>
/// Every turn from the moment it is queued until it ends: its stop switch, so a stop request reaches a turn even before
/// it starts, and the admission rules - one turn at a time per conversation (two would read the same history and
/// interleave their messages) and a cap on each user's queued and running turns.
/// </summary>
internal sealed class AssistantTurnRegistry(IOptions<AssistantOptions> options)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _turns = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, string> _turnByConversation = [];
    private readonly Dictionary<Guid, int> _turnCountByUser = [];
    private readonly int _maxTurnsPerUser = options.Value.MaxActiveTurnsPerUser;

    /// <summary>
    /// Tracks the turn unless its conversation already has one or its user is at the cap. A resumed turn (after a tool
    /// approval) is always admitted: it continues a turn that already passed, and its approval is already spent.
    /// </summary>
    public TurnAdmission TryTrack(string turnId, Guid ownerId, Guid? conversationId, bool isResume = false)
    {
        lock (_gate)
        {
            if (!isResume && conversationId is { } conversation && _turnByConversation.TryGetValue(conversation, out var running))
            {
                return TurnAdmission.ConversationBusy(running);
            }

            var count = _turnCountByUser.GetValueOrDefault(ownerId);
            if (!isResume && count >= _maxTurnsPerUser)
            {
                return TurnAdmission.TooManyTurns;
            }

            _turns[turnId] = new Entry(ownerId, conversationId);
            _turnCountByUser[ownerId] = count + 1;
            if (conversationId is { } id)
            {
                _turnByConversation[id] = turnId;
            }

            return TurnAdmission.Accepted;
        }
    }

    /// <summary>
    /// Fires when the turn's owner stops it; <see cref="CancellationToken.None"/> for a turn that is not tracked.
    /// </summary>
    public CancellationToken StopToken(string turnId)
    {
        lock (_gate)
        {
            return _turns.TryGetValue(turnId, out var entry) ? entry.Stop.Token : CancellationToken.None;
        }
    }

    /// <summary>
    /// Stops the turn when it is queued or running and belongs to <paramref name="ownerId"/>.
    /// </summary>
    public bool CancelOwned(string turnId, Guid ownerId)
    {
        Entry? entry;
        lock (_gate)
        {
            if (!_turns.TryGetValue(turnId, out entry) || entry.OwnerId != ownerId)
            {
                return false;
            }
        }

        try
        {
            entry.Stop.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            // The turn ended between the lookup and the cancel.
            return false;
        }
    }

    public void Release(string turnId)
    {
        Entry? entry;
        lock (_gate)
        {
            if (!_turns.Remove(turnId, out entry))
            {
                return;
            }

            if (entry.ConversationId is { } conversation
                && _turnByConversation.TryGetValue(conversation, out var current)
                && current == turnId)
            {
                _turnByConversation.Remove(conversation);
            }

            var remaining = _turnCountByUser[entry.OwnerId] - 1;
            if (remaining == 0)
            {
                _turnCountByUser.Remove(entry.OwnerId);
            }
            else
            {
                _turnCountByUser[entry.OwnerId] = remaining;
            }
        }

        entry.Stop.Dispose();
    }

    /// <summary>
    /// Its token source is disposed by <see cref="Release"/>, which every tracked turn reaches.
    /// </summary>
    private sealed class Entry(Guid ownerId, Guid? conversationId)
    {
        public Guid OwnerId { get; } = ownerId;

        public Guid? ConversationId { get; } = conversationId;

        public CancellationTokenSource Stop { get; } = new();
    }
}
