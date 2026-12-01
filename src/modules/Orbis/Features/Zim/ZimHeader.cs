using System.Buffers.Binary;

namespace Sentium.Orbis.Features.Zim;

/// <summary>
/// The fixed 80-byte header at the start of every ZIM file (all fields little-endian).
/// </summary>
internal readonly record struct ZimHeader(
    ushort MajorVersion,
    ushort MinorVersion,
    Guid Uuid,
    uint EntryCount,
    uint ClusterCount,
    ulong PathPointerPosition,
    ulong TitlePointerPosition,
    ulong ClusterPointerPosition,
    ulong MimeListPosition,
    uint MainPage,
    uint LayoutPage,
    ulong ChecksumPosition)
{
    public const int Size = 80;
    public const uint MagicNumber = 72173914;
    public const uint NoPage = uint.MaxValue;

    /// <summary>
    /// ZIM 6.1 moved all content into namespace <c>C</c> (articles and media alike); older files keep articles in
    /// <c>A</c> and media in <c>I</c>.
    /// </summary>
    public bool UsesNewNamespaceScheme => MajorVersion > 6 || (MajorVersion == 6 && MinorVersion >= 1);

    public static ZimHeader Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Size)
        {
            throw new ZimFormatException("The file is too short to be a ZIM archive.");
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes) != MagicNumber)
        {
            throw new ZimFormatException("The file is not a ZIM archive (wrong magic number).");
        }

        var header = new ZimHeader(
            MajorVersion: BinaryPrimitives.ReadUInt16LittleEndian(bytes[4..]),
            MinorVersion: BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]),
            // libzim prints the UUID bytes in file order, which is the big-endian Guid layout; kiwix uses that string as
            // the book id.
            Uuid: new Guid(bytes.Slice(8, 16), bigEndian: true),
            EntryCount: BinaryPrimitives.ReadUInt32LittleEndian(bytes[24..]),
            ClusterCount: BinaryPrimitives.ReadUInt32LittleEndian(bytes[28..]),
            PathPointerPosition: BinaryPrimitives.ReadUInt64LittleEndian(bytes[32..]),
            TitlePointerPosition: BinaryPrimitives.ReadUInt64LittleEndian(bytes[40..]),
            ClusterPointerPosition: BinaryPrimitives.ReadUInt64LittleEndian(bytes[48..]),
            MimeListPosition: BinaryPrimitives.ReadUInt64LittleEndian(bytes[56..]),
            MainPage: BinaryPrimitives.ReadUInt32LittleEndian(bytes[64..]),
            LayoutPage: BinaryPrimitives.ReadUInt32LittleEndian(bytes[68..]),
            ChecksumPosition: BinaryPrimitives.ReadUInt64LittleEndian(bytes[72..]));

        if (header.MajorVersion is not (5 or 6))
        {
            throw new ZimFormatException($"ZIM major version {header.MajorVersion} is not supported.");
        }

        return header;
    }
}
