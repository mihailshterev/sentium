using Sentium.Orbis.Contracts.Models;

namespace Sentium.Orbis.Contracts;

/// <summary>
/// Read-only access to the household's offline library (Kiwix ZIM archives) for assistants. The library is shared, so
/// no call depends on who is asking. Works without internet.
/// </summary>
public interface ILibraryAgentAccess
{
    /// <summary>
    /// <see langword="false"/> while a Sovereign has switched the library off (or it is not set up); its tools are then
    /// not offered.
    /// </summary>
    Task<bool> IsEnabledAsync(CancellationToken ct = default);

    Task<LibraryOverview> GetOverviewAsync(CancellationToken ct = default);

    Task<IReadOnlyList<LibrarySearchHit>> SearchAsync(LibrarySearchQuery query, CancellationToken ct = default);

    /// <summary>
    /// <see langword="null"/> when no article matches.
    /// </summary>
    Task<LibraryArticle?> ReadAsync(LibraryReadRequest request, CancellationToken ct = default);

    /// <summary>
    /// Places on the offline maps and articles with coordinates whose name matches <paramref name="name"/>, exact
    /// names and larger places first.
    /// </summary>
    Task<IReadOnlyList<LibraryPlace>> FindPlacesAsync(string name, int limit, CancellationToken ct = default);
}
