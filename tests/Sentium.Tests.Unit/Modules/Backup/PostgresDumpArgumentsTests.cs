using Sentium.Backup.Tools;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Backup;

public sealed class PostgresDumpArgumentsTests
{
    [Fact]
    public void Dump_LeavesOutTheRegenerableLibraryIndexRowsButKeepsTheirTables()
    {
        var arguments = PostgresTools.DumpArguments("/backups/db.dump");

        Assert.Contains("--exclude-table-data=orbis.article_intros", arguments);
        Assert.Contains("--exclude-table-data=orbis.intro_index_progress", arguments);
        Assert.Contains("--exclude-table-data=orbis.map_places", arguments);
        Assert.Contains("--exclude-table-data=orbis.map_place_indexes", arguments);
        Assert.DoesNotContain(arguments, a => a.StartsWith("--exclude-table=", StringComparison.Ordinal));
        Assert.Equal(["--file", "/backups/db.dump"], arguments[^2..]);
        Assert.Equal("--format=custom", arguments[0]);
    }
}
