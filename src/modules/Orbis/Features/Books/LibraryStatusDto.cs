namespace Sentium.Orbis.Features.Books;

/// <summary>
/// What the portal needs to choose between the library, a "not set up" or "switched off" page and a "server
/// unreachable" warning.
/// </summary>
internal sealed record LibraryStatusDto(bool Configured, bool Enabled, bool ServerReachable, int ActiveBooks, long TotalArticles);
