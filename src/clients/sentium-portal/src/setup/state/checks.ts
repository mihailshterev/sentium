import type { ComposeServiceStatus, HostFacts } from "../api/types";

export type CheckLevel = "pass" | "warn" | "fail";

export interface HostCheck {
  id: string;
  label: string;
  level: CheckLevel;
  detail: string;
}

const GB = 1024 ** 3;
const MIN_DOCKER_MAJOR = 24;
const MIN_DISK_GB = 20;
const MIN_MEMORY_GB = 8;
const COMFORTABLE_MEMORY_GB = 16;
const MIN_CPUS = 4;

const major = (version: string) => Number.parseInt(version.replace(/^v/, ""), 10);
const gb = (bytes: number) => Math.round((bytes / GB) * 10) / 10;

/** What the host offers, judged against what the stack needs; a failed check blocks the install. */
export function hostChecks(facts: HostFacts): HostCheck[] {
  const dockerMajor = major(facts.dockerVersion);
  const composeMajor = major(facts.composeVersion);
  const memory = gb(facts.memoryBytes);
  const disk = gb(facts.diskFreeBytes);

  return [
    {
      id: "docker",
      label: "Docker Engine",
      level: Number.isNaN(dockerMajor) || dockerMajor < MIN_DOCKER_MAJOR ? "fail" : "pass",
      detail: `${facts.dockerVersion || "unknown"} (24 or later)`,
    },
    {
      id: "compose",
      label: "Docker Compose",
      level: Number.isNaN(composeMajor) || composeMajor < 2 ? "fail" : "pass",
      detail: `${facts.composeVersion || "unknown"} (v2)`,
    },
    {
      id: "memory",
      label: "Memory for Docker",
      level: memory < MIN_MEMORY_GB ? "warn" : "pass",
      detail:
        memory < COMFORTABLE_MEMORY_GB
          ? `${memory} GB; models run, but 16 GB is comfortable`
          : `${memory} GB`,
    },
    {
      id: "cpus",
      label: "CPU cores",
      level: facts.cpus < MIN_CPUS ? "warn" : "pass",
      detail: `${facts.cpus}`,
    },
    {
      id: "disk",
      label: "Free disk",
      level: disk < MIN_DISK_GB ? "warn" : "pass",
      detail: `${disk} GB (images, models and data take about 20 GB)`,
    },
    {
      id: "gpu",
      label: "NVIDIA GPU",
      level: "pass",
      detail: facts.nvidiaGpu ? "found: the models can run on it" : "none: the models run on the CPU (slower)",
    },
  ];
}

export const blocksInstall = (checks: HostCheck[]) => checks.some((check) => check.level === "fail");

export type ServicePhase = "waiting" | "starting" | "ready" | "done" | "failed";

/** One container's state as one word for the progress list. One-shot services (db-init, models-init) end "done". */
export function servicePhase(service: ComposeServiceStatus): ServicePhase {
  if (service.state === "exited") {
    return service.exitCode === 0 ? "done" : "failed";
  }
  if (service.state === "running") {
    if (service.health === "unhealthy") {
      return "failed";
    }
    return service.health === "starting" ? "starting" : "ready";
  }
  if (service.state === "restarting" || service.state === "dead") {
    return "failed";
  }
  return service.state === "created" ? "waiting" : "starting";
}
