namespace Sentium.Setup.Install;

/// <summary>
/// The chat models the stack can serve: the sections of <c>infra/llm/models.ini</c> (its <c>[*]</c> section only
/// holds shared settings).
/// </summary>
internal static class ModelCatalog
{
    private const string SharedSection = "*";

    public static IReadOnlyList<string> Parse(string? presets)
    {
        if (string.IsNullOrEmpty(presets))
        {
            return [];
        }

        return presets.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 2 && line[0] == '[' && line[^1] == ']')
            .Select(line => line[1..^1].Trim())
            .Where(name => name.Length > 0 && name != SharedSection)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
