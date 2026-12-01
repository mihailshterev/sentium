namespace Sentium.Praxis.Contracts;

/// <summary>
/// The model-facing names of the Sentium tools - shared by the tools themselves (in Praxis and in the modules that
/// contribute their own) and the agents' curated tool sets.
/// </summary>
public static class ToolNames
{
    public const string KnowledgeBaseSearch = "knowledge_base_search";
    public const string RecallMemory = "recall_memory";
    public const string RecallLearnings = "recall_learnings";
    public const string StoreMemory = "store_memory";
    public const string UpdateMemory = "update_memory";
    public const string ForgetMemory = "forget_memory";
    public const string CaptureAgentLearning = "capture_agent_learning";
    public const string ExecuteCode = "execute_code_sandbox";
    public const string ListWorkspaces = "list_workspaces";
    public const string ListWorkspaceFiles = "list_workspace_files";
    public const string ReadWorkspaceFileContent = "read_file_content";
    public const string WriteWorkspaceFile = "write_workspace_file";
    public const string FindAssets = "find_assets";
    public const string GetAsset = "get_asset";
    public const string ListLocationContents = "list_location_contents";
    public const string GetTimelineOverview = "get_timeline_overview";
    public const string ListTimelineTasks = "list_timeline_tasks";
    public const string GetTimelineTask = "get_timeline_task";
    public const string ProposeTimelineTask = "propose_timeline_task";
    public const string ProposeTimelineEvent = "propose_timeline_event";
    public const string ProposeTaskReschedule = "propose_task_reschedule";
    public const string AddTimelineNote = "add_timeline_note";
    public const string VaultOverview = "vault_overview";
    public const string SearchVault = "vault_search";
    public const string ReadVaultNote = "vault_read_note";
    public const string VaultBacklinks = "vault_backlinks";
    public const string RelatedVaultNotes = "vault_related";
    public const string SuggestVaultLinks = "vault_suggest_links";
    public const string LibraryOverview = "library_overview";
    public const string SearchLibrary = "library_search";
    public const string ReadLibraryArticle = "library_read";
    public const string FindPlace = "library_find_place";
}
