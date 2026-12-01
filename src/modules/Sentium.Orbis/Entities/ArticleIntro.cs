using Pgvector;
using Sentium.Core.Common;

namespace Sentium.Orbis.Entities;

/// <summary>
/// The opening prose of one article, embedded for meaning-based search: a full Wikipedia is ~6.8 million of these,
/// one per article, instead of tens of millions of chunks of whole articles. Half-precision vectors halve the index.
/// <see cref="IntroHash"/> lets a newer build of the same book reuse the embedding of every intro that did not change.
/// Regenerable from the archives, so the nightly backup leaves this table's rows out.
/// </summary>
internal sealed class ArticleIntro : INonAudited
{
    public long Id { get; set; }

    public Guid BookId { get; set; }

    public string Path { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Intro { get; set; } = string.Empty;

    public string IntroHash { get; set; } = string.Empty;

    public HalfVector Embedding { get; set; } = null!;

    public string EmbeddingModel { get; set; } = string.Empty;

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }
}
