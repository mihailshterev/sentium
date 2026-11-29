namespace Sentium.Praxis.Features.Orchestration;

/// <summary>
/// Tracks the in-flight workflow executions so a user's stop request (<c>POST orchestration/cancel/{streamId}</c>)
/// can reach the run's <see cref="CancellationTokenSource"/>. Cancelling a stream that is not running is a no-op.
/// </summary>
internal interface IWorkflowExecutionRegistry
{
    /// <summary>
    /// Registers the token source driving the run identified by <paramref name="streamId"/>, run for
    /// <paramref name="ownerId"/>. <paramref name="label"/> names the run in the background-jobs overview.
    /// </summary>
    void Register(string streamId, Guid? ownerId, CancellationTokenSource cts, string? label = null);

    /// <summary>
    /// Removes the run's registration (call once the run reaches a terminal state).
    /// </summary>
    void Unregister(string streamId);

    /// <summary>
    /// Requests cancellation of the run identified by <paramref name="streamId"/>. Returns
    /// <see langword="true"/> if the run was in flight and a cancellation was signalled.
    /// </summary>
    bool Cancel(string streamId);

    /// <summary>
    /// <see cref="Cancel"/>, but only a run of <paramref name="ownerId"/>.
    /// </summary>
    bool CancelOwned(string streamId, Guid ownerId);

    /// <summary>
    /// <see cref="Cancel"/>, but only a run that acts for no user (a system schedule).
    /// </summary>
    bool CancelUnowned(string streamId);

    IReadOnlyList<RunningWorkflow> Snapshot();
}
