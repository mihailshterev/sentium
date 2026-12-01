namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// One directory entry. <see cref="RunLength"/> 0 points to a leaf directory; otherwise the same tile bytes serve
/// <see cref="RunLength"/> consecutive tile ids (an ocean, say).
/// </summary>
internal readonly record struct PmTilesEntry(ulong TileId, ulong Offset, int Length, uint RunLength);
