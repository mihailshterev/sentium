import type { SetupConfig, SetupContext, SetupField, SetupProgress } from "./types";

const BASE = "/api/setup";

export class SetupApiError extends Error {
  readonly status: number;
  readonly errors: Partial<Record<SetupField, string[]>>;

  constructor(status: number, message: string, errors: Partial<Record<SetupField, string[]>> = {}) {
    super(message);
    this.name = "SetupApiError";
    this.status = status;
    this.errors = errors;
  }
}

/** The server names fields after the C# record (`BackupTime`); the wizard after the JSON (`backupTime`). */
const toField = (name: string) => (name.charAt(0).toLowerCase() + name.slice(1)) as SetupField;

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(BASE + path, {
    credentials: "same-origin",
    ...init,
    headers: init?.body ? { "Content-Type": "application/json" } : undefined,
  });

  if (!response.ok) {
    const body = (await response.json().catch(() => ({}))) as { detail?: string; title?: string; errors?: Record<string, string[]> };
    const errors = Object.fromEntries(Object.entries(body.errors ?? {}).map(([key, value]) => [toField(key), value]));
    throw new SetupApiError(response.status, body.detail ?? body.title ?? `HTTP ${response.status}`, errors);
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T);
}

/** Trades the one-time token from the installer's URL for the session cookie. */
export const startSession = (token: string) =>
  request<void>("/session", { method: "POST", body: JSON.stringify({ token }) });

export const fetchContext = () => request<SetupContext>("/context");

export const applyConfig = (config: SetupConfig) =>
  request<{ id: string }>("/apply", { method: "POST", body: JSON.stringify(config) });

export const fetchProgress = () => request<SetupProgress>("/progress");

export const finishSetup = () => request<void>("/finish", { method: "POST" });

export const ROOT_CA_URL = `${BASE}/root-ca`;
