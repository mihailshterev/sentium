import type { OnboardingState, OnboardingStep, OnboardingStepId } from "../types/onboarding";

/**
 * Where the welcome flow is, derived from the server's state and the URL. The server owns progress, the URL owns
 * which step is on screen; everything here is a pure function of the two, so a reload, a second tab or another
 * device always lands somewhere consistent.
 */

export type TransitionDirection = "forward" | "back";

const isFinished = (step: OnboardingStep) => step.status === "Completed" || step.status === "Skipped";

/** Steps a user may open: finished ones and the current one. The account step is done by registering, never shown. */
export function reachableSteps(state: OnboardingState): OnboardingStepId[] {
  return state.steps
    .filter((step) => step.id !== "account" && (isFinished(step) || step.status === "Current"))
    .map((step) => step.id);
}

/** The steps shown in the stepper (all but the account step). */
export function visibleSteps(state: OnboardingState): OnboardingStep[] {
  return state.steps.filter((step) => step.id !== "account");
}

/**
 * The step to show for the URL's `requested` step: itself when reachable, otherwise the current step. `null` means
 * there is nothing to show (the flow is complete and no finished step was asked for), so the caller goes home.
 */
export function resolveStep(state: OnboardingState, requested: string | undefined): OnboardingStepId | null {
  const reachable = reachableSteps(state);
  const match = reachable.find((id) => id === requested);
  if (match) {
    return match;
  }

  return state.currentStep && state.currentStep !== "account" ? state.currentStep : null;
}

export function previousStep(state: OnboardingState, step: OnboardingStepId): OnboardingStepId | null {
  const steps = visibleSteps(state);
  const index = steps.findIndex((s) => s.id === step);
  return index > 0 ? steps[index - 1].id : null;
}

/**
 * Where to go once `step` is finished: the server's current step, or - when revisiting a finished step of an
 * unfinished flow - still the current step, so revisiting never skips anything. `null` = the flow is complete.
 */
export function nextAfter(state: OnboardingState): OnboardingStepId | null {
  return state.isComplete ? null : state.currentStep;
}

/** Share of visible steps finished, 0..1. */
export function progress(state: OnboardingState): number {
  const steps = visibleSteps(state);
  return steps.length === 0 ? 1 : steps.filter(isFinished).length / steps.length;
}

export function transitionDirection(
  state: OnboardingState,
  from: OnboardingStepId | null,
  to: OnboardingStepId,
): TransitionDirection {
  const ids = state.steps.map((s) => s.id);
  return from !== null && ids.indexOf(to) < ids.indexOf(from) ? "back" : "forward";
}

/** Household setup a Sovereign skipped, worth a reminder on Home. The tour is optional by nature. */
export function skippedSetupSteps(state: OnboardingState | undefined): OnboardingStepId[] {
  if (!state || state.flow !== "Sovereign") {
    return [];
  }

  return state.steps.filter((s) => s.status === "Skipped" && s.id !== "tour").map((s) => s.id);
}
