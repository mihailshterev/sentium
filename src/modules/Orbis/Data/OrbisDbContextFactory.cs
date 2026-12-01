using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Sentium.Infrastructure.Extensions;

namespace Sentium.Orbis.Data;

internal sealed class OrbisDbContextFactory : IDesignTimeDbContextFactory<OrbisDbContext>
{
    public OrbisDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<OrbisDbContext>();

        optionsBuilder.UseModuleNpgsql(ModuleDbContextExtensions.DesignTimeConnectionString, OrbisDbContext.Schema, npgsql => npgsql.UseVector());

        return new OrbisDbContext(optionsBuilder.Options);
    }
}
