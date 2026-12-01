namespace Sentium.Orbis.Entities;

/// <summary>
/// One ZIM file in the library, shared by the whole household. <see cref="Slug"/> is the stable, dateless name kiwix
/// serves the book under; <see cref="ZimId"/> is the archive's own UUID (kiwix' book id), <see langword="null"/> only
/// for files that could not be read.
/// </summary>
internal sealed class Book
{
    public Guid Id { get; set; }

    public Guid? ZimId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Flavour { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Language { get; set; } = string.Empty;

    public string Creator { get; set; } = string.Empty;

    public string Publisher { get; set; } = string.Empty;

    public string Tags { get; set; } = string.Empty;

    public DateOnly? Date { get; set; }

    public int ArticleCount { get; set; }

    public int MediaCount { get; set; }

    public long SizeBytes { get; set; }

    public DateTimeOffset FileModifiedAt { get; set; }

    /// <summary>
    /// The 48×48 PNG kiwix shows for the book, kept here so the portal renders it without opening the archive.
    /// </summary>
    public byte[]? Illustration { get; set; }

    public bool HasFullTextIndex { get; set; }

    /// <summary>
    /// When the archive's checksum last matched (after a verified download, or a periodic integrity check).
    /// </summary>
    public DateTimeOffset? LastVerifiedAt { get; set; }

    public bool ChecksumFailed { get; set; }

    public BookStatus Status { get; set; }

    public BookSource Source { get; set; }

    public string? LastError { get; set; }

    public DateTimeOffset AddedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }
}
