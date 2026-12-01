namespace Sentium.Setup.Configuration;

/// <summary>
/// Everything the wizard asks. Secrets are not part of it: they are generated, never typed.
/// </summary>
/// <param name="Hostnames">Comma-separated names devices reach Sentium by.</param>
/// <param name="BackupDestination">A host path; <see langword="null"/> keeps the default <c>./backups</c>.</param>
/// <param name="BackupAgeRecipient">An <c>age1…</c> public key; <see langword="null"/> writes unencrypted archives.</param>
/// <param name="LibraryDirectory">A host path for the offline library's books; <see langword="null"/> uses a Docker volume.</param>
internal sealed record SetupConfig(
    string Hostnames,
    int HttpPort,
    int HttpsPort,
    string ChatModel,
    bool UseGpu,
    string? HuggingFaceToken,
    bool SpeechEnabled,
    string SandboxJobsDirectory,
    bool McpEnabled,
    bool LibraryEnabled,
    string? LibraryDirectory,
    string? BackupDestination,
    string BackupTime,
    string BackupTimeZone,
    int BackupKeepDaily,
    int BackupKeepWeekly,
    string? BackupAgeRecipient);
