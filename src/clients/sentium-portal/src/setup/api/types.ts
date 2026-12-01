/** Mirrors Sentium.Setup's `SetupConfig`: every answer the wizard collects. Secrets are generated, never asked. */
export interface SetupConfig {
  hostnames: string;
  httpPort: number;
  httpsPort: number;
  chatModel: string;
  useGpu: boolean;
  huggingFaceToken: string | null;
  speechEnabled: boolean;
  sandboxJobsDirectory: string;
  mcpEnabled: boolean;
  libraryEnabled: boolean;
  /** Host folder for the offline library's books; null keeps them in a Docker volume. */
  libraryDirectory: string | null;
  backupDestination: string | null;
  backupTime: string;
  backupTimeZone: string;
  backupKeepDaily: number;
  backupKeepWeekly: number;
  backupAgeRecipient: string | null;
}

export type SetupField = keyof SetupConfig;

export interface HostFacts {
  os: "linux" | "darwin" | "windows" | string;
  dockerVersion: string;
  composeVersion: string;
  cpus: number;
  memoryBytes: number;
  diskFreeBytes: number;
  nvidiaGpu: boolean;
  busyPorts: number[];
  stackRunning: boolean;
}

export interface SetupContext {
  /** A `.env` exists: its secrets are kept and its values pre-fill the answers. */
  reconfigure: boolean;
  hostFacts: HostFacts | null;
  config: SetupConfig;
  models: string[];
  keptSecrets: string[];
  installRunning: boolean;
}

export interface InstallStatus {
  id: string;
  state: "running" | "succeeded" | "failed" | string;
  exitCode: number | null;
  startedAt: string | null;
  finishedAt: string | null;
}

export interface ComposeServiceStatus {
  service: string;
  state: string;
  health: string;
  exitCode: number;
}

export interface Readiness {
  reachable: boolean;
  url: string;
  detail: string;
}

export interface SetupProgress {
  pending: boolean;
  install: InstallStatus | null;
  log: string[];
  modelsLog: string[];
  services: ComposeServiceStatus[];
  rootCaFingerprint: string | null;
  readiness: Readiness | null;
  finished: boolean;
}
