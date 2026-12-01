namespace Sentium.Praxis.Features.Assistant;

/// <summary>
/// Whether a turn was let into the queue; when its conversation is busy, <see cref="RunningTurnId"/> is the turn to
/// follow instead.
/// </summary>
internal sealed record TurnAdmission(TurnAdmissionResult Result, string? RunningTurnId = null)
{
    public static TurnAdmission Accepted { get; } = new(TurnAdmissionResult.Accepted);

    public static TurnAdmission TooManyTurns { get; } = new(TurnAdmissionResult.TooManyTurns);

    public static TurnAdmission ConversationBusy(string runningTurnId) => new(TurnAdmissionResult.ConversationBusy, runningTurnId);
}
