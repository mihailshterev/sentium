import { describe, expect, it } from "vitest";
import type { OnboardingState, OnboardingStepId, OnboardingStepStatus } from "../types/onboarding";
import {
  nextAfter,
  previousStep,
  progress,
  reachableSteps,
  resolveStep,
  skippedSetupSteps,
  transitionDirection,
} from "./onboarding-machine";

const SOVEREIGN: OnboardingStepId[] = ["account", "profile", "household", "ai", "devices", "tour"];

function sovereign(statuses: OnboardingStepStatus[], isComplete = false): OnboardingState {
  const steps = SOVEREIGN.map((id, i) => ({ id, status: statuses[i] ?? "Pending", isRequired: id === "account" }));
  return {
    flow: "Sovereign",
    steps,
    currentStep: steps.find((s) => s.status === "Current")?.id ?? null,
    isComplete,
    version: 7,
  };
}

const atHousehold = sovereign(["Completed", "Completed", "Current"]);
const complete = sovereign(["Completed", "Completed", "Skipped", "Completed", "Skipped", "Completed"], true);

describe("onboarding machine", () => {
  it("lets the user open finished steps and the current one, never the account step", () => {
    expect(reachableSteps(atHousehold)).toEqual(["profile", "household"]);
  });

  it("shows a reachable requested step and sends anything else to the current step", () => {
    expect(resolveStep(atHousehold, "profile")).toBe("profile");
    expect(resolveStep(atHousehold, "devices")).toBe("household");
    expect(resolveStep(atHousehold, "account")).toBe("household");
    expect(resolveStep(atHousehold, undefined)).toBe("household");
    expect(resolveStep(atHousehold, "nonsense")).toBe("household");
  });

  it("has nothing to show for a complete flow unless a finished step is asked for", () => {
    expect(resolveStep(complete, undefined)).toBeNull();
    expect(resolveStep(complete, "household")).toBe("household");
  });

  it("goes back one visible step at a time and not past the first", () => {
    expect(previousStep(atHousehold, "household")).toBe("profile");
    expect(previousStep(atHousehold, "profile")).toBeNull();
  });

  it("continues at the server's current step, or nowhere once complete", () => {
    expect(nextAfter(atHousehold)).toBe("household");
    expect(nextAfter(complete)).toBeNull();
  });

  it("counts finished visible steps", () => {
    expect(progress(atHousehold)).toBeCloseTo(1 / 5);
    expect(progress(complete)).toBe(1);
  });

  it("animates backwards only when moving to an earlier step", () => {
    expect(transitionDirection(atHousehold, "household", "profile")).toBe("back");
    expect(transitionDirection(atHousehold, "profile", "household")).toBe("forward");
    expect(transitionDirection(atHousehold, null, "profile")).toBe("forward");
  });

  it("reminds a Sovereign of skipped setup steps but not of the tour", () => {
    expect(skippedSetupSteps(complete)).toEqual(["household", "devices"]);
    expect(skippedSetupSteps({ ...complete, flow: "Member" })).toEqual([]);
    expect(skippedSetupSteps(undefined)).toEqual([]);
  });
});
