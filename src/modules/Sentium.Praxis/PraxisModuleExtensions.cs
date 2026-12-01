using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Sentium.Aurora.Contracts;
using Sentium.Core.Constants;
using Sentium.Identity.Contracts;
using Sentium.Orbis.Contracts;
using Sentium.Infrastructure.BackgroundWork;
using Sentium.Infrastructure.Extensions;
using Sentium.Infrastructure.Inference;
using Sentium.Infrastructure.Retention;
using Sentium.Infrastructure.Security;
using Sentium.Infrastructure.Speech;
using Sentium.Praxis.Contracts;
using Sentium.Praxis.Data;
using Sentium.Praxis.Features.Agents;
using Sentium.Praxis.Features.Agents.Approvals;
using Sentium.Praxis.Features.Agents.Native;
using Sentium.Praxis.Features.Agents.Runtime;
using Sentium.Praxis.Features.Agents.ToolOverrides;
using Sentium.Praxis.Features.Assistant;
using Sentium.Praxis.Features.CodeExecution;
using Sentium.Praxis.Features.Conversations;
using Sentium.Praxis.Features.DailyBrief;
using Sentium.Praxis.Features.Files;
using Sentium.Praxis.Features.Learnings;
using Sentium.Praxis.Features.Memories;
using Sentium.Praxis.Features.Models;
using Sentium.Praxis.Features.Orchestration;
using Sentium.Praxis.Features.Registry;
using Sentium.Praxis.Features.Retention;
using Sentium.Praxis.Features.Sentinel;
using Sentium.Praxis.Features.Skills;
using Sentium.Praxis.Features.Skills.BuiltIn;
using Sentium.Praxis.Features.Speech;
using Sentium.Praxis.Features.Storage;
using Sentium.Praxis.Features.Titles;
using Sentium.Praxis.Features.Tools;
using Sentium.Praxis.Features.Tools.Inventory;
using Sentium.Praxis.Features.Tools.Timeline;
using Sentium.Praxis.Features.Tools.Library;
using Sentium.Praxis.Features.Tools.Vault;
using Sentium.Praxis.Features.Tools.Workspace;
using Sentium.Praxis.Features.Users;
using Sentium.Praxis.Features.WorkflowManagement;
using Sentium.Praxis.Features.Workflows;
using Sentium.Praxis.Features.Workflows.Squad;
using Sentium.Praxis.Features.Workspaces;

namespace Sentium.Praxis;

public static class PraxisModuleExtensions
{
    /// <summary>
    /// Named HttpClient for the agent chat models. Module-specific so it never merges configuration
    /// with the inference clients other modules register.
    /// </summary>
    internal const string LlmHttpClientName = "praxis-llm";

    /// <summary>
    /// Key of the shared base client agents run on (OpenTelemetry → inference server). Each agent adds its own function-invocation
    /// and compaction layers on top (see <see cref="AgentChatPipeline"/>). The unkeyed <see cref="IChatClient"/> is the
    /// plain pipeline for direct, non-agent calls.
    /// </summary>
    public const string AgentChatClientKey = "praxis-agents";

