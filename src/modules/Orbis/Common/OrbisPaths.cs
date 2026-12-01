namespace Sentium.Orbis.Common;

/// <summary>
/// The library layout: <c>books/*.zim</c> plus the <c>library.xml</c> manifest kiwix-serve watches. Paths inside the
/// manifest are relative to it, so the directory can be mounted at different paths in the two containers.
/// </summary>
internal sealed class OrbisPaths(string root)
{
    public const string BooksFolder = "books";
    public const string ManifestFileName = "library.xml";
    public const string ZimExtension = ".zim";
    public const string PartialExtension = ".part";

    public string Root { get; } = root;

    public string Books => Path.Combine(Root, BooksFolder);

    public string Manifest => Path.Combine(Root, ManifestFileName);

    public string BookFile(string fileName) => Path.Combine(Books, fileName);

    public static string ManifestRelativePath(string fileName) => $"{BooksFolder}/{fileName}";
}
