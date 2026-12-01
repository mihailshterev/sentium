using System.Globalization;
using System.Text;

namespace Sentium.Orbis.Features.Maps;

internal static class PlaceNames
{
    /// <summary>
    /// Lower case without accents, every run of non-letters one space: "Veliko Tarnovo", "veliko-tărnovo" and
    /// "VELIKO TARNOVO" all become "veliko tarnovo". Works the same for Cyrillic, Greek and other scripts.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark)
            {
                continue;
            }

            if (!char.IsLetterOrDigit(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    /// <summary>
    /// The searchable text of a place: each name normalized, with a space before every word, so
    /// <c>LIKE '% ' || query || '%'</c> matches the start of any word of either name.
    /// </summary>
    public static string SearchText(string name, string? nameEn)
    {
        var local = Normalize(name);
        var english = Normalize(nameEn);
        return english.Length == 0 || english == local ? $" {local}" : $" {local} {english}";
    }
}
