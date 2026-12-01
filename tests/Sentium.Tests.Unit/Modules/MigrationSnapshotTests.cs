using Microsoft.EntityFrameworkCore;
using Sentium.Aurora.Data;
using Sentium.Codex.Data;
using Sentium.Identity.Data;
using Sentium.Locus.Data;
using Sentium.Mcp.Data;
using Sentium.Memoria.Data;
using Sentium.Orbis.Data;
using Sentium.Nuntius.Data;
using Sentium.Praxis.Data;
using Sentium.Probatio.Data;
using Sentium.Registry.Data;
using Sentium.Sentinel.Data;
using Sentium.Tempus.Data;
using Sentium.Vigil.Data;
using Xunit;

namespace Sentium.Tests.Unit.Modules;

/// <summary>
/// Every module's EF model must match its latest migration snapshot, so a mapping change that forgot
/// <c>dotnet ef migrations add</c> fails here instead of at startup. Uses the same design-time factories
/// as the EF tooling; no database connection is opened.
/// </summary>
public sealed class MigrationSnapshotTests
{
    private static readonly Dictionary<string, Func<DbContext>> Contexts = new()
    {
        ["Identity"] = () => new IdentityDbContextFactory().CreateDbContext([]),
        ["Registry"] = () => new RegistryDbContextFactory().CreateDbContext([]),
        ["Nuntius"] = () => new NuntiusDbContextFactory().CreateDbContext([]),
        ["Aurora"] = () => new AuroraDbContextFactory().CreateDbContext([]),
        ["Sentinel"] = () => new SentinelDbContextFactory().CreateDbContext([]),
        ["Codex"] = () => new CodexDbContextFactory().CreateDbContext([]),
        ["Locus"] = () => new LocusDbContextFactory().CreateDbContext([]),
        ["Tempus"] = () => new TempusDbContextFactory().CreateDbContext([]),
        ["Memoria"] = () => new MemoriaDbContextFactory().CreateDbContext([]),
        ["Orbis"] = () => new OrbisDbContextFactory().CreateDbContext([]),
        ["Praxis"] = () => new PraxisDbContextFactory().CreateDbContext([]),
        ["Mcp"] = () => new McpDbContextFactory().CreateDbContext([]),
        ["Probatio"] = () => new ProbatioDbContextFactory().CreateDbContext([]),
        ["Vigil"] = () => new VigilDbContextFactory().CreateDbContext([]),
    };

    public static TheoryData<string> ModuleNames() => [.. Contexts.Keys];

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Model_HasNoChangesMissingAMigration(string module)
    {
        using var db = Contexts[module]();

        Assert.False(db.Database.HasPendingModelChanges(), $"the {module} model changed without a migration; run `dotnet ef migrations add <Name> " +
            $"--project src/modules/Sentium.{module} --startup-project src/hosts/Sentium.Web " +
            $"--context {module}DbContext --output-dir Data/Migrations`");
    }
}
