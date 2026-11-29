/** Mirrors the server's `OnboardingSteps`; the ids are part of the `/onboarding/:step` URLs. */
export type OnboardingStepId = "account" | "profile" | "household" | "ai" | "personal" | "devices" | "tour";

export type OnboardingFlow = "Sovereign" | "Member";

export type OnboardingStepStatus = "Pending" | "Current" | "Completed" | "Skipped";

export type OnboardingStepOutcome = "Completed" | "Skipped";

export interface OnboardingStep {
  id: OnboardingStepId;
  status: OnboardingStepStatus;
  isRequired: boolean;
}

/** `GET /identity/onboarding`. A user without a flow reads as complete with no steps. */
export interface OnboardingState {
  flow: OnboardingFlow | null;
  steps: OnboardingStep[];
  currentStep: OnboardingStepId | null;
  isComplete: boolean;
  /** Sent back with every change, so a change made from a stale view is refused (409). */
  version: number;
}
