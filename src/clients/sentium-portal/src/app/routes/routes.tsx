import { lazy, type ComponentType } from "react";
import type { RouteObject } from "react-router";
import { Layout } from "../layouts/layout";
import { ProtectedRoute } from "../guards/protected-route";
import { DashboardView as Dashboard } from "../../features/dashboard/views/dashboard-view";
import { AssistantView as Assistant } from "../../features/assistant/views/assistant-view";
import { LoginView as Login } from "../../features/auth/views/login-view";
import { OnboardingGate } from "../../features/onboarding/components/onboarding-gate";

/**
 * A page whose code loads on its first visit. Views are imported from their own modules, never a feature's index:
 * an index that also exports hooks the shell uses would pull every view back into the first download.
 */
function page<M>(load: () => Promise<M>, pick: (module: M) => ComponentType) {
  return lazy(() => load().then((module) => ({ default: pick(module) })));
}

// Home, the assistant and sign-in stay in the first download: they are where nearly every visit starts.
const Welcome = page(() => import("../../features/onboarding/views/welcome-view"), (m) => m.WelcomeView);
const Onboarding = page(() => import("../../features/onboarding/views/onboarding-view"), (m) => m.OnboardingView);
const Profile = page(() => import("../../features/profile/views/profile-view"), (m) => m.ProfileView);
const Inbox = page(() => import("../../features/notifications/views/inbox-view"), (m) => m.InboxView);
const Vigil = page(() => import("../../features/vigil/views/vigil-view"), (m) => m.VigilView);
const Workspaces = page(() => import("../../features/workspaces/views/workspaces-view"), (m) => m.WorkspacesView);
const WorkspaceDetail = page(
  () => import("../../features/workspaces/views/workspace-detail-view"),
  (m) => m.WorkspaceDetailView,
);
const Inventory = page(() => import("../../features/inventory/views/inventory-view"), (m) => m.InventoryView);
const AssetDetail = page(() => import("../../features/inventory/views/asset-detail-view"), (m) => m.AssetDetailView);
const InventoryPrint = page(
  () => import("../../features/inventory/views/inventory-print-view"),
  (m) => m.InventoryPrintView,
);
const Timeline = page(() => import("../../features/timeline/views/timeline-view"), (m) => m.TimelineView);
const Vault = page(() => import("../../features/vault/views/vault-view"), (m) => m.VaultView);
const Library = page(() => import("../../features/orbis/views/library-view"), (m) => m.LibraryView);
const LibraryBooks = page(() => import("../../features/orbis/views/books-view"), (m) => m.BooksView);
const LibraryMap = page(() => import("../../features/orbis/views/map-view"), (m) => m.MapView);
const LibraryReader = page(() => import("../../features/orbis/views/reader-view"), (m) => m.ReaderView);
const AgentOrchestration = page(
  () => import("../../features/orchestration/views/agent-orchestration-view"),
  (m) => m.AgentOrchestrationView,
);
const Agents = page(() => import("../../features/agents/views/agents-view"), (m) => m.AgentsView);
const WorkflowsList = page(() => import("../../features/workflows/views/workflows-view"), (m) => m.WorkflowsView);
const WorkflowBuilder = page(
  () => import("../../features/workflows/views/workflow-builder-view"),
  (m) => m.WorkflowBuilderView,
);
const Models = page(() => import("../../features/models/views/models-view"), (m) => m.ModelsView);
const Users = page(() => import("../../features/users/views/users-view"), (m) => m.UsersView);
const KnowledgeBase = page(
  () => import("../../features/knowledge-base/views/knowledge-base-view"),
  (m) => m.KnowledgeBaseView,
);
const SemanticMap = page(
  () => import("../../features/semantic-map/views/semantic-map-view"),
  (m) => m.SemanticMapView,
);
const Scheduler = page(() => import("../../features/scheduler/views/scheduler-view"), (m) => m.SchedulerView);
const Skills = page(() => import("../../features/skills/views/skills-view"), (m) => m.SkillsView);
const McpServers = page(() => import("../../features/mcp/views/mcp-servers-view"), (m) => m.McpServersView);
const EvalSuites = page(() => import("../../features/evaluations/views/eval-suites-view"), (m) => m.EvalSuitesView);
const EvalSuiteEditor = page(
  () => import("../../features/evaluations/views/eval-suite-editor-view"),
  (m) => m.EvalSuiteEditorView,
);
const BenchmarkDetail = page(() => import("../../features/evaluations/views/benchmark-view"), (m) => m.BenchmarkView);
const EvaluationDetail = page(
  () => import("../../features/evaluations/views/evaluation-view"),
  (m) => m.EvaluationView,
);
const Sentinel = page(() => import("../../features/sentinel/views/sentinel-view"), (m) => m.SentinelView);
const Sandbox = page(() => import("../../features/sandbox/views/sandbox-view"), (m) => m.SandboxView);
const SandboxRunDetail = page(
  () => import("../../features/sandbox/views/sandbox-run-detail-view"),
  (m) => m.SandboxRunDetailView,
);
const System = page(() => import("../../features/system/views/system-view"), (m) => m.SystemView);
const SettingsPage = page(() => import("../../features/registry/views/settings-view"), (m) => m.SettingsView);

