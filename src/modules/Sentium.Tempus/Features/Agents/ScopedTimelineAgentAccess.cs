using Sentium.Core.Results;
using Sentium.Infrastructure.Security;
using Sentium.Tempus.Contracts;
using Sentium.Tempus.Contracts.Models;

namespace Sentium.Tempus.Features.Agents;

/// <summary>
/// Singleton facade over <see cref="TimelineAgentAccessService"/> for other modules. Each call runs in its own DI
/// scope acting as the call's user, set BEFORE anything is resolved, so the DbContext's per-user filters apply exactly
/// as in that user's own request. The service also filters on the explicit user id: a missed filter in one layer still
/// cannot expose another user's timeline.
/// </summary>
internal sealed class ScopedTimelineAgentAccess(IServiceScopeFactory scopeFactory) : ITimelineAgentAccess
{
    public Task<TimelineAgentOverview> GetOverviewAsync(Guid userId, int? year = null, int upcomingDays = 14, CancellationToken ct = default)
        => RunAsync(userId, s => s.GetOverviewAsync(userId, year, upcomingDays, ct));

    public Task<IReadOnlyList<TimelineTaskInfo>> ListTasksAsync(Guid userId, TimelineTaskQuery query, CancellationToken ct = default)
        => RunAsync(userId, s => s.ListTasksAsync(userId, query, ct));

    public Task<TimelineTaskDetail?> GetTaskAsync(Guid userId, Guid taskId, CancellationToken ct = default)
        => RunAsync(userId, s => s.GetTaskAsync(userId, taskId, ct));

    public Task<Result<TimelineProposalReceipt>> ProposeTaskAsync(Guid userId, string agentName, TimelineTaskProposal proposal, CancellationToken ct = default)
        => RunAsync(userId, s => s.ProposeTaskAsync(userId, agentName, proposal, ct));

    public Task<Result<TimelineProposalReceipt>> ProposeEventAsync(Guid userId, string agentName, TimelineEventProposal proposal, CancellationToken ct = default)
        => RunAsync(userId, s => s.ProposeEventAsync(userId, agentName, proposal, ct));

    public Task<Result<TimelineProposalReceipt>> ProposeRescheduleAsync(Guid userId, string agentName, TimelineRescheduleProposal proposal, CancellationToken ct = default)
        => RunAsync(userId, s => s.ProposeRescheduleAsync(userId, agentName, proposal, ct));

    public Task<Result<TimelineNoteReceipt>> AddNoteAsync(Guid userId, string agentName, TimelineNoteInput note, CancellationToken ct = default)
        => RunAsync(userId, s => s.AddNoteAsync(userId, agentName, note, ct));

    private async Task<T> RunAsync<T>(Guid userId, Func<TimelineAgentAccessService, Task<T>> action)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemScopeContext>().ActAs(userId);
        return await action(scope.ServiceProvider.GetRequiredService<TimelineAgentAccessService>());
    }
}
