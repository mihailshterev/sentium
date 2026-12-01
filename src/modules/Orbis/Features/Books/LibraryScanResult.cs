namespace Sentium.Orbis.Features.Books;

internal sealed record LibraryScanResult(int Active, int Added, int Updated, int Missing, int Invalid, bool ManifestChanged);
