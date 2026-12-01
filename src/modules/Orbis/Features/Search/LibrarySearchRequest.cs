namespace Sentium.Orbis.Features.Search;

internal sealed record LibrarySearchRequest(string Q, string? Book = null, string? Language = null, int Limit = 20);
