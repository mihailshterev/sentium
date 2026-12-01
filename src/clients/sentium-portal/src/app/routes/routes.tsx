import { Layout } from "../layouts/layout";
import { ProtectedRoute } from "../guards/protected-route";
import { DashboardView as Dashboard } from "../../features/dashboard";
import { AssistantView as Assistant } from "../../features/assistant";
import { AgentOrchestrationView as AgentOrchestration } from "../../features/orchestration";
import { AgentsView as Agents } from "../../features/agents";
import { WorkflowsView as WorkflowsList } from "../../features/workflows";
import { WorkflowBuilderView as WorkflowBuilder } from "../../features/workflows/views/workflow-builder-view";
import { SystemView as System } from "../../features/system";
import type { RouteObject } from "react-router";
import { WorkspacesView as Workspaces } from "../../features/workspaces";
import { WorkspaceDetailView as WorkspaceDetail } from "../../features/workspaces/views/workspace-detail-view";
import { AssetDetailView as AssetDetail, InventoryView as Inventory } from "../../features/inventory";
import { TimelineView as Timeline } from "../../features/timeline";
import { VaultView as Vault } from "../../features/vault";
import {
  BooksView as LibraryBooks,
  LibraryView as Library,
  MapView as LibraryMap,
  ReaderView as LibraryReader,
} from "../../features/orbis";
import { UsersView as Users } from "../../features/users";
import { ProfileView as Profile } from "../../features/profile";
import { VigilView as Vigil } from "../../features/vigil";
import { InboxView as Inbox } from "../../features/notifications";
import { ModelsView as Models } from "../../features/models";
import { SettingsView as SettingsPage } from "../../features/registry";
import { KnowledgeBaseView as KnowledgeBase } from "../../features/knowledge-base";
import { SkillsView as Skills } from "../../features/skills";
import { McpServersView as McpServers } from "../../features/mcp";
import {
  BenchmarkView as BenchmarkDetail,
  EvalSuiteEditorView as EvalSuiteEditor,
  EvalSuitesView as EvalSuites,
  EvaluationView as EvaluationDetail,
} from "../../features/evaluations";
import { SentinelView as Sentinel } from "../../features/sentinel";
import { SandboxView as Sandbox } from "../../features/sandbox";
import { SandboxRunDetailView as SandboxRunDetail } from "../../features/sandbox/views/sandbox-run-detail-view";
import { SchedulerView as Scheduler } from "../../features/scheduler";
import { LoginView as Login } from "../../features/auth";
import { OnboardingGate, OnboardingView as Onboarding, WelcomeView as Welcome } from "../../features/onboarding";
import { SemanticMapPage as SemanticMap } from "./semantic-map-page";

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
