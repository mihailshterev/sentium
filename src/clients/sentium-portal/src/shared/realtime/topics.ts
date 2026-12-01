/** Mirrors the server's `RealtimeTopics`; renaming one breaks open sessions. */
export const REALTIME_TOPICS = {
  connected: "connected",
  notifications: "notifications",
  vigilStatus: "vigil.status",
  vigilIncidentOpened: "vigil.incident.opened",
  vigilIncidentResolved: "vigil.incident.resolved",
  vigilDeviceUpdated: "vigil.device.updated",
  vigilDeviceRemoved: "vigil.device.removed",
  workspaceFiles: "workspaces.files",
  workflowRuns: "workflows.runs",
  sandboxExecutions: "sandbox.executions",
  inventoryKnowledge: "inventory.knowledge",
  evaluations: "evaluations",
  schedules: "scheduler.jobs",
  sentinelAudit: "sentinel.audit",
  vault: "vault",
  library: "library",
  onboarding: "onboarding",
  dailyBrief: "daily-brief",
} as const;

export type RealtimeTopic = (typeof REALTIME_TOPICS)[keyof typeof REALTIME_TOPICS];

/**
 * How often a query that is kept live by realtime events refetches on its own while the stream is down: a fallback,
 * never the primary way it updates. See {@link useFallbackPollInterval}.
 */
export const REALTIME_FALLBACK_POLL_MS = 60_000;

/**
 * The refetch interval of the same queries while the stream is live: only a safety net for an event dropped under
 * load (a slow browser's queue drops its oldest frames).
 */
export const REALTIME_LIVE_SAFETY_POLL_MS = 5 * 60_000;
