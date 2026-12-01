namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// The map file is damaged, not a PMTiles v3 archive, or uses a compression Orbis cannot read.
/// </summary>
internal sealed class PmTilesFormatException : Exception
{
    public PmTilesFormatException()
    {
    }

    public PmTilesFormatException(string message)
        : base(message)
    {
    }

    public PmTilesFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
