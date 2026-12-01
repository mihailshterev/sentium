namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// A cluster uses a compression this reader does not implement: xz/LZMA2 (ZIM files built before about 2021) or the
/// long-deprecated zlib and bzip2. kiwix-serve still reads such files; only Orbis' own extraction cannot.
/// </summary>
internal sealed class ZimUnsupportedCompressionException : ZimFormatException
{
    public ZimUnsupportedCompressionException()
    {
    }

    public ZimUnsupportedCompressionException(string message) : base(message)
    {
    }

    public ZimUnsupportedCompressionException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
