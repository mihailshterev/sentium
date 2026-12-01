namespace Sentium.Orbis.Features.Zim;

internal sealed partial class ZimArchive
{
    private const string HtmlMimeType = "text/html";

    /// <summary>
    /// Plans a walk over every HTML article, ordered by cluster so each cluster is decompressed once: articles sorted
    /// by path are scattered across clusters, and a full Wikipedia has millions of them. Only compact positions are
    /// kept in memory; paths and titles are read as the walk reaches them.
    /// </summary>
    public ZimArticleWalk PlanArticleWalk(CancellationToken ct = default)
    {
        var htmlMime = IndexOfMimeType(HtmlMimeType);
        var positions = new List<ZimArticleWalk.Position>();

        if (htmlMime >= 0)
        {
            foreach (var index in ReadFrontArticleIndexes() ?? AllEntryIndexes())
            {
                ct.ThrowIfCancellationRequested();

                var entry = ReadEntry(index);
                if (entry.Kind == ZimEntryKind.Content && entry.Namespace == ContentNamespace && entry.MimeTypeIndex == htmlMime)
                {
                    positions.Add(new ZimArticleWalk.Position(entry.ClusterNumber, entry.BlobNumber, entry.Index));
                }
            }
        }

        positions.Sort();
        return new ZimArticleWalk(this, [.. positions]);
    }

    private int IndexOfMimeType(string mimeType)
    {
        for (var i = 0; i < MimeTypes.Count; i++)
        {
            // Writers may append parameters ("text/html;raw=true" marks layout pages in old files), which are not articles.
            if (string.Equals(MimeTypes[i], mimeType, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private IEnumerable<uint> AllEntryIndexes()
    {
        for (uint i = 0; i < Header.EntryCount; i++)
        {
            yield return i;
        }
    }
}
