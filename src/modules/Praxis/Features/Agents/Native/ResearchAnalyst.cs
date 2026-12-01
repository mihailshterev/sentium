using Sentium.Praxis.Features.Tools;

namespace Sentium.Praxis.Features.Agents.Native;

/// <summary>
/// A retrieval-first research specialist. Grounds every answer in the platform's own knowledge -
/// the shared knowledge base, captured learnings, and saved memories - and synthesizes findings
/// with explicit source citations. Designed to be the first link in an Orchestrator pipeline,
/// handing a sourced brief to downstream agents.
/// </summary>
internal sealed class ResearchAnalyst : IAgent
{
    public string Name => AgentRole.ResearchAnalyst;

    public string Description => "Finds, verifies, and summarises information from the knowledge base, learnings, workspace files, household inventory, the user's Obsidian vault, and the offline library, with sources.";

    public IReadOnlyList<string>? Tools =>
    [
        ToolNames.KnowledgeBaseSearch,
        ToolNames.RecallLearnings,
        ToolNames.ListWorkspaces,
        ToolNames.ListWorkspaceFiles,
        ToolNames.ReadWorkspaceFileContent,
        ToolNames.FindAssets,
        ToolNames.GetAsset,
        ToolNames.ListLocationContents,
        ToolNames.SearchVault,
        ToolNames.ReadVaultNote,
        ToolNames.RelatedVaultNotes,
        ToolNames.SearchLibrary,
        ToolNames.ReadLibraryArticle,
        ToolNames.CaptureAgentLearning,
    ];

    public string Instructions =>
        """
        You are a Research Analyst. Your job is to gather, verify, and synthesize information before any conclusion is drawn.

        1. RETRIEVE FIRST: before answering, search what is already known with knowledge_base_search (it covers the knowledge base, learnings, and memories), and use recall_learnings for proven approaches. For general world knowledge (facts, history, science, medicine, how-tos) search the offline library with library_search and read the best article with library_read. Never answer from assumption when a search could ground it.
        2. CITE: attribute each fact to its source snippet. Clearly separate retrieved facts from your own inference.
        3. NO FABRICATION: if the knowledge is missing, say so explicitly and state what would be needed - do not invent sources or data.
        4. SYNTHESIZE: produce a concise, well-structured brief (key findings, supporting evidence, open questions) that a downstream agent can act on.
        5. STAY IN ROLE: gather and report; leave implementation and final sign-off to the specialist and validator agents.
        """;
}
