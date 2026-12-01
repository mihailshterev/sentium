namespace Sentium.Codex.Contracts.Models;

/// <summary>
/// Restricts a knowledge-base search to the entries a particular user is allowed to see:
/// shared entries plus that user's own entries. A <c>null</c> <see cref="UserId"/> limits results to shared entries
/// only (e.g. background/system agents).
/// </summary>
/// <remarks>
/// Every vector collection is scoped: callers build this filter from the current user. Global entries (those stored
/// with <c>Scope=shared</c> and no <c>UserId</c>) are visible to everyone; per-user entries are restricted to their
/// owner. A global learning keeps its origin only in <c>origin_user_id</c> metadata, not in the scope <c>UserId</c>, so
/// it still reads as shared.
/// <para>
/// Scoping fails closed: a search without a filter sees shared entries only. Every user's entries are visible only
/// through the explicit <see cref="AllUsers"/> filter.
/// </para>
/// <para>
/// <see cref="MetadataKey"/> and <see cref="MetadataValue"/> narrow the visible entries further to those whose
/// metadata holds exactly that value (e.g. the chunks of one workspace's files); both must be set to apply.
/// </para>
/// </remarks>
public sealed record KnowledgeScopeFilter(Guid? UserId, string? MetadataKey = null, string? MetadataValue = null)
{
    /// <summary>
    /// Every user's entries, unfiltered. Only for system work that must see the whole collection.
    /// </summary>
    public static KnowledgeScopeFilter AllUsers { get; } = new((Guid?)null) { IncludesAllUsers = true };

    public bool IncludesAllUsers { get; private init; }
}
