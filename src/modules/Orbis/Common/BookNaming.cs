using System.Text.RegularExpressions;

namespace Sentium.Orbis.Common;

/// <summary>
/// kiwix-serve names a book in its URLs after the file (<c>wikipedia_en_all_maxi_2026-08.zim</c> →
/// <c>wikipedia_en_all_maxi_2026-08</c>) and, with <c>--nodatealiases</c>, also without the trailing date. Orbis uses
/// that dateless alias as the book's slug, so links survive monthly updates.
/// </summary>
internal static partial class BookNaming
{
    public static string FileStem(string fileName) => Path.GetFileNameWithoutExtension(fileName);

    public static string Slug(string fileName)
    {
        var stem = FileStem(fileName);
        var match = DateSuffix().Match(stem);
        return match.Success ? stem[..match.Index] : stem;
    }

    [GeneratedRegex(@"_\d{4}-\d{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex DateSuffix();
}
