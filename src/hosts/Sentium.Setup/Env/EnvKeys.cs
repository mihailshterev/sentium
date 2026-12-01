namespace Sentium.Setup.Env;

/// <summary>
/// The <c>.env</c> variables the wizard writes; the names <c>docker-compose.yml</c> and <c>.env.example</c> use.
/// </summary>
internal static class EnvKeys
{
    public const string Hostname = "SENTIUM_HOSTNAME";
    public const string HttpPort = "HTTP_PORT";
    public const string HttpsPort = "HTTPS_PORT";
    public const string Model = "SENTIUM_MODEL";
    public const string HuggingFaceToken = "HF_TOKEN";
    public const string SandboxJobsDirectory = "SANDBOX_JOBS_DIR";
    public const string McpEnabled = "SANDBOX_MCP_ENABLED";
    public const string LibraryDirectory = "ORBIS_LIBRARY_DIR";
    public const string BackupDestination = "BACKUP_DESTINATION";
    public const string BackupTime = "BACKUP_TIME";
    public const string BackupTimeZone = "BACKUP_TIMEZONE";
    public const string BackupKeepDaily = "BACKUP_KEEP_DAILY";
    public const string BackupKeepWeekly = "BACKUP_KEEP_WEEKLY";
    public const string BackupAgeRecipient = "BACKUP_AGE_RECIPIENT";

    /// <summary>
    /// Compose reads these two from <c>.env</c> itself, so a plain <c>docker compose up</c> later keeps the overlays
    /// the wizard chose.
    /// </summary>
    public const string ComposeFile = "COMPOSE_FILE";

    public const string ComposePathSeparator = "COMPOSE_PATH_SEPARATOR";
}
