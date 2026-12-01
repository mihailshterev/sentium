namespace Sentium.Aurora.Contracts;

/// <summary>
/// One module's part of a user's Daily Brief. Sources are resolved from a DI scope that runs as the brief's owner
/// (their own request, or a background scope acting as them), so the module's usual per-user services and query filters
/// apply; <see cref="DailyBriefContext.UserId"/> names the same user. Sources run one after another, and one that
/// throws is left out of the brief without affecting the others.
/// </summary>
public interface IDailyBriefSource
{
    /// <summary>
    /// Where the section appears in the brief; lower comes first.
    /// </summary>
    int Order { get; }

    /// <returns>
    /// The section, or <see langword="null"/> when the module has nothing to say today. A section without items is
    /// dropped too.
    /// </returns>
    Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct);
}
