import { describe, expect, it } from "vitest";
import type { HostFacts, SetupConfig } from "../api/types";
import { blocksInstall, hostChecks, servicePhase } from "./checks";
import { initialState, stepOfField, wizardReducer } from "./wizard";

const ANSWERS: SetupConfig = {
  hostnames: "sentium.home.arpa",
  httpPort: 80,
  httpsPort: 443,
  chatModel: "gemma-4-e4b",
  useGpu: false,
  huggingFaceToken: null,
  speechEnabled: true,
  sandboxJobsDirectory: "/tmp/sentium-sandbox",
  mcpEnabled: false,
  libraryEnabled: false,
  libraryDirectory: null,
  backupDestination: null,
  backupTime: "03:00",
  backupTimeZone: "UTC",
  backupKeepDaily: 7,
  backupKeepWeekly: 4,
  backupAgeRecipient: null,
};

describe("wizard reducer", () => {
  it("only moves on when the step's answers are valid", () => {
    const atNetwork = { ...initialState(ANSWERS), step: "network" as const };
    const broken = wizardReducer(atNetwork, { type: "update", patch: { httpsPort: 80 } });

    const blocked = wizardReducer(broken, { type: "next" });
    expect(blocked.step).toBe("network");
    expect(blocked.errors.httpsPort).toMatch(/different port/);

    const fixed = wizardReducer(blocked, { type: "update", patch: { httpsPort: 8443 } });
    expect(fixed.errors.httpsPort).toBeUndefined();
    expect(wizardReducer(fixed, { type: "next" }).step).toBe("ai");
  });

  it("never walks past review on its own", () => {
    const atReview = { ...initialState(ANSWERS), step: "review" as const };
    expect(wizardReducer(atReview, { type: "next" }).step).toBe("review");
  });

  it("sends server errors back to the step that owns the field", () => {
    const atReview = { ...initialState(ANSWERS), step: "review" as const };

    const failed = wizardReducer(atReview, {
      type: "applyFailed",
      message: "One or more validation errors occurred.",
      errors: { backupTime: ["Use a 24-hour time such as 03:00."] },
    });

    expect(failed.step).toBe("backups");
    expect(failed.errors.backupTime).toBe("Use a 24-hour time such as 03:00.");
    expect(stepOfField("useGpu")).toBe("ai");
  });

  it("stays on review for a failure that is not about a field", () => {
    const atReview = { ...initialState(ANSWERS), step: "review" as const };
    const failed = wizardReducer(atReview, { type: "applyFailed", message: "busy", errors: {} });
    expect(failed.step).toBe("review");
    expect(failed.applyError).toBe("busy");
  });
});

describe("host checks", () => {
  const facts: HostFacts = {
    os: "linux",
    dockerVersion: "29.1.0",
    composeVersion: "v2.40.0",
    cpus: 8,
    memoryBytes: 32 * 1024 ** 3,
    diskFreeBytes: 200 * 1024 ** 3,
    nvidiaGpu: false,
    busyPorts: [],
    stackRunning: false,
  };

  it("passes a capable host", () => {
    expect(blocksInstall(hostChecks(facts))).toBe(false);
  });

  it("blocks an old Docker and only warns about small machines", () => {
    const checks = hostChecks({ ...facts, dockerVersion: "20.10.7", memoryBytes: 4 * 1024 ** 3 });
    expect(checks.find((c) => c.id === "docker")?.level).toBe("fail");
    expect(checks.find((c) => c.id === "memory")?.level).toBe("warn");
    expect(blocksInstall(checks)).toBe(true);
  });

  it("reads one-shot and long-running containers", () => {
    expect(servicePhase({ service: "models-init", state: "exited", health: "", exitCode: 0 })).toBe("done");
    expect(servicePhase({ service: "models-init", state: "exited", health: "", exitCode: 1 })).toBe("failed");
    expect(servicePhase({ service: "llm", state: "running", health: "starting", exitCode: 0 })).toBe("starting");
    expect(servicePhase({ service: "caddy", state: "running", health: "", exitCode: 0 })).toBe("ready");
  });
});
