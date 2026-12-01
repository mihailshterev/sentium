using Sentium.Infrastructure.Security;
using Sentium.Memoria.Contracts;
using Sentium.Memoria.Contracts.Models;
using Sentium.Memoria.Features.Notes;

namespace Sentium.Memoria.Features.Agents;

/// <summary>
/// Singleton facade over <see cref="VaultReader"/> for other modules. Each call runs in its own DI scope acting as the
/// call's user, set BEFORE anything is resolved, so the DbContext's per-user filters apply exactly as in that user's own
/// request. <see cref="VaultReader"/> also filters on the explicit user id, as a second layer.
/// </summary>
internal sealed class ScopedVaultAgentAccess(IServiceScopeFactory scopeFactory) : IVaultAgentAccess
{
    private const int MaxTopK = 20;

    public Task<VaultOverview?> GetOverviewAsync(Guid userId, CancellationToken ct = default)
        => RunAsync(userId, r => r.GetOverviewAsync(userId, ct));

    public Task<IReadOnlyList<VaultSearchHit>> SearchAsync(Guid userId, VaultSearchQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var clamped = query with { TopK = Math.Clamp(query.TopK, 1, MaxTopK) };
        return RunAsync(userId, r => r.SearchAsync(userId, clamped, ct));
    }

    public Task<VaultNoteDetail?> GetNoteAsync(Guid userId, string note, int maxChars, CancellationToken ct = default)
        => RunAsync(userId, r => r.GetNoteDetailAsync(userId, note, Math.Max(maxChars, 1), ct));

    public Task<IReadOnlyList<VaultRelatedNote>?> GetRelatedAsync(Guid userId, string note, int topK, CancellationToken ct = default)
        => RunAsync(userId, r => r.GetRelatedAsync(userId, note, Math.Clamp(topK, 1, MaxTopK), ct));

    public Task<IReadOnlyList<VaultRelatedNote>?> SuggestLinksAsync(Guid userId, string note, int topK, CancellationToken ct = default)
        => RunAsync(userId, r => r.SuggestLinksAsync(userId, note, Math.Clamp(topK, 1, MaxTopK), ct));

    private async Task<T> RunAsync<T>(Guid userId, Func<VaultReader, Task<T>> action)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemScopeContext>().ActAs(userId);
        return await action(scope.ServiceProvider.GetRequiredService<VaultReader>());
    }
}
