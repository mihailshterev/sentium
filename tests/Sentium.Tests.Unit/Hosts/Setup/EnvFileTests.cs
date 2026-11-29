using Sentium.Setup.Env;
using Xunit;

namespace Sentium.Tests.Unit.Hosts.Setup;

public sealed class EnvFileTests
{
    private const string Template = """
        # --- Secrets ---
        # The superuser password.
        POSTGRES_PASSWORD=change-me-postgres-password

        SENTIUM_HOSTNAME=sentium.home.arpa
        HTTP_PORT=80

        # Uncomment to keep backups elsewhere.
        # BACKUP_DESTINATION=/mnt/nas/sentium-backups
        HF_TOKEN=
        """;

    [Fact]
    public void Parse_ReadsActiveAssignmentsOnly_AndUnquotes()
    {
        var values = EnvFile.Parse("A=1\n# B=2\nC=\"x y\"\r\nD=a, b\nA=3\n");

        Assert.Equal("3", values["A"]);
        Assert.False(values.ContainsKey("B"));
        Assert.Equal("x y", values["C"]);
        Assert.Equal("a, b", values["D"]);
    }

    [Fact]
    public void Render_KeepsCommentsAndOrder_AndAppliesValues()
    {
        var rendered = EnvFile.Render(
            Template,
            new Dictionary<string, string>(),
            new Dictionary<string, string?> { ["SENTIUM_HOSTNAME"] = "sentium.lan, localhost", ["POSTGRES_PASSWORD"] = "secret" });

        var lines = rendered.Split('\n');
        Assert.Equal("# The superuser password.", lines[1]);
        Assert.Equal("POSTGRES_PASSWORD=secret", lines[2]);
        Assert.Contains("SENTIUM_HOSTNAME=sentium.lan, localhost", lines);
        Assert.Contains("HTTP_PORT=80", lines);
        Assert.EndsWith("\n", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_UncommentsAnOptionalVariableOnlyWhenSet()
    {
        var set = EnvFile.Render(Template, new Dictionary<string, string>(), new Dictionary<string, string?> { ["BACKUP_DESTINATION"] = "/srv/backups" });
        var unset = EnvFile.Render(Template, new Dictionary<string, string>(), new Dictionary<string, string?> { ["BACKUP_DESTINATION"] = null });

        Assert.Contains("\nBACKUP_DESTINATION=/srv/backups\n", set, StringComparison.Ordinal);
        Assert.Contains("\n# BACKUP_DESTINATION=/mnt/nas/sentium-backups\n", unset, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_KeepsExistingValues_AndVariablesTheTemplateLacks()
    {
        var existing = new Dictionary<string, string> { ["HTTP_PORT"] = "8080", ["MY_OWN"] = "kept" };

        var rendered = EnvFile.Render(Template, existing, new Dictionary<string, string?> { ["COMPOSE_FILE"] = "docker-compose.yml" });

        Assert.Contains("\nHTTP_PORT=8080\n", rendered, StringComparison.Ordinal);
        Assert.Contains("# --- Kept from the previous .env ---", rendered, StringComparison.Ordinal);
        Assert.Contains("\nMY_OWN=kept\n", rendered, StringComparison.Ordinal);
        Assert.Contains("\nCOMPOSE_FILE=docker-compose.yml\n", rendered, StringComparison.Ordinal);
    }
}
