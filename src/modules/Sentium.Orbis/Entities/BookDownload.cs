namespace Sentium.Orbis.Entities;

/// <summary>
/// One book being fetched from the Kiwix catalog. <see cref="FileName"/>, <see cref="Sha256"/> and
/// <see cref="TotalBytes"/> come from the metalink (<c>.meta4</c>) once the transfer starts; the bytes go to
/// <c>books/&lt;FileName&gt;.part</c> and only get their final name after the checksum matched.
/// </summary>
internal sealed class BookDownload
{
    public Guid Id { get; set; }

    public Guid CatalogEntryId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Flavour { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Language { get; set; } = string.Empty;

    public DateOnly? Date { get; set; }

    public string Meta4Url { get; set; } = string.Empty;

    public string? FileName { get; set; }

    public string? Sha256 { get; set; }

    public long TotalBytes { get; set; }

    public long DownloadedBytes { get; set; }

    public DownloadState State { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    /// <summary>
    /// A newer build of a book that is already installed (queued by the update check or from the Library page).
    /// </summary>
    public bool IsUpdate { get; set; }

    public Guid? RequestedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }
}
