using System.Text.RegularExpressions;
using Sentium.Setup.Configuration;
using Sentium.Setup.Env;
using Sentium.Setup.Install;
using Xunit;

namespace Sentium.Tests.Unit.Hosts.Setup;

public sealed partial class SetupConfigTests
{
    private static readonly string[] Models = ["gemma-4-e4b"];

    private static SetupConfig Valid() => SetupConfigMapper.FromEnv(new Dictionary<string, string>(), "gemma-4-e4b");

    [Fact]
    public void Secrets_KeepRealValues_AndReplacePlaceholdersAndBlanks()
    {
        var existing = new Dictionary<string, string>
        {
            ["POSTGRES_PASSWORD"] = "already-initialized",
            ["LLM_API_KEY"] = "change-me-llm-api-key",
            ["STORAGE_ACCESS_KEY"] = "",
        };

        var resolved = Secrets.Resolve(existing, out var kept);

        Assert.Equal("already-initialized", resolved["POSTGRES_PASSWORD"]);
        Assert.Equal(["POSTGRES_PASSWORD"], kept);
        Assert.DoesNotContain(Secrets.PlaceholderPrefix, resolved["LLM_API_KEY"], StringComparison.Ordinal);
        Assert.Equal(44, resolved["POSTGRES_APP_PASSWORD"]!.Length);
        Assert.Matches(Hex(), resolved["STORAGE_ACCESS_KEY"]!);
        Assert.Equal(40, resolved["STORAGE_ACCESS_KEY"]!.Length);
        Assert.Equal(64, resolved["STORAGE_SECRET_KEY"]!.Length);
    }

    [Fact]
    public void ComposePlan_RoundTripsTheOverlays()
    {
        var composeFile = ComposePlan.ToComposeFile(useGpu: true, speechEnabled: false, libraryEnabled: true);

        Assert.Equal("docker-compose.yml:docker-compose.gpu.yml:docker-compose.no-speech.yml:docker-compose.orbis.yml", composeFile);
        Assert.Equal((true, false, true), ComposePlan.Parse(composeFile));
        Assert.Equal((false, true, false), ComposePlan.Parse(null));
    }

    [Fact]
    public void Mapper_RoundTripsAnswersThroughEnv()
    {
        var config = Valid() with
        {
            Hostnames = "sentium.lan, localhost",
            HttpsPort = 8443,
            UseGpu = true,
            SpeechEnabled = false,
            McpEnabled = true,
            LibraryEnabled = true,
            LibraryDirectory = "/mnt/data/orbis",
            BackupDestination = "/mnt/nas",
            BackupKeepDaily = 14,
        };

        var env = SetupConfigMapper.ToEnv(config)
            .Where(e => e.Value is not null)
            .ToDictionary(e => e.Key, e => e.Value!);

        Assert.Equal(config, SetupConfigMapper.FromEnv(env, "other-model") with { ChatModel = config.ChatModel });
    }

    [Fact]
    public void Mapper_LeavesAnEmptyBackupDestinationToTheTemplate()
    {
        Assert.Null(SetupConfigMapper.ToEnv(Valid() with { BackupDestination = " " })[EnvKeys.BackupDestination]);
    }

    [Fact]
    public void Validator_AcceptsTheDefaults()
    {
        Assert.Empty(SetupConfigValidator.Validate(Valid(), Models));
    }

    [Theory]
    [InlineData(nameof(SetupConfig.Hostnames))]
    [InlineData(nameof(SetupConfig.HttpsPort))]
    [InlineData(nameof(SetupConfig.ChatModel))]
    [InlineData(nameof(SetupConfig.BackupDestination))]
    [InlineData(nameof(SetupConfig.BackupTime))]
    [InlineData(nameof(SetupConfig.BackupAgeRecipient))]
    [InlineData(nameof(SetupConfig.SandboxJobsDirectory))]
    [InlineData(nameof(SetupConfig.LibraryDirectory))]
    public void Validator_RejectsWhatEnvWouldMisread(string field)
    {
        var config = field switch
        {
            nameof(SetupConfig.Hostnames) => Valid() with { Hostnames = "sentium home" },
            nameof(SetupConfig.HttpsPort) => Valid() with { HttpsPort = 80 },
            nameof(SetupConfig.ChatModel) => Valid() with { ChatModel = "unknown" },
            nameof(SetupConfig.BackupDestination) => Valid() with { BackupDestination = "/mnt/${HOME}" },
            nameof(SetupConfig.BackupTime) => Valid() with { BackupTime = "25:00" },
            nameof(SetupConfig.BackupAgeRecipient) => Valid() with { BackupAgeRecipient = "age1short" },
            nameof(SetupConfig.LibraryDirectory) => Valid() with { LibraryEnabled = true, LibraryDirectory = "/mnt/#library" },
            _ => Valid() with { SandboxJobsDirectory = "relative/path" },
        };

        Assert.Contains(field, SetupConfigValidator.Validate(config, Models).Keys);
    }

    [Fact]
    public void ModelCatalog_ListsPresetSectionsButNotTheSharedOne()
    {
        const string Presets = "version = 1\n[*]\nflash-attn = on\n\n[gemma-4-e4b]\nmodel = /models/a.gguf\n[qwen]\n";

        Assert.Equal(["gemma-4-e4b", "qwen"], ModelCatalog.Parse(Presets));
    }

    [Fact]
    public void ComposeServiceStatus_ParsesArraysAndJsonLines()
    {
        const string Lines = """
            {"Service":"postgres","State":"running","Health":"healthy","ExitCode":0}
            WARN something
            {"Service":"models-init","State":"exited","Health":"","ExitCode":1}
            """;
        const string Array = """[{"Service":"caddy","State":"running","Health":""}]""";

        var fromLines = ComposeServiceStatus.Parse(Lines);
        var fromArray = ComposeServiceStatus.Parse(Array);

        Assert.Equal(["models-init", "postgres"], fromLines.Select(s => s.Service));
        Assert.Equal(1, fromLines[0].ExitCode);
        Assert.Equal("healthy", fromLines[1].Health);
        Assert.Equal("caddy", Assert.Single(fromArray).Service);
        Assert.Empty(ComposeServiceStatus.Parse(null));
    }

    [GeneratedRegex("^[0-9a-f]+$")]
    private static partial Regex Hex();
}
