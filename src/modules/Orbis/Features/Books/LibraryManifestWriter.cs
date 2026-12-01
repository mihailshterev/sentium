using System.Globalization;
using System.Text;
using System.Xml;
using Sentium.Orbis.Common;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Writes <c>library.xml</c>, the manifest kiwix-serve loads with <c>--library</c> and reloads with
/// <c>--monitorLibrary</c>. The attributes match what <c>kiwix-manage add</c> writes, filled from the metadata Orbis
/// already read, so no kiwix tool has to run. kiwix-serve exits when the file is missing, so it is written even when
/// the library is empty.
/// </summary>
internal sealed class LibraryManifestWriter(ILogger<LibraryManifestWriter> logger)
{
    private const string LibraryVersion = "20110515";
    private const string IllustrationMimeType = "image/png";

    private static readonly XmlWriterSettings Settings = new()
    {
        Indent = true,
        OmitXmlDeclaration = true,
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
    };

    /// <summary>
    /// Replaces the manifest atomically, and only when its content changes, so kiwix does not reload for nothing.
    /// </summary>
    /// <returns><see langword="true"/> when the file was written.</returns>
    public async Task<bool> WriteAsync(OrbisPaths paths, IReadOnlyCollection<Book> activeBooks, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(activeBooks);

        var content = Render(activeBooks);

        if (File.Exists(paths.Manifest) && string.Equals(await File.ReadAllTextAsync(paths.Manifest, ct), content, StringComparison.Ordinal))
        {
            return false;
        }

        Directory.CreateDirectory(paths.Root);
        var temporary = paths.Manifest + ".tmp";
        await File.WriteAllTextAsync(temporary, content, Settings.Encoding, ct);
        File.Move(temporary, paths.Manifest, overwrite: true);

        logger.LogInformation("Wrote the library manifest with {BookCount} books", activeBooks.Count);
        return true;
    }

    internal static string Render(IEnumerable<Book> books)
    {
        var builder = new StringBuilder();
        using (var writer = XmlWriter.Create(builder, Settings))
        {
            writer.WriteStartElement("library");
            writer.WriteAttributeString("version", LibraryVersion);

            foreach (var book in books.Where(b => b.ZimId is not null).OrderBy(b => b.FileName, StringComparer.Ordinal))
            {
                WriteBook(writer, book);
            }

            writer.WriteEndElement();
        }

        return builder.Append('\n').ToString();
    }

    private static void WriteBook(XmlWriter writer, Book book)
    {
        writer.WriteStartElement("book");
        writer.WriteAttributeString("id", book.ZimId!.Value.ToString());
        writer.WriteAttributeString("path", OrbisPaths.ManifestRelativePath(book.FileName));
        writer.WriteAttributeString("title", book.Title);
        writer.WriteAttributeString("description", book.Description);
        writer.WriteAttributeString("language", book.Language);
        writer.WriteAttributeString("creator", book.Creator);
        writer.WriteAttributeString("publisher", book.Publisher);
        writer.WriteAttributeString("name", book.Name);
        writer.WriteAttributeString("flavour", book.Flavour);
        writer.WriteAttributeString("tags", book.Tags);

        if (book.Illustration is { Length: > 0 } illustration)
        {
            writer.WriteAttributeString("faviconMimeType", IllustrationMimeType);
            writer.WriteAttributeString("favicon", Convert.ToBase64String(illustration));
        }

        if (book.Date is { } date)
        {
            writer.WriteAttributeString("date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        writer.WriteAttributeString("articleCount", book.ArticleCount.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("mediaCount", book.MediaCount.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("size", (book.SizeBytes / 1024).ToString(CultureInfo.InvariantCulture));
        writer.WriteEndElement();
    }
}