export const routes: RouteObject[] = [
  { path: "/login", element: <Login /> },
  { path: "/welcome", element: <Welcome /> },
  {
    path: "/onboarding/:step?",
    element: (
      <ProtectedRoute>
        <Onboarding />
      </ProtectedRoute>
    ),
  },
  // Printable inventory: outside the app shell, so the page prints without sidebar or background.
  {
    path: "/inventory/print",
    element: (
      <ProtectedRoute>
        <InventoryPrint />
      </ProtectedRoute>
    ),
  },
  {
    path: "/",
    element: (
      <ProtectedRoute>
        <OnboardingGate>
          <Layout />
        </OnboardingGate>
      </ProtectedRoute>
    ),
    children: [
      { index: true, element: <Dashboard /> },
      { path: "profile", element: <Profile /> },
      { path: "inbox", element: <Inbox /> },
      { path: "vigil", element: <Vigil /> },
      { path: "workspaces", element: <Workspaces /> },
      { path: "workspaces/:workspaceId", element: <WorkspaceDetail /> },
      { path: "inventory", element: <Inventory /> },
      { path: "inventory/assets/:assetId", element: <AssetDetail /> },
      { path: "timeline", element: <Timeline /> },
      { path: "vault", element: <Vault /> },
      { path: "orbis", element: <Library /> },
      { path: "orbis/books", element: <LibraryBooks /> },
      { path: "map", element: <LibraryMap /> },
      { path: "orbis/read/:book", element: <LibraryReader /> },
      { path: "orbis/read/:book/*", element: <LibraryReader /> },
      { path: "assistant", element: <Assistant /> },
      { path: "assistant/:conversationId", element: <Assistant /> },
      { path: "orchestration", element: <AgentOrchestration /> },
      { path: "orchestration/runs/:runId", element: <AgentOrchestration /> },
      { path: "agents", element: <Agents /> },
      { path: "workflows", element: <WorkflowsList /> },
      { path: "workflows/new", element: <WorkflowBuilder /> },
      { path: "workflows/:workflowId", element: <WorkflowBuilder /> },
      { path: "models", element: <Models /> },
      { path: "users", element: <Users /> },
      { path: "knowledge-base", element: <KnowledgeBase /> },
      { path: "semantic-map", element: <SemanticMap /> },
      { path: "scheduler", element: <Scheduler /> },
      { path: "skills", element: <Skills /> },
      { path: "mcp", element: <McpServers /> },
      { path: "evaluations", element: <EvalSuites /> },
      { path: "evaluations/suites/:suiteId", element: <EvalSuiteEditor /> },
      { path: "evaluations/benchmarks/:benchmarkId", element: <BenchmarkDetail /> },
      { path: "evaluations/:evaluationId", element: <EvaluationDetail /> },
      { path: "sentinel", element: <Sentinel /> },
      { path: "sandbox", element: <Sandbox /> },
      { path: "sandbox/:jobId", element: <SandboxRunDetail /> },
      { path: "system", element: <System /> },
      { path: "settings/:section?", element: <SettingsPage /> },
    ],
  },
];
