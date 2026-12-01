using System.Text.RegularExpressions;

namespace Sentium.Setup.Configuration;

/// <summary>
/// Checks the wizard's answers before anything is written. Every value lands unquoted in <c>.env</c>, where Compose
/// would read <c>$</c> as interpolation and <c>#</c> as a comment, so free text is held to a safe alphabet.
/// </summary>
internal static partial class SetupConfigValidator
{
    private const int MinPort = 1;
    private const int MaxPort = 65535;
    private const int MaxRetention = 365;

    /// <returns>Field name to messages; empty when the answers are fine.</returns>
    public static Dictionary<string, string[]> Validate(SetupConfig config, IReadOnlyCollection<string> models)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(models);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        void Fail(string field, string message) => errors[field] = [message];

        var hostnames = config.Hostnames.Split(',', StringSplitOptions.TrimEntries);
        if (hostnames.Length == 0 || hostnames.Any(h => !Hostname().IsMatch(h)))
        {
            Fail(nameof(SetupConfig.Hostnames), "Use host names (letters, digits, dots and dashes), separated by commas.");
        }

        if (config.HttpPort is < MinPort or > MaxPort)
        {
            Fail(nameof(SetupConfig.HttpPort), "Pick a port between 1 and 65535.");
        }

        if (config.HttpsPort is < MinPort or > MaxPort || config.HttpsPort == config.HttpPort)
        {
            Fail(nameof(SetupConfig.HttpsPort), "Pick a port between 1 and 65535, different from the HTTP port.");
        }

        if (!models.Contains(config.ChatModel))
        {
            Fail(nameof(SetupConfig.ChatModel), "Pick one of the models declared in infra/llm/models.ini.");
        }

        if (!string.IsNullOrEmpty(config.HuggingFaceToken) && !Token().IsMatch(config.HuggingFaceToken))
        {
            Fail(nameof(SetupConfig.HuggingFaceToken), "A Hugging Face token has only letters, digits, '-' and '_'.");
        }

        if (!AbsolutePath().IsMatch(config.SandboxJobsDirectory))
        {
            Fail(nameof(SetupConfig.SandboxJobsDirectory), "Use an absolute Linux path such as /tmp/sentium-sandbox.");
        }

        if (!string.IsNullOrWhiteSpace(config.BackupDestination) && !HostPath().IsMatch(config.BackupDestination))
        {
            Fail(nameof(SetupConfig.BackupDestination), "Use a plain path without $, #, quotes or line breaks.");
        }

        if (config.LibraryEnabled && !string.IsNullOrWhiteSpace(config.LibraryDirectory) && !HostPath().IsMatch(config.LibraryDirectory))
        {
            Fail(nameof(SetupConfig.LibraryDirectory), "Use a plain path without $, #, quotes or line breaks.");
        }

        if (!TimeOfDay().IsMatch(config.BackupTime))
        {
            Fail(nameof(SetupConfig.BackupTime), "Use a 24-hour time such as 03:00.");
        }

        if (!TimeZoneId().IsMatch(config.BackupTimeZone))
        {
            Fail(nameof(SetupConfig.BackupTimeZone), "Use an IANA time zone such as Europe/Sofia.");
        }

        if (config.BackupKeepDaily is < 1 or > MaxRetention)
        {
            Fail(nameof(SetupConfig.BackupKeepDaily), "Keep between 1 and 365 daily backups.");
        }

        if (config.BackupKeepWeekly is < 0 or > MaxRetention)
        {
            Fail(nameof(SetupConfig.BackupKeepWeekly), "Keep between 0 and 365 weekly backups.");
        }

        if (!string.IsNullOrEmpty(config.BackupAgeRecipient) && !AgeRecipient().IsMatch(config.BackupAgeRecipient))
        {
            Fail(nameof(SetupConfig.BackupAgeRecipient), "An age public key starts with age1 and is 62 characters long.");
        }

        return errors;
    }

    [GeneratedRegex(@"^(?=.{1,253}$)[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$")]
    private static partial Regex Hostname();

    [GeneratedRegex("^[A-Za-z0-9_-]{1,256}$")]
    private static partial Regex Token();

    [GeneratedRegex(@"^/[A-Za-z0-9._/-]*$")]
    private static partial Regex AbsolutePath();

    // Host paths may be Windows ones (D:\Backups) and hold spaces: anything but what .env would misread.
    [GeneratedRegex(@"^[^$#""'`\r\n]+$")]
    private static partial Regex HostPath();

    [GeneratedRegex("^([01][0-9]|2[0-3]):[0-5][0-9]$")]
    private static partial Regex TimeOfDay();

    [GeneratedRegex(@"^(UTC|[A-Za-z]+(/[A-Za-z0-9_+-]+){1,2})$")]
    private static partial Regex TimeZoneId();

    [GeneratedRegex("^age1[02-9ac-hj-np-z]{58}$")]
    private static partial Regex AgeRecipient();
}
