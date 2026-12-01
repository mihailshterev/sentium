namespace Sentium.Orbis.Entities;

/// <summary>
/// The single row recording the last catalog refresh, so the portal can say "catalog as of …" while offline.
/// </summary>
internal sealed class CatalogState
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public DateTimeOffset? RefreshedAt { get; set; }

    public DateTimeOffset? LastAttemptAt { get; set; }

    public string? LastError { get; set; }

    public int EntryCount { get; set; }
}
