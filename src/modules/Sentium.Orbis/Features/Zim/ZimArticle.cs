namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// An HTML article read during a bulk walk of the archive. <see cref="Ordinal"/> is its position in that walk, stable
/// for a given file, so an interrupted walk can resume.
/// </summary>
internal sealed record ZimArticle(int Ordinal, uint EntryIndex, string Path, string Title, ReadOnlyMemory<byte> Html);
