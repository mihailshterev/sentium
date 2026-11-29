using System.Security.Cryptography;

namespace Sentium.Setup.Env;

/// <summary>
/// The installation's secrets: generated once, never replaced. A new <c>POSTGRES_PASSWORD</c> would lock Sentium out of
/// a database that was initialized with the old one, so an existing value always wins over a fresh one.
/// </summary>
internal static class Secrets
{
    public const string PlaceholderPrefix = "change-me-";

    private const int Base64Bytes = 32;

    /// <summary>
    /// Base64 secrets, the same shape <c>scripts/setup.sh</c> generates.
    /// </summary>
    private static readonly string[] Base64Keys =
    [
        "POSTGRES_PASSWORD",
        "POSTGRES_APP_PASSWORD",
        "INTERNAL_API_KEY",
        "LLM_API_KEY",
        "SEARXNG_SECRET",
    ];

    /// <summary>
    /// The S3 credentials go into a connection string, so they are hex (never a ";").
    /// </summary>
    private static readonly Dictionary<string, int> HexKeyBytes = new(StringComparer.Ordinal)
    {
        ["STORAGE_ACCESS_KEY"] = 20,
        ["STORAGE_SECRET_KEY"] = 32,
    };

    public static IEnumerable<string> Keys => Base64Keys.Concat(HexKeyBytes.Keys);

    /// <summary>
    /// Every secret's value: the existing one when it is real, otherwise a new random one.
    /// </summary>
    /// <param name="kept">The secrets that already had a value and were kept.</param>
    public static Dictionary<string, string?> Resolve(IReadOnlyDictionary<string, string> existing, out IReadOnlyList<string> kept)
    {
        ArgumentNullException.ThrowIfNull(existing);

        var resolved = new Dictionary<string, string?>(StringComparer.Ordinal);
        var keptKeys = new List<string>();

        foreach (var key in Keys)
        {
            if (IsReal(existing.GetValueOrDefault(key)))
            {
                resolved[key] = existing[key];
                keptKeys.Add(key);
            }
            else
            {
                resolved[key] = HexKeyBytes.TryGetValue(key, out var bytes)
                    ? Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(bytes))
                    : Convert.ToBase64String(RandomNumberGenerator.GetBytes(Base64Bytes));
            }
        }

        kept = keptKeys;
        return resolved;
    }

    public static IReadOnlyList<string> ExistingIn(IReadOnlyDictionary<string, string> existing)
    {
        return Keys.Where(key => IsReal(existing.GetValueOrDefault(key))).ToList();
    }

    private static bool IsReal(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && !value.StartsWith(PlaceholderPrefix, StringComparison.Ordinal);
    }
}
