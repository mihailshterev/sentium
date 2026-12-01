using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using ZstdSharp;

namespace Sentium.Tests.Unit.Modules.Orbis;

/// <summary>
/// Writes small, valid ZIM files for reader tests: one zstd cluster for compressed entries, one uncompressed cluster
/// for the rest, sorted path and title pointer lists and the trailing MD5. The section order differs from libzim's
/// (the format only links sections by their header positions), which keeps the reader honest about using them.
/// </summary>
internal sealed class TestZimBuilder
{
    private const string ListingMimeType = "application/octet-stream+zimlisting";

    private readonly List<PendingEntry> entries = [];
    private readonly List<string> mimeTypes = [];

    public Guid Uuid { get; init; } = Guid.Parse("5198c709-7c5b-169d-2fba-b93695942782");

    public ushort MinorVersion { get; init; } = 1;

    public bool ExtendedClusters { get; init; }

    public TestZimBuilder Add(char ns, string path, string content, string mimeType = "text/html", string title = "", bool compressed = true)
        => Add(ns, path, Encoding.UTF8.GetBytes(content), mimeType, title, compressed);

    public TestZimBuilder Add(char ns, string path, byte[] content, string mimeType, string title = "", bool compressed = true)
    {
        if (!mimeTypes.Contains(mimeType))
        {
            mimeTypes.Add(mimeType);
        }

        entries.Add(new PendingEntry(ns, path, title) { MimeType = mimeType, Content = content, Compressed = compressed });
        return this;
    }

    public TestZimBuilder AddRedirect(char ns, string path, string targetPath, string title = "")
    {
        entries.Add(new PendingEntry(ns, path, title) { RedirectTarget = (ns, targetPath) });
        return this;
    }

    public TestZimBuilder AddMetadata(string name, string value) => Add('M', name, value, "text/plain");

    /// <summary>
    /// Adds the ZIM 6.1 front-article listing for the given content paths; call after adding them.
    /// </summary>
    public TestZimBuilder AddFrontArticleListing(params string[] paths)
    {
        AddListingMimeType();
        entries.Add(new PendingEntry('X', "listing/titleOrdered/v1", string.Empty)
        {
            MimeType = ListingMimeType,
            Compressed = true,
            FrontArticles = paths,
        });

        return this;
    }

