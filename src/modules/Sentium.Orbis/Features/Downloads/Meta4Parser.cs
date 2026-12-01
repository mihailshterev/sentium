using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// Reads a metalink v4 document (RFC 5854), as Kiwix' MirrorBrain serves next to every ZIM file. Only HTTPS mirrors are
/// kept unless <c>requireHttps</c> is off, and the file name must be a plain <c>.zim</c> name, since it becomes a path in
/// the books folder.
/// </summary>
internal static class Meta4Parser
{
    private static readonly XNamespace Metalink = "urn:ietf:params:xml:ns:metalink";

    private static readonly XmlReaderSettings Settings = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    /// <returns><see langword="null"/> when the document has no usable file, size, SHA-256 or mirror.</returns>
    public static Meta4File? Parse(string xml, bool requireHttps = true)
    {
        ArgumentNullException.ThrowIfNull(xml);

        XDocument document;
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), Settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return null;
        }

        var file = document.Root?.Element(Metalink + "file");
        var name = (string?)file?.Attribute("name");
        if (file is null || !IsPlainZimFileName(name))
        {
            return null;
        }

        var sha256 = file.Elements(Metalink + "hash")
            .FirstOrDefault(h => string.Equals((string?)h.Attribute("type"), "sha-256", StringComparison.OrdinalIgnoreCase))?.Value.Trim().ToLowerInvariant();
        if (sha256 is not { Length: 64 } || !sha256.All(char.IsAsciiHexDigitLower))
        {
            return null;
        }

        if (!long.TryParse(file.Element(Metalink + "size")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) || size <= 0)
        {
            return null;
        }

        var mirrors = file.Elements(Metalink + "url")
            .Select(u => (Url: u.Value.Trim(), Priority: int.TryParse((string?)u.Attribute("priority"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var p) ? p : int.MaxValue))
            .Where(u => Uri.TryCreate(u.Url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || (!requireHttps && uri.Scheme == Uri.UriSchemeHttp)))
            .OrderBy(u => u.Priority)
            .Select(u => new Uri(u.Url))
            .ToList();

        return mirrors.Count == 0 ? null : new Meta4File(name!, size, sha256, mirrors);
    }

    internal static bool IsPlainZimFileName(string? name)
    {
        return name is { Length: > 4 and <= OrbisLimits.FileNameMax }
            && name.EndsWith(OrbisPaths.ZimExtension, StringComparison.Ordinal)
            && name.IndexOfAny(['/', '\\', ':', '\0']) < 0
            && !name.StartsWith('.')
            && Path.GetFileName(name) == name;
    }
}
