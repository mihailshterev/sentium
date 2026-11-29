using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Sentium.Setup.Install;

/// <summary>
/// The install directory and its <c>.setup</c> folder: the only channel between this container and the installer
/// script on the host. The container writes requests (<c>apply.json</c>, <c>finished</c>); the script writes facts
/// and progress (<c>host-facts.json</c>, <c>install.json</c>, <c>compose.log</c>, <c>services.json</c>,
/// <c>models-init.log</c>, <c>root-ca.crt</c>). The script, not this container, runs Docker.
/// </summary>
internal sealed class SetupWorkspace(IOptions<SetupOptions> options)
{
    public const string EnvFileName = ".env";
    public const string TemplateFileName = ".env.example";
    public const string ModelPresetsPath = "infra/llm/models.ini";

    private const string StateFolder = ".setup";
    private const int TailBytes = 64 * 1024;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Root => options.Value.InstallDirectory;

    public string EnvPath => Path.Combine(Root, EnvFileName);

    public string TemplatePath => Path.Combine(Root, TemplateFileName);

    public string ModelPresets => Path.Combine(Root, ModelPresetsPath);

    public string HostFacts => StatePath("host-facts.json");

    public string ApplyRequest => StatePath("apply.json");

    public string InstallStatus => StatePath("install.json");

    public string ComposeLog => StatePath("compose.log");

    public string Services => StatePath("services.json");

    public string ModelsLog => StatePath("models-init.log");

    public string RootCa => StatePath("root-ca.crt");

    public string Finished => StatePath("finished");

    public string StatePath(string name) => Path.Combine(Root, StateFolder, name);

    public async Task<T?> ReadJsonAsync<T>(string path, CancellationToken ct)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<T>(stream, Json, ct);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or JsonException or IOException)
        {
            // Missing or caught mid-write by the script: the next poll reads it again.
            return default;
        }
    }

    public async Task<string?> ReadTextAsync(string path, CancellationToken ct)
    {
        try
        {
            return await File.ReadAllTextAsync(path, ct);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or IOException)
        {
            return null;
        }
    }

    /// <summary>
    /// The last <paramref name="count"/> lines of a log the script appends to, reading at most its last 64 KB.
    /// </summary>
    public async Task<IReadOnlyList<string>> TailAsync(string path, int count, CancellationToken ct)
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Seek(Math.Max(0, stream.Length - TailBytes), SeekOrigin.Begin);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var text = await reader.ReadToEndAsync(ct);
            return text.Replace("\r", string.Empty, StringComparison.Ordinal)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .TakeLast(count)
                .ToArray();
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or IOException)
        {
            return [];
        }
    }

    /// <summary>
    /// Writes beside the target and renames over it, so the script (or Compose) never reads half a file.
    /// </summary>
    public static async Task WriteAtomicallyAsync(string path, string content, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        await File.WriteAllTextAsync(temporary, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ct);
        File.Move(temporary, path, overwrite: true);
    }
}
