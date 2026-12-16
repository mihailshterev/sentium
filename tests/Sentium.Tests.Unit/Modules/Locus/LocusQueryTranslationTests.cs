using Microsoft.EntityFrameworkCore;
using Sentium.Infrastructure.Extensions;
using Sentium.Locus.Data;
using Sentium.Locus.Features.Assets;
using Sentium.Locus.Features.Locations;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Locus;

/// <summary>
/// Pins the SQL Npgsql generates for the search building blocks (no database needed: ToQueryString never
/// opens a connection).
/// </summary>
public sealed class LocusQueryTranslationTests : IDisposable
{
    private readonly LocusDbContext _db = CreateContext();

    private static LocusDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<LocusDbContext>();
        options.UseModuleNpgsql(ModuleDbContextExtensions.DesignTimeConnectionString, LocusDbContext.Schema);
        return new LocusDbContext(options.Options);
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public void SearchTerms_TranslateToEscapedLike()
    {
        var tree = new LocationTree([]);

        var sql = AssetSearch.ApplyTerms(_db.Assets, ["100%"], tree).ToQueryString();

        Assert.Contains("LIKE", sql, StringComparison.Ordinal);
        Assert.Contains("ESCAPE", sql, StringComparison.Ordinal);
        Assert.Contains("\"SearchText\"", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void SearchTerms_MatchingALocation_AlsoMatchAssetsInThatSubtree()
    {
        var garage = Guid.NewGuid();
        var tree = new LocationTree([new LocationNode(garage, null, "Garage")]);

        var sql = AssetSearch.ApplyTerms(_db.Assets, ["garage"], tree).ToQueryString();

        Assert.Contains("\"LocationId\" = ANY", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TagFilter_TranslatesToArrayContainment()
    {
        const string tag = "tools";

        var sql = _db.Assets.Where(a => a.Tags.Contains(tag)).ToQueryString();

        // array containment can use the GIN index
        Assert.Contains("a.\"Tags\" @>", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Filters_CombineLocationSubtreeCategoryTagsAndSharing()
    {
        var home = Guid.NewGuid();
        var garage = Guid.NewGuid();
        var tree = new LocationTree([new LocationNode(home, null, "Home"), new LocationNode(garage, home, "Garage")]);
        var filters = new AssetSearchQuery { LocationId = home, Category = "Tools", Tags = ["DIY"], AgentAccessible = true };

        var sql = AssetSearch.ApplySort(AssetSearch.ApplyFilters(_db.Assets, filters, tree), AssetSort.Name).ToQueryString();

        Assert.Contains("\"LocationId\" = ANY", sql, StringComparison.Ordinal);
        Assert.Contains("\"Category\" =", sql, StringComparison.Ordinal);
        Assert.Contains("\"Tags\" @>", sql, StringComparison.Ordinal);
        Assert.Contains("\"IsAgentAccessible\"", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY a.\"DisplayName\"", sql, StringComparison.Ordinal);
    }
}
