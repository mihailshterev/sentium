using System.Text.RegularExpressions;
using Xunit;

namespace Sentium.Tests.Unit.Deployment;

/// <summary>
/// The Aspire AppHost (development) and the Compose files (installations) declare the same container images by hand.
/// These checks fail when an image is bumped on one side only, so development never runs other bits than an install.
/// </summary>
public sealed partial class ImagePinTests
{
    private const string AppHostConfigFolder = "src/aspire/Sentium.AppHost/Config";
    private const string BackupDockerfile = "src/hosts/Sentium.Backup/Dockerfile";

    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public void EveryAppHostDigest_IsTheOneTheComposeFilesUse()
    {
        var composeDigests = ComposeFiles().SelectMany(f => DigestPattern().Matches(File.ReadAllText(f)).Select(m => m.Groups["digest"].Value)).ToHashSet();

        var appHostDigests = Directory.EnumerateFiles(Path.Combine(RepoRoot, AppHostConfigFolder), "*.cs")
            .SelectMany(f => ConstDigestPattern().Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Digest: m.Groups["digest"].Value)))
            .ToList();

        Assert.NotEmpty(appHostDigests);
        Assert.All(appHostDigests, pin => Assert.True(
            composeDigests.Contains(pin.Digest),
            $"{pin.File} pins sha256:{pin.Digest}, which no docker-compose*.yml uses: update both together."));
    }

    [Fact]
    public void BackupImage_IsBuiltFromTheDatabaseServersImage()
    {
        var compose = File.ReadAllText(Path.Combine(RepoRoot, "docker-compose.yml"));
        var postgres = PostgresImagePattern().Match(compose);
        Assert.True(postgres.Success, "docker-compose.yml should pin the pgvector image by digest.");

        Assert.Contains($"FROM {postgres.Value} AS final", File.ReadAllText(Path.Combine(RepoRoot, BackupDockerfile)), StringComparison.Ordinal);
    }

    private static IEnumerable<string> ComposeFiles() => Directory.EnumerateFiles(RepoRoot, "docker-compose*.yml");

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Sentium.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Sentium.slnx not found above the test binaries.");
    }

    [GeneratedRegex(@"@sha256:(?<digest>[0-9a-f]{64})")]
    private static partial Regex DigestPattern();

    [GeneratedRegex(@"Digest\s*=\s*""(?<digest>[0-9a-f]{64})""")]
    private static partial Regex ConstDigestPattern();

    [GeneratedRegex(@"pgvector/pgvector:[\w.-]+@sha256:[0-9a-f]{64}")]
    private static partial Regex PostgresImagePattern();
}
