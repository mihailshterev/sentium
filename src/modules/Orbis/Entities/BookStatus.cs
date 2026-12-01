using System.Text.Json.Serialization;

namespace Sentium.Orbis.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<BookStatus>))]
internal enum BookStatus
{
    /// <summary>
    /// Listed in the manifest and served by kiwix.
    /// </summary>
    Active,

    /// <summary>
    /// A newer version of the same book (same slug) is active; the file stays on disk but is not served, because kiwix
    /// can only map one book to a dateless alias.
    /// </summary>
    Superseded,

    /// <summary>
    /// The file is gone from the books folder.
    /// </summary>
    Missing,

    /// <summary>
    /// The file is not a readable ZIM archive, or duplicates another book's id (<see cref="Book.LastError"/> says which).
    /// </summary>
    Invalid,

    /// <summary>
    /// Copied into the books folder by hand and not yet checked: it is served once its built-in checksum has been
    /// verified (which starts right after the scan that found it). Downloads are verified as they arrive.
    /// </summary>
    Verifying,

    /// <summary>
    /// The archive's built-in checksum no longer matches (disk error, truncated copy). Not served until the file is
    /// replaced; a changed file is read and verified again.
    /// </summary>
    Corrupt
}
