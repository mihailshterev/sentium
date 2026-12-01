namespace Sentium.Orbis.Entities;

/// <summary>
/// How far the intro index of one book has got. <see cref="NextOrdinal"/> is the position in the archive's
/// cluster-ordered article walk (fixed for a given file), so an interrupted run resumes where it stopped.
/// </summary>
internal sealed class IntroIndexProgress
{
    public Guid BookId { get; set; }

    public IntroIndexState State { get; set; }

    public int NextOrdinal { get; set; }

    public int TotalArticles { get; set; }

    public int Indexed { get; set; }

    /// <summary>
    /// Intros whose embedding was copied from an older build of the book instead of computed again.
    /// </summary>
    public int Reused { get; set; }

    public string? LastError { get; set; }

    public DateTimeOffset? StartedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
