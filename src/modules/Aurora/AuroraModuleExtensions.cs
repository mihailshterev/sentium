using Microsoft.Extensions.DependencyInjection.Extensions;
using Sentium.Aurora.Contracts;
using Sentium.Aurora.Data;
using Sentium.Aurora.Features.Briefs;
using Sentium.Identity.Contracts;
using Sentium.Infrastructure.Extensions;
using Sentium.Infrastructure.Retention;

namespace Sentium.Aurora;

/// <summary>
/// Aurora: each user's Daily Brief, a short model-written summary of their day over the sections other modules
/// contribute through <see cref="IDailyBriefSource"/>. It must be registered before those modules, which consume this
/// contract. The summary uses the host's default <c>IChatClient</c>, which Praxis registers.
/// </summary>
public static class AuroraModuleExtensions
{
    public static IHostApplicationBuilder AddAuroraModule(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddModuleDbContext<AuroraDbContext>(AuroraDbContext.Schema);

        var services = builder.Services;

        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<DailyBriefSettingsReader>();
        services.AddSingleton<DailyBriefNarrator>();
        services.AddSingleton<DailyBriefQueue>();
        services.AddScoped<DailyBriefStore>();
        services.AddScoped<DailyBriefCollector>();
        services.AddScoped<DailyBriefGenerator>();
        services.AddScoped<DailyBriefService>();
        services.AddHostedService<DailyBriefWorker>();

        services.AddSingleton<IUserRemovalObserver, DailyBriefUserDataRemover>();
        services.AddRetentionSweep<DailyBriefRetention>();

        return builder;
    }

    public static async Task InitializeAuroraModuleAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        await app.Services.MigrateModuleDbContextAsync<AuroraDbContext>();
    }
}
