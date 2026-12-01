namespace Sentium.Orbis.Features.Zim;

internal enum ZimEntryKind
{
    Content,
    Redirect,

    /// <summary>
    /// Link-target and deleted entries of old ZIM files: they carry no content and resolve to nothing.
    /// </summary>
    Placeholder
}
