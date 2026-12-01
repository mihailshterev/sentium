namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// The cluster-ordered list of HTML articles in one archive (see <see cref="ZimArchive.PlanArticleWalk"/>). The order is
/// fixed for a given file, so <see cref="Read"/> can resume from an ordinal saved by an earlier, interrupted walk.
/// </summary>
internal sealed class ZimArticleWalk(ZimArchive archive, ZimArticleWalk.Position[] positions)
{
    public int Count => positions.Length;

    public IEnumerable<ZimArticle> Read(int fromOrdinal = 0, CancellationToken ct = default)
    {
        ZimCluster? cluster = null;
        var clusterNumber = uint.MaxValue;

        for (var ordinal = Math.Max(0, fromOrdinal); ordinal < positions.Length; ordinal++)
        {
            ct.ThrowIfCancellationRequested();

            var position = positions[ordinal];
            if (position.Cluster != clusterNumber)
            {
                cluster = archive.ReadCluster(position.Cluster);
                clusterNumber = position.Cluster;
            }

            var entry = archive.ReadEntry(position.EntryIndex);
            yield return new ZimArticle(ordinal, entry.Index, entry.Path, entry.Title, cluster!.GetBlob(position.Blob));
        }
    }

    internal readonly record struct Position(uint Cluster, uint Blob, uint EntryIndex) : IComparable<Position>
    {
        public int CompareTo(Position other)
        {
            var byCluster = Cluster.CompareTo(other.Cluster);
            return byCluster != 0 ? byCluster : Blob.CompareTo(other.Blob);
        }
    }
}