    public byte[] Build()
    {
        if (MinorVersion >= 1 && !entries.Any(e => e.IsTitleListing))
        {
            AddListingMimeType();
            entries.Add(new PendingEntry('X', "listing/titleOrdered/v0", string.Empty)
            {
                MimeType = ListingMimeType,
                Compressed = true,
                IsTitleListing = true,
            });
        }

        var sorted = entries
            .OrderBy(e => (byte)e.Namespace)
            .ThenBy(e => Encoding.UTF8.GetBytes(e.Path), ByteComparer.Instance)
            .ToList();
        var indexOf = sorted.Select((e, i) => (e, i)).ToDictionary(x => (x.e.Namespace, x.e.Path), x => (uint)x.i);

        foreach (var entry in sorted.Where(e => e.FrontArticles is not null))
        {
            // Sorted by title like the real listing: libzim binary-searches it.
            var front = entry.FrontArticles!
                .Select(path => sorted[(int)indexOf[('C', path)]])
                .OrderBy(e => e.Title.Length == 0 ? e.Path : e.Title, StringComparer.Ordinal);
            entry.Content = [.. front.SelectMany(e => BitConverter.GetBytes(indexOf[('C', e.Path)]))];
        }

        // libzim's title suggestions (kiwix /suggest) fall back to this listing of every content entry by title when a
        // book has no Xapian title index.
        foreach (var entry in sorted.Where(e => e.IsTitleListing))
        {
            var byTitle = sorted
                .Select((e, i) => (Entry: e, Index: (uint)i))
                .Where(x => x.Entry.Namespace == 'C')
                .OrderBy(x => x.Entry.Title.Length == 0 ? x.Entry.Path : x.Entry.Title, StringComparer.Ordinal);
            entry.Content = [.. byTitle.SelectMany(x => BitConverter.GetBytes(x.Index))];
        }

        var compressedBlobs = sorted.Where(e => e.Content is not null && e.Compressed).ToList();
        var plainBlobs = sorted.Where(e => e.Content is not null && !e.Compressed).ToList();

        var mimeList = new MemoryStream();
        foreach (var mime in mimeTypes)
        {
            mimeList.Write(Encoding.UTF8.GetBytes(mime));
            mimeList.WriteByte(0);
        }

        mimeList.WriteByte(0);

        var clusters = new List<byte[]>();
        var clusterOf = new Dictionary<PendingEntry, (uint Cluster, uint Blob)>();
        AddCluster(compressedBlobs, compressed: true);
        AddCluster(plainBlobs, compressed: false);

        var direntBytes = sorted.Select(e => EncodeDirent(e, clusterOf, indexOf, mimeTypes)).ToList();

        var mimePos = (ulong)80;
        var pathPtrPos = mimePos + (ulong)mimeList.Length;
        var titlePtrPos = pathPtrPos + ((ulong)sorted.Count * 8);
        var clusterPtrPos = titlePtrPos + ((ulong)sorted.Count * 4);
        var direntPos = clusterPtrPos + ((ulong)clusters.Count * 8);

        var direntOffsets = new List<ulong>();
        var position = direntPos;
        foreach (var dirent in direntBytes)
        {
            direntOffsets.Add(position);
            position += (ulong)dirent.Length;
        }

        var clusterOffsets = new List<ulong>();
        foreach (var cluster in clusters)
        {
            clusterOffsets.Add(position);
            position += (ulong)cluster.Length;
        }

        var checksumPos = position;

        var file = new MemoryStream();
        var header = new byte[80];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 72173914);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(4), 6);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(6), MinorVersion);
        Uuid.TryWriteBytes(header.AsSpan(8, 16), bigEndian: true, out _);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(24), (uint)sorted.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(28), (uint)clusters.Count);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(32), pathPtrPos);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(40), titlePtrPos);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(48), clusterPtrPos);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(56), mimePos);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(64), uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(68), uint.MaxValue);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(72), checksumPos);
        file.Write(header);
        file.Write(mimeList.ToArray());

        foreach (var offset in direntOffsets)
        {
            WriteUInt64(file, offset);
        }

        foreach (var index in sorted.Select((e, i) => (e, i)).OrderBy(x => x.e.Title.Length == 0 ? x.e.Path : x.e.Title, StringComparer.Ordinal).Select(x => x.i))
        {
            WriteUInt32(file, (uint)index);
        }

        foreach (var offset in clusterOffsets)
        {
            WriteUInt64(file, offset);
        }

        foreach (var dirent in direntBytes)
        {
            file.Write(dirent);
        }

        foreach (var cluster in clusters)
        {
            file.Write(cluster);
        }

        file.Write(MD5.HashData(file.ToArray()));
        return file.ToArray();

        void AddCluster(List<PendingEntry> blobs, bool compressed)
        {
            if (blobs.Count == 0)
            {
                return;
            }

            var offsetSize = ExtendedClusters ? 8 : 4;
            var body = new MemoryStream();
            var offset = (ulong)((blobs.Count + 1) * offsetSize);
            for (var i = 0; i <= blobs.Count; i++)
            {
                if (ExtendedClusters)
                {
                    WriteUInt64(body, offset);
                }
                else
                {
                    WriteUInt32(body, (uint)offset);
                }

                if (i < blobs.Count)
                {
                    offset += (ulong)blobs[i].Content!.Length;
                }
            }

            for (var i = 0; i < blobs.Count; i++)
            {
                body.Write(blobs[i].Content);
                clusterOf[blobs[i]] = ((uint)clusters.Count, (uint)i);
            }

            var info = (byte)((compressed ? 5 : 1) | (ExtendedClusters ? 0x10 : 0));
            using var compressor = new Compressor();
            var payload = compressed ? compressor.Wrap(body.ToArray()).ToArray() : body.ToArray();
            clusters.Add([info, .. payload]);
        }
    }

    private void AddListingMimeType()
    {
        if (!mimeTypes.Contains(ListingMimeType))
        {
            mimeTypes.Add(ListingMimeType);
        }
    }

    private static byte[] EncodeDirent(
        PendingEntry entry,
        Dictionary<PendingEntry, (uint Cluster, uint Blob)> clusterOf,
        Dictionary<(char, string), uint> indexOf,
        List<string> mimeTypes)
    {
        var stream = new MemoryStream();
        if (entry.RedirectTarget is { } target)
        {
            WriteUInt16(stream, 0xFFFF);
            stream.WriteByte(0);
            stream.WriteByte((byte)entry.Namespace);
            WriteUInt32(stream, 0);
            WriteUInt32(stream, indexOf[target]);
        }
        else
        {
            var (cluster, blob) = clusterOf[entry];
            WriteUInt16(stream, (ushort)mimeTypes.IndexOf(entry.MimeType!));
            stream.WriteByte(0);
            stream.WriteByte((byte)entry.Namespace);
            WriteUInt32(stream, 0);
            WriteUInt32(stream, cluster);
            WriteUInt32(stream, blob);
        }

        stream.Write(Encoding.UTF8.GetBytes(entry.Path));
        stream.WriteByte(0);
        stream.Write(Encoding.UTF8.GetBytes(entry.Title));
        stream.WriteByte(0);

        return stream.ToArray();
    }

    private static void WriteUInt16(Stream stream, ushort value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void WriteUInt32(Stream stream, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void WriteUInt64(Stream stream, ulong value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private sealed class PendingEntry(char ns, string path, string title)
    {
        public char Namespace { get; } = ns;

        public string Path { get; } = path;

        public string Title { get; } = title;

        public string? MimeType { get; init; }

        public byte[]? Content { get; set; }

        public bool Compressed { get; init; }

        public (char, string)? RedirectTarget { get; init; }

        public string[]? FrontArticles { get; init; }

        public bool IsTitleListing { get; init; }
    }

    private sealed class ByteComparer : IComparer<byte[]>
    {
        public static readonly ByteComparer Instance = new();

        public int Compare(byte[]? x, byte[]? y) => x.AsSpan().SequenceCompareTo(y);
    }
}
