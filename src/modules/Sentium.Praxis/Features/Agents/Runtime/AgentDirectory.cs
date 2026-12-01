using Sentium.Praxis.Contracts;

namespace Sentium.Praxis.Features.Agents.Runtime;

/// <summary>
/// <see cref="IAgentDirectory"/> over the user's <see cref="IAgentRoster"/>.
/// </summary>
internal sealed class AgentDirectory(IAgentRoster roster) : IAgentDirectory
{
    public async Task<string?> FindNameAsync(string name, Guid userId, CancellationToken ct = default)
    {
        return (await roster.FindAsync(name, userId, ct))?.Name;
    }

    public async Task<IReadOnlyList<string>> GetNamesAsync(Guid userId, CancellationToken ct = default)
    {
        return [.. (await roster.GetAsync(userId, ct)).Select(entry => entry.Name)];
    }
}
