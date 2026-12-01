namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// The parts of a metalink Orbis uses: the file's name, size and SHA-256 (lower-case hex), and its mirrors in priority
/// order.
/// </summary>
internal sealed record Meta4File(string Name, long Size, string Sha256, IReadOnlyList<Uri> Mirrors);
