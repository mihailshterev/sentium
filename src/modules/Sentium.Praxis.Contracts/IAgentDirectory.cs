namespace Sentium.Praxis.Contracts;

/// <summary>
/// The agents a user can hand work to (built-in specialists and the user's own agents), by name - for tools in other
/// modules that let an agent assign something to another agent.
/// </summary>
public interface IAgentDirectory
{
    /// <summary>
    /// The canonical spelling of the user's agent called <paramref name="name"/> (case-insensitive), or
    /// <see langword="null"/> when the user has no such agent.
    /// </summary>
    Task<string?> FindNameAsync(string name, Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<string>> GetNamesAsync(Guid userId, CancellationToken ct = default);
}
