namespace Sentium.Orbis.Entities;

/// <summary>
/// The place index of one map file. The file's size and modification time tell whether the rows are still for the
/// file on disk; a replaced file is indexed again.
/// </summary>
internal sealed class MapPlaceIndex
{
    public string MapFile { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public DateTimeOffset ModifiedAt { get; set; }

    public MapPlaceIndexState State { get; set; }

    public int PlaceCount { get; set; }

    public string? LastError { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
