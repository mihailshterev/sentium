using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sentium.Aurora.Contracts;
using Sentium.Infrastructure.Extensions;
using Sentium.Orbis.Common;
using Sentium.Orbis.Contracts;
using Sentium.Orbis.Data;
using Sentium.Orbis.Features.Agents;
using Sentium.Orbis.Features.AgentTools;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Brief;
using Sentium.Orbis.Features.Catalog;
using Sentium.Orbis.Features.Downloads;
using Sentium.Orbis.Features.Indexing;
using Sentium.Orbis.Features.Kiwix;
using Sentium.Orbis.Features.Maintenance;
using Sentium.Orbis.Features.Maps;
using Sentium.Orbis.Features.Search;
using Sentium.Praxis.Contracts;
using Sentium.Registry.Contracts;

namespace Sentium.Orbis;

/// <summary>
/// Orbis: the household's offline library of world knowledge - Kiwix ZIM archives (Wikipedia, Stack Exchange,
/// Gutenberg, …) served by an internal kiwix-serve, searchable and readable by people through the portal and by
/// assistants through <see cref="ILibraryAgentAccess"/>, with no internet needed once the books are on disk.
/// </summary>
public static class OrbisModuleExtensions
{
    public static IHostApplicationBuilder AddOrbisModule(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddModuleDbContext<OrbisDbContext>(OrbisDbContext.Schema, npgsql => npgsql.UseVector());

        var services = builder.Services;
        var section = builder.Configuration.GetSection(OrbisOptions.SectionName);
        services.AddOptions<OrbisOptions>().Bind(section);
        var options = section.Get<OrbisOptions>() ?? new OrbisOptions();

        services.TryAddSingleton(TimeProvider.System);

        AddKiwixClients(services, options);
        AddInternetClients(services);

        services.AddSingleton<LibraryEvents>();
        services.AddSingleton<LibraryNotifier>();
        services.AddScoped<LibrarySettingsReader>();
        services.AddScoped<LibraryGate>();
        services.AddSingleton<ISettingsChangedHandler, LibrarySettingsChangedHandler>();

        services.AddSingleton<LibraryManifestWriter>();
        services.AddSingleton<LibraryScanLock>();
        services.AddScoped<LibraryScanner>();
        services.AddScoped<LibraryCatalog>();
        services.AddSingleton<LibraryScanSignal>();
        services.AddHostedService<LibraryScanWorker>();
        services.AddScoped<LibraryPruner>();
        services.AddScoped<BookRemover>();

        services.AddScoped<CatalogRefresher>();
        services.AddScoped<CatalogQueryService>();

        services.AddSingleton<DownloadSignal>();
        services.AddSingleton<DownloadCancellations>();
        services.AddScoped<DownloadService>();
        services.AddScoped<DownloadRunner>();
        services.AddHostedService<DownloadWorker>();

        services.AddScoped<BookIntegrityChecker>();
        services.AddScoped<UpdateChecker>();
        services.AddHostedService<LibraryMaintenanceWorker>();

        services.AddScoped<IntroSemanticSearch>();
        services.AddScoped<LibrarySearchService>();

        services.AddSingleton<IntroIndexSignal>();
        services.AddScoped<IntroIndexer>();
        services.AddHostedService<IntroIndexWorker>();
        services.AddScoped<ArticleReader>();
        services.AddSingleton<ILibraryAgentAccess, LibraryAgentAccess>();

        if (options.IsConfigured)
        {
            services.AddHealthChecks().AddCheck<LibraryHealthCheck>(
                LibraryHealthCheck.Name,
                failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Degraded,
                tags: [LibraryAvailability.HealthCheckTag]);
        }

        // Only an installation with an offline library advertises its brief section and agent tools; the gate withdraws
        // the tools while a Sovereign has the library switched off.
        if (options.IsConfigured)
        {
            services.AddScoped<IDailyBriefSource, LibraryBriefSource>();

            services.AddTransient<IAgentTool, LibraryOverviewTool>();
            services.AddTransient<IAgentTool, SearchLibraryTool>();
            services.AddTransient<IAgentTool, ReadLibraryArticleTool>();
            services.AddTransient<IAgentTool, FindPlaceTool>();
            services.AddTransient<IToolResourceGate, LibraryToolGate>();
        }

        services.AddScoped<MapLibrary>();
        services.AddScoped<PlaceSearch>();
        services.AddScoped<MapPlaceIndexer>();
        services.AddSingleton<MapPlaceIndexSignal>();
        services.AddHostedService<MapPlaceIndexWorker>();

        return builder;
    }

    public static async Task InitializeOrbisModuleAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        await app.Services.MigrateModuleDbContextAsync<OrbisDbContext>();
    }

    /// <summary>
    /// The only clients that reach the internet: the Kiwix catalog and the download mirrors it lists. Downloads stream
    /// for hours, so they get no overall timeout; the runner cancels a transfer that stalls instead.
    /// </summary>
    private static void AddInternetClients(IServiceCollection services)
    {
        services.AddHttpClient(CatalogRefresher.HttpClientName, client => client.Timeout = TimeSpan.FromMinutes(2));

        services.AddHttpClient(DownloadRunner.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ConnectTimeout = TimeSpan.FromSeconds(30),
                AutomaticDecompression = System.Net.DecompressionMethods.None,
            });
    }

    private static void AddKiwixClients(IServiceCollection services, OrbisOptions options)
    {
        // kiwix-serve is local, so its calls are not retried; a dead server shows as "unreachable" instead.
        services.AddHttpClient<KiwixClient>(KiwixClient.HttpClientName, client =>
        {
            if (options.KiwixEndpoint is { } endpoint)
            {
                client.BaseAddress = endpoint;
            }

            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // The reader proxy passes kiwix' redirects on to the browser instead of following them.
        services.AddHttpClient(KiwixProxyController.HttpClientName, client =>
        {
            if (options.KiwixEndpoint is { } endpoint)
            {
                client.BaseAddress = endpoint;
            }

            client.Timeout = TimeSpan.FromMinutes(5);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = System.Net.DecompressionMethods.None });
    }
}
