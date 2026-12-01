namespace Sentium.Infrastructure.Inference;

/// <summary>
/// Marks the chat-model calls of background work (summaries, briefs, evaluations, titles, scheduled runs), so
/// <see cref="InferenceGate"/> serves a person waiting on an answer first. The mark flows with the async call chain:
/// set it at the top of the background work and every inference call beneath it inherits it.
/// </summary>
public static class InferencePriority
{
    private static readonly AsyncLocal<bool> BackgroundFlag = new();

    public static bool IsBackground => BackgroundFlag.Value;

    /// <summary>
    /// Marks the calls made until the returned scope is disposed as background work.
    /// </summary>
    public static IDisposable Background()
    {
        var previous = BackgroundFlag.Value;
        BackgroundFlag.Value = true;
        return new Restore(previous);
    }

    private sealed class Restore(bool previous) : IDisposable
    {
        public void Dispose() => BackgroundFlag.Value = previous;
    }
}
