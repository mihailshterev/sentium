using System.Text.Json;

namespace Sentium.Setup.Install;

/// <param name="State">Docker's container state: created, running, exited, restarting…</param>
/// <param name="Health">healthy, starting, unhealthy, or empty for a service without a healthcheck.</param>
internal sealed record ComposeServiceStatus(string Service, string State, string Health, int ExitCode)
{
    /// <summary>
    /// Parses <c>docker compose ps --format json</c>, which older Compose releases print as one JSON array and newer
    /// ones as one object per line.
    /// </summary>
    public static IReadOnlyList<ComposeServiceStatus> Parse(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var trimmed = output.Trim();
        var documents = trimmed.StartsWith('[')
            ? [trimmed]
            : trimmed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var services = new List<ComposeServiceStatus>();
        foreach (var document in documents)
        {
            try
            {
                using var json = JsonDocument.Parse(document);
                var root = json.RootElement;
                if (root.ValueKind == JsonValueKind.Array)
                {
                    services.AddRange(root.EnumerateArray().Select(FromElement));
                }
                else if (root.ValueKind == JsonValueKind.Object)
                {
                    services.Add(FromElement(root));
                }
            }
            catch (JsonException)
            {
                // A line Compose printed that is not JSON (a warning): skip it.
            }
        }

        return services.OrderBy(s => s.Service, StringComparer.Ordinal).ToArray();
    }

    private static ComposeServiceStatus FromElement(JsonElement element)
    {
        return new ComposeServiceStatus(
            Text(element, "Service"),
            Text(element, "State"),
            Text(element, "Health"),
            element.TryGetProperty("ExitCode", out var code) && code.TryGetInt32(out var exit) ? exit : 0);
    }

    private static string Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
    }
}
