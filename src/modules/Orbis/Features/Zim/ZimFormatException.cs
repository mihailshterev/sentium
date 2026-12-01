namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// The file is not a ZIM archive this reader understands, or its structure is damaged.
/// </summary>
internal class ZimFormatException : Exception
{
    public ZimFormatException()
    {
    }

    public ZimFormatException(string message) : base(message)
    {
    }

    public ZimFormatException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