    public static IHostApplicationBuilder AddPraxisModule(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddModuleDbContext<PraxisDbContext>(PraxisDbContext.Schema);

        var services = builder.Services;
        var configuration = builder.Configuration;

        AddOrchestration(services, configuration);
        AddInference(services, configuration);

        services.AddSingleton<IRegistrySettingsService, RegistrySettingsService>();

        services.AddScoped<ILocalFileService, LocalFileService>();
        services.AddSingleton<IFileTextExtractor, FileTextExtractor>();
        services.AddScoped<IWorkspaceFileTextReader, WorkspaceFileTextReader>();
        services.AddSingleton<FileIngestionQueue>();
        services.AddSingleton<IFileIngestionQueue>(sp => sp.GetRequiredService<FileIngestionQueue>());
        services.AddHostedService<FileIngestionWorker>();

        services.AddScoped<IAgentLearningRepository, AgentLearningRepository>();
        services.AddScoped<ILearningSanitizationPipeline, LearningSanitizationPipeline>();
        services.AddScoped<IAgentLearningService, AgentLearningService>();
        services.AddHostedService<LearningIngestionRetryWorker>();
        services.AddRetentionSweep<UnusedLearningRetention>();

        services.AddSingleton<IBuiltInSkillCatalog, BuiltInSkillCatalog>();
        services.AddScoped<IAgentSkillRepository, AgentSkillRepository>();
        services.AddScoped<IAgentSkillService, AgentSkillService>();
        services.AddScoped<AgentSkillsProviderFactory>();
        services.AddScoped<CurrentDateContextProvider>();
        services.AddScoped<LearningsContextProvider>();
        services.AddScoped<IWorkspaceContextBuilder, WorkspaceContextBuilder>();
        services.AddScoped<WorkspaceContextProviderFactory>();

        // Registered as a retention sweep too, which expires approvals nobody decided.
        services.AddRetentionSweep<PendingApprovalStore>();
        services.AddScoped<IPendingApprovalStore>(sp => sp.GetRequiredService<PendingApprovalStore>());
        services.AddOptions<AssistantOptions>()
            .Bind(configuration.GetSection(AssistantOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<AssistantTurnRegistry>();
        services.AddSingleton<AssistantTurnQueue>();
        services.AddScoped<AssistantTurnRunner>();
        services.AddHostedService<AssistantTurnProcessor>();

        services.AddScoped<IAgentRegistry, AgentRegistry>();
        services.AddScoped<IAgentRoster, AgentRoster>();
        services.AddScoped<AgentToolProvider>();
        services.AddScoped<IAgentToolProvider>(sp => sp.GetRequiredService<AgentToolProvider>());
        services.AddScoped<IToolCatalog>(sp => sp.GetRequiredService<AgentToolProvider>());
        services.AddScoped<IAgentToolOverrideRepository, AgentToolOverrideRepository>();
        services.AddScoped<IAgentToolReferenceCleaner, AgentToolReferenceCleaner>();
        services.AddScoped<IBuiltInAgentService, BuiltInAgentService>();
        services.AddScoped<IAgentFactory, CompositeAgentFactory>();
        services.AddScoped<IEvaluationAgentBuilder, EvaluationAgentBuilder>();
        services.AddScoped<IPromptEnhancementService, PromptEnhancementService>();
        services.AddScoped<ITitleGenerator, TitleGenerator>();
        services.AddScoped<IAgentRepository, AgentRepository>();
        services.AddScoped<RunTargetNotifier>();
        services.AddScoped<IWorkspaceRepository, WorkspaceRepository>();
        services.AddScoped<IUserMemoryService, UserMemoryService>();

        services.AddTransient<IAgentTool, KnowledgeBaseSearchTool>();
        services.AddTransient<IAgentTool, CodeExecutionSandboxTool>();
        services.AddTransient<IAgentTool, StoreMemoryTool>();
        services.AddTransient<IAgentTool, RecallMemoryTool>();
        services.AddTransient<IAgentTool, UpdateMemoryTool>();
        services.AddTransient<IAgentTool, ForgetMemoryTool>();
        services.AddTransient<IAgentTool, RecallLearningsTool>();
        services.AddTransient<IAgentTool, ListWorkspacesTool>();
        services.AddTransient<IAgentTool, ListWorkspaceFilesTool>();
        services.AddTransient<IAgentTool, ReadWorkspaceFileContentTool>();
        services.AddTransient<IAgentTool, WriteWorkspaceFileTool>();
        services.AddTransient<IAgentTool, CaptureAgentLearningTool>();
        services.AddTransient<IAgentTool, FindAssetsTool>();
        services.AddTransient<IAgentTool, GetAssetTool>();
        services.AddTransient<IAgentTool, ListLocationContentsTool>();
        services.AddTransient<IAgentTool, GetTimelineOverviewTool>();
        services.AddTransient<IAgentTool, ListTimelineTasksTool>();
        services.AddTransient<IAgentTool, GetTimelineTaskTool>();
        services.AddTransient<IAgentTool, ProposeTimelineTaskTool>();
        services.AddTransient<IAgentTool, ProposeTimelineEventTool>();
        services.AddTransient<IAgentTool, ProposeTaskRescheduleTool>();
        services.AddTransient<IAgentTool, AddTimelineNoteTool>();
        services.AddTransient<IAgentTool, VaultOverviewTool>();
        services.AddTransient<IAgentTool, SearchVaultTool>();
        services.AddTransient<IAgentTool, ReadVaultNoteTool>();
        services.AddTransient<IAgentTool, VaultBacklinksTool>();
        services.AddTransient<IAgentTool, RelatedVaultNotesTool>();
        services.AddTransient<IAgentTool, SuggestVaultLinksTool>();

        // Only an installation with an offline library advertises its tools.
        if (LibraryAvailability.IsConfigured(configuration))
        {
            services.AddTransient<IAgentTool, LibraryOverviewTool>();
            services.AddTransient<IAgentTool, SearchLibraryTool>();
            services.AddTransient<IAgentTool, ReadLibraryArticleTool>();
            services.AddTransient<IAgentTool, FindPlaceTool>();
            services.AddTransient<IToolResourceGate, LibraryToolGate>();
        }

        services.AddScoped<IConversationRepository, ConversationRepository>();
        services.AddScoped<ConversationChatHistoryProvider>();
        services.AddScoped<HistorySummaryContextProvider>();
        services.AddScoped<HistorySummaryGenerator>();
        services.AddScoped<HistorySummarizer>();
        services.AddSingleton<HistorySummaryQueue>();
        services.AddHostedService<HistorySummaryWorker>();
        services.AddScoped<IWorkflowRepository, WorkflowRepository>();
        services.AddScoped<IWorkflowRunRepository, WorkflowRunRepository>();

        services.AddSingleton<SentinelFunctionMiddleware>();
        services.AddSingleton<IPdpContextAccessor, PdpContextAccessor>();
        services.AddSingleton<IUserRemovalObserver, PraxisUserDataRemover>();

        AddCodeExecution(services, configuration);
        AddSpeech(services, configuration);

        services.AddScoped<IDailyBriefSource, WorkflowRunsBriefSource>();

        return builder;
    }

    public static async Task InitializePraxisModuleAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        await app.Services.MigrateModuleDbContextAsync<PraxisDbContext>();
    }

    private static void AddOrchestration(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StreamingOptions>()
            .Bind(configuration.GetSection(StreamingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IWorkflowExecutionRegistry, WorkflowExecutionRegistry>();
        services.AddSingleton<WorkflowRunQueue>();
        services.AddSingleton<IWorkflowRunQueue>(sp => sp.GetRequiredService<WorkflowRunQueue>());
        services.AddSingleton<WorkflowRunNotifier>();
        services.AddSingleton<ScheduledRunGate>();
        services.AddSingleton<IUnattendedRunLauncher, UnattendedRunLauncher>();
        services.AddSingleton<IBackgroundActivitySource, WorkflowRunActivitySource>();
        services.AddHostedService<WorkflowRunProcessor>();

        services.AddSingleton<StreamRelay>();
        services.AddSingleton<IStreamRelay>(sp => sp.GetRequiredService<StreamRelay>());
        services.AddSingleton<IAgentStreamPublisher>(sp => sp.GetRequiredService<StreamRelay>());
        services.AddHostedService(sp => sp.GetRequiredService<StreamRelay>());

        services.AddTransient<IAgentService, AgentService>();
        services.AddTransient<IConversationService, ConversationService>();
        services.AddTransient<IWorkflowService, WorkflowService>();
        services.AddTransient<IWorkspaceService, WorkspaceService>();
        services.AddTransient<IOrchestrator, WorkflowOrchestrator>();
        services.AddTransient<SquadWorkflowRunner>();
        services.AddTransient<IAgentWorkflow, DynamicDiscoveryWorkflow>();
        services.AddTransient<IAgentWorkflow, DynamicCustomWorkflow>();

        RegisterAgent<GeneralAssistant>(services, AgentRole.GeneralAssistant);
        RegisterAgent<OrchestratorAgent>(services, AgentRole.Orchestrator);
        RegisterAgent<SummaryAgent>(services, AgentRole.Summarizer);
        RegisterAgent<ValidationAgent>(services, AgentRole.Validator);
        RegisterAgent<ResearchAnalyst>(services, AgentRole.ResearchAnalyst);
        RegisterAgent<SoftwareEngineer>(services, AgentRole.SoftwareEngineer);
        RegisterAgent<TimelinePlanner>(services, AgentRole.TimelinePlanner);
    }

    private static void RegisterAgent<T>(IServiceCollection services, string name) where T : class, IAgent
    {
        services.AddKeyedTransient<IAgent, T>(name);
        services.AddTransient<IAgent, T>();
    }

    private static void AddInference(IServiceCollection services, IConfiguration configuration)
    {
        services.AddInferenceHttpClient(configuration, LlmHttpClientName, InferenceEndpoint.Chat)
            .AddTypedClient<IModelCatalog, LlamaRouterModelCatalog>();

        services.AddMemoryCache();
        services.AddScoped<IModelContextWindowProvider, CatalogModelContextWindowProvider>();
        services.AddScoped<IInstalledModels, CatalogInstalledModels>();

        // Direct (non-agent) calls on the default model: prompt enhancement, learning sanitization.
        services.AddChatClient(CreateDefaultModelClient)
            .UseFunctionInvocation()
            .UseOpenTelemetry(sourceName: GenAiTelemetry.SourceName(GenAiTelemetry.DirectCaller));

        // Shared agent base: telemetry records each request exactly as sent. Agents pick their model via ChatOptions.ModelId.
        services.AddKeyedChatClient(AgentChatClientKey, CreateDefaultModelClient)
            .UseOpenTelemetry(sourceName: GenAiTelemetry.SourceName(GenAiTelemetry.AgentsCaller));
    }

    private static IChatClient CreateDefaultModelClient(IServiceProvider sp)
    {
        var defaultModel = sp.GetRequiredService<IOptions<InferenceOptions>>().Value.DefaultModel;

        return sp.GetRequiredService<IInferenceClientFactory>().CreateChatClient(LlmHttpClientName, defaultModel);
    }

    /// <summary>
    /// Speech is optional: with no <c>Speech</c> endpoints configured the service reports itself unavailable and
    /// nothing below ever makes a request.
    /// </summary>
    private static void AddSpeech(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SpeechOptions>()
            .Bind(configuration.GetSection(SpeechOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The resilience pipeline is built at registration time, so its timeout is read eagerly here.
        var timeout = configuration.GetSection(SpeechOptions.SectionName).Get<SpeechOptions>()?.Timeout ?? new SpeechOptions().Timeout;

        foreach (var clientName in new[] { SpeechService.TranscriptionHttpClientName, SpeechService.SynthesisHttpClientName })
        {
            services.AddHttpClient(clientName, client => client.Timeout = timeout)
                .AddLongRunningResilienceHandler(totalTimeout: timeout, attemptTimeout: timeout, retries: 0);
        }

        services.AddSingleton<SpeechRateLimiter>();
        services.AddScoped<ISpeechService, SpeechService>();
    }

    /// <summary>
    /// Code runs in the separate Sentium.Sandbox service (it owns the Docker socket); Praxis calls it over
    /// HTTP with the internal API key and keeps the execution history.
    /// </summary>
    private static void AddCodeExecution(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SandboxArtifactOptions>(configuration.GetSection(SandboxArtifactOptions.SectionName));
        services.AddScoped<IExecutionLogRepository, EfCoreExecutionLogRepository>();
        services.AddSingleton<SandboxArtifactRemover>();
        services.AddSingleton<OrphanedArtifactSuspects>();
        services.AddRetentionSweep<RunHistoryRetention>();
        services.AddRetentionSweep<OrphanedArtifactSweep>();

        services.TryAddTransient<InternalApiKeyDelegatingHandler>();

        services.AddHttpClient<ISandboxClient, SandboxClient>(client =>
        {
            client.BaseAddress = new Uri($"https+http://{ServiceNames.Sandbox}");
            client.Timeout = Timeout.InfiniteTimeSpan;
        })
        .AddHttpMessageHandler<InternalApiKeyDelegatingHandler>()
        .AddLongRunningResilienceHandler(
            totalTimeout: TimeSpan.FromSeconds(130),
            attemptTimeout: TimeSpan.FromSeconds(120),
            retries: 0
        );
    }
}
