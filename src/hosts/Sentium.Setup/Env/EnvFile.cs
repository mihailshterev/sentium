using System.Text.RegularExpressions;

namespace Sentium.Setup.Env;

/// <summary>
/// Reads and renders Compose <c>.env</c> files. Rendering starts from <c>.env.example</c>, so the result keeps its
/// comments and order and stays readable next to the documentation.
/// </summary>
internal static partial class EnvFile
{
    private const string KeptHeader = "# --- Kept from the previous .env ---";

    /// <summary>
    /// The active (uncommented) assignments; a later one wins, as in Compose.
    /// </summary>
    public static Dictionary<string, string> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in SplitLines(text))
        {
            var match = ActiveAssignment().Match(line);
            if (match.Success)
            {
                values[match.Groups["key"].Value] = Unquote(match.Groups["value"].Value.Trim());
            }
        }

        return values;
    }

    /// <summary>
    /// Renders <paramref name="template"/> with each variable set, in order of precedence, to its entry in
    /// <paramref name="values"/>, then its value in <paramref name="existing"/>, then the template's own line. A
    /// <see langword="null"/> entry in <paramref name="values"/> means "the template's default": its line stays as it
    /// is, commented out or not. Variables of <paramref name="existing"/> the template lacks are kept at the end.
    /// </summary>
    public static string Render(
        string template,
        IReadOnlyDictionary<string, string> existing,
        IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(values);

        var handled = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<string>();

        foreach (var line in SplitLines(template))
        {
            lines.Add(RenderLine(line, existing, values, handled));
        }

        var extra = existing.Where(e => !handled.Contains(e.Key) && !values.ContainsKey(e.Key))
            .Select(e => $"{e.Key}={e.Value}")
            .Concat(values.Where(v => v.Value is not null && !handled.Contains(v.Key)).Select(v => $"{v.Key}={v.Value}"))
            .ToList();

        if (extra.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add(KeptHeader);
            lines.AddRange(extra);
        }

        return string.Join('\n', lines).TrimEnd('\n') + "\n";
    }

    private static string RenderLine(
        string line,
        IReadOnlyDictionary<string, string> existing,
        IReadOnlyDictionary<string, string?> values,
        HashSet<string> handled)
    {
        var active = ActiveAssignment().Match(line);
        var commented = active.Success ? Match.Empty : CommentedAssignment().Match(line);
        var match = active.Success ? active : commented;
        if (!match.Success)
        {
            return line;
        }

        var key = match.Groups["key"].Value;
        if (!handled.Add(key))
        {
            return line;
        }

        if (values.TryGetValue(key, out var value))
        {
            return value is null ? line : $"{key}={value}";
        }

        return existing.TryGetValue(key, out var kept) ? $"{key}={kept}" : line;
    }

    private static string Unquote(string value)
    {
        var quoted = value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0];
        return quoted ? value[1..^1] : value;
    }

    private static string[] SplitLines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

    [GeneratedRegex(@"^(?<key>[A-Z][A-Z0-9_]*)=(?<value>.*)$")]
    private static partial Regex ActiveAssignment();

    // "# KEY=value": an optional variable the template documents but leaves unset.
    [GeneratedRegex(@"^#\s?(?<key>[A-Z][A-Z0-9_]*)=(?<value>.*)$")]
    private static partial Regex CommentedAssignment();
}
