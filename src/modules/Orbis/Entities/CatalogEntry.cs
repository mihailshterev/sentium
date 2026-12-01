namespace Sentium.Orbis.Entities;

/// <summary>
/// A book offered by the Kiwix catalog (OPDS), cached so the catalog can be browsed offline. <see cref="Id"/> is the
/// archive's UUID, the same value as <see cref="Book.ZimId"/> once it is installed. <see cref="Illustration"/> is
/// fetched the first time someone looks at the entry.
/// </summary>
internal sealed class CatalogEntry
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Flavour { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public string Language { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Tags { get; set; } = string.Empty;

    public int ArticleCount { get; set; }

    public int MediaCount { get; set; }

    public DateOnly? Date { get; set; }

    public long SizeBytes { get; set; }

    public string Meta4Url { get; set; } = string.Empty;

    public string? IllustrationPath { get; set; }

    public byte[]? Illustration { get; set; }

    public DateTimeOffset SeenAt { get; set; }
}
