using Microsoft.Extensions.DependencyInjection.Extensions;
using Sentium.Infrastructure.Extensions;
using Sentium.Locus.Contracts;
using Sentium.Locus.Data;
using Sentium.Locus.Features.Agents;
using Sentium.Locus.Features.AgentTools;
using Sentium.Locus.Features.Assets;
using Sentium.Locus.Features.Attachments;
using Sentium.Locus.Features.Export;
using Sentium.Locus.Features.Knowledge;
using Sentium.Locus.Features.Locations;
using Sentium.Praxis.Contracts;

namespace Sentium.Locus;

/// <summary>
/// Locus: the household's shared inventory of locations and assets, its attachments, and the read-only
/// view assistants get of it (through <see cref="IInventoryLookup"/> and the knowledge base).
/// </summary>
public static class LocusModuleExtensions
{
    public static IHostApplicationBuilder AddLocusModule(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddModuleDbContext<LocusDbContext>(LocusDbContext.Schema);

        var services = builder.Services;

        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<ILocationService, LocationService>();
        services.AddScoped<IAssetService, AssetService>();
        services.AddScoped<IAttachmentService, AttachmentService>();
        services.AddSingleton<IAttachmentStore, BlobAttachmentStore>();

        services.AddScoped<IInventoryExportService, InventoryExportService>();
        services.AddSingleton<IInventoryExportWriter, XlsxInventoryExportWriter>();
        services.AddSingleton<IInventoryExportWriter, CsvInventoryExportWriter>();
        services.AddSingleton<IInventoryExportWriter, JsonInventoryExportWriter>();

        services.AddSingleton<KnowledgeSyncSignal>();
        services.AddScoped<KnowledgeSyncOutbox>();
        services.AddScoped<KnowledgeSyncProcessor>();
        services.AddHostedService<KnowledgeSyncWorker>();

        services.AddScoped<InventoryLookupService>();
        services.AddSingleton<IInventoryLookup, ScopedInventoryLookup>();

        // The inventory's read-only agent tools; Praxis offers every registered IAgentTool to its agents.
        services.AddTransient<IAgentTool, FindAssetsTool>();
        services.AddTransient<IAgentTool, GetAssetTool>();
        services.AddTransient<IAgentTool, ListLocationContentsTool>();

        return builder;
    }

    public static async Task InitializeLocusModuleAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        await app.Services.MigrateModuleDbContextAsync<LocusDbContext>();
    }
}
