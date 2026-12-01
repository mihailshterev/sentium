using Microsoft.Extensions.DependencyInjection.Extensions;
using Sentium.Aurora.Contracts;
using Sentium.Identity.Contracts;
using Sentium.Infrastructure.Extensions;
using Sentium.Praxis.Contracts;
using Sentium.Registry.Contracts;
using Sentium.Tempus.Contracts;
using Sentium.Tempus.Data;
using Sentium.Tempus.Features.Agents;
using Sentium.Tempus.Features.AgentTools;
using Sentium.Tempus.Features.Calendar;
using Sentium.Tempus.Features.DailyBrief;
using Sentium.Tempus.Features.Notes;
using Sentium.Tempus.Features.Overview;
using Sentium.Tempus.Features.Proposals;
using Sentium.Tempus.Features.Reminders;
using Sentium.Tempus.Features.Series;
using Sentium.Tempus.Features.Tasks;

namespace Sentium.Tempus;

/// <summary>
/// Tempus: each user's private year timeline - Tasks and Calendar Events on days or pinned to months, repeating
/// Series, Reminders, notes, and the changes agents propose - plus the read/suggest/annotate view assistants get of
/// it (through <see cref="ITimelineAgentAccess"/>).
/// </summary>
public static class TempusModuleExtensions
{
    public static IHostApplicationBuilder AddTempusModule(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddModuleDbContext<TempusDbContext>(TempusDbContext.Schema);

        var services = builder.Services;

        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<IUserCalendarProvider, UserCalendarProvider>();
        services.AddScoped<TimelineSeriesWriter>();
        services.AddScoped<ITimelineTaskService, TimelineTaskService>();
        services.AddScoped<ITimelineOverviewService, TimelineOverviewService>();
        services.AddScoped<ITimelineNoteService, TimelineNoteService>();
        services.AddScoped<ITimelineProposalService, TimelineProposalService>();

        services.AddScoped<TimelineAgentAccessService>();
        services.AddSingleton<ITimelineAgentAccess, ScopedTimelineAgentAccess>();

        // The timeline's agent tools; Praxis offers every registered IAgentTool to its agents.
        services.AddTransient<IAgentTool, GetTimelineOverviewTool>();
        services.AddTransient<IAgentTool, ListTimelineTasksTool>();
        services.AddTransient<IAgentTool, GetTimelineTaskTool>();
        services.AddTransient<IAgentTool, ProposeTimelineTaskTool>();
        services.AddTransient<IAgentTool, ProposeTimelineEventTool>();
        services.AddTransient<IAgentTool, ProposeTaskRescheduleTool>();
        services.AddTransient<IAgentTool, AddTimelineNoteTool>();

        services.AddScoped<TimelineSeriesMaterializer>();
        services.AddScoped<TimelineReminderSweep>();
        services.AddSingleton<ISettingsChangedHandler, TimelineReminderRearmer>();
        services.AddHostedService<TimelineSeriesWorker>();
        services.AddHostedService<TimelineReminderWorker>();

        services.AddSingleton<IUserRemovalObserver, TempusUserDataRemover>();

        services.AddScoped<IDailyBriefSource, TimelineBriefSource>();

        return builder;
    }

    public static async Task InitializeTempusModuleAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        await app.Services.MigrateModuleDbContextAsync<TempusDbContext>();
    }
}
