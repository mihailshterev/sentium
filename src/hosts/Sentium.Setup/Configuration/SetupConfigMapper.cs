using System.Globalization;
using Sentium.Setup.Env;

namespace Sentium.Setup.Configuration;

/// <summary>
/// Between the wizard's answers and <c>.env</c> variables. The defaults mirror <c>.env.example</c>.
/// </summary>
internal static class SetupConfigMapper
{
    public const string DefaultHostname = "sentium.home.arpa";
    public const int DefaultHttpPort = 80;
    public const int DefaultHttpsPort = 443;
    public const string DefaultSandboxJobsDirectory = "/tmp/sentium-sandbox";
    public const string DefaultBackupTime = "03:00";
    public const string DefaultTimeZone = "UTC";
    public const int DefaultKeepDaily = 7;
    public const int DefaultKeepWeekly = 4;

    /// <summary>
    /// The answers an existing <c>.env</c> (or the template) implies, to pre-fill the wizard.
    /// </summary>
    public static SetupConfig FromEnv(IReadOnlyDictionary<string, string> env, string defaultModel)
    {
        ArgumentNullException.ThrowIfNull(env);

        var (useGpu, speechEnabled, libraryEnabled) = ComposePlan.Parse(env.GetValueOrDefault(EnvKeys.ComposeFile));

        return new SetupConfig(
            Hostnames: Text(env, EnvKeys.Hostname) ?? DefaultHostname,
            HttpPort: Number(env, EnvKeys.HttpPort, DefaultHttpPort),
            HttpsPort: Number(env, EnvKeys.HttpsPort, DefaultHttpsPort),
            ChatModel: Text(env, EnvKeys.Model) ?? defaultModel,
            UseGpu: useGpu,
            HuggingFaceToken: Text(env, EnvKeys.HuggingFaceToken),
            SpeechEnabled: speechEnabled,
            SandboxJobsDirectory: Text(env, EnvKeys.SandboxJobsDirectory) ?? DefaultSandboxJobsDirectory,
            McpEnabled: string.Equals(Text(env, EnvKeys.McpEnabled), "true", StringComparison.OrdinalIgnoreCase),
            LibraryEnabled: libraryEnabled,
            LibraryDirectory: Text(env, EnvKeys.LibraryDirectory),
            BackupDestination: Text(env, EnvKeys.BackupDestination),
            BackupTime: Text(env, EnvKeys.BackupTime) ?? DefaultBackupTime,
            BackupTimeZone: Text(env, EnvKeys.BackupTimeZone) ?? DefaultTimeZone,
            BackupKeepDaily: Number(env, EnvKeys.BackupKeepDaily, DefaultKeepDaily),
            BackupKeepWeekly: Number(env, EnvKeys.BackupKeepWeekly, DefaultKeepWeekly),
            BackupAgeRecipient: Text(env, EnvKeys.BackupAgeRecipient));
    }

    /// <summary>
    /// The variables for <see cref="EnvFile.Render"/>; <see langword="null"/> leaves the template's line as it is.
    /// </summary>
    public static Dictionary<string, string?> ToEnv(SetupConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [EnvKeys.Hostname] = config.Hostnames.Trim(),
            [EnvKeys.HttpPort] = config.HttpPort.ToString(CultureInfo.InvariantCulture),
            [EnvKeys.HttpsPort] = config.HttpsPort.ToString(CultureInfo.InvariantCulture),
            [EnvKeys.Model] = config.ChatModel,
            [EnvKeys.HuggingFaceToken] = config.HuggingFaceToken?.Trim() ?? string.Empty,
            [EnvKeys.SandboxJobsDirectory] = config.SandboxJobsDirectory.Trim(),
            [EnvKeys.McpEnabled] = config.McpEnabled ? "true" : "false",
            [EnvKeys.LibraryDirectory] = Blank(config.LibraryDirectory) ? null : config.LibraryDirectory!.Trim(),
            [EnvKeys.BackupDestination] = Blank(config.BackupDestination) ? null : config.BackupDestination!.Trim(),
            [EnvKeys.BackupTime] = config.BackupTime,
            [EnvKeys.BackupTimeZone] = config.BackupTimeZone,
            [EnvKeys.BackupKeepDaily] = config.BackupKeepDaily.ToString(CultureInfo.InvariantCulture),
            [EnvKeys.BackupKeepWeekly] = config.BackupKeepWeekly.ToString(CultureInfo.InvariantCulture),
            [EnvKeys.BackupAgeRecipient] = config.BackupAgeRecipient?.Trim() ?? string.Empty,
            [EnvKeys.ComposeFile] = ComposePlan.ToComposeFile(config.UseGpu, config.SpeechEnabled, config.LibraryEnabled),
            [EnvKeys.ComposePathSeparator] = ComposePlan.Separator,
        };
    }

    private static string? Text(IReadOnlyDictionary<string, string> env, string key)
    {
        return env.TryGetValue(key, out var value) && !Blank(value) ? value.Trim() : null;
    }

    private static int Number(IReadOnlyDictionary<string, string> env, string key, int fallback)
    {
        return int.TryParse(Text(env, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : fallback;
    }

    private static bool Blank(string? value) => string.IsNullOrWhiteSpace(value);
}
