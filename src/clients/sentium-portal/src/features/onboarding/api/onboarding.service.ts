import { client } from "@/shared/api/client";
import { pathIn } from "@/shared/api/url";
import type { OnboardingState, OnboardingStepId, OnboardingStepOutcome } from "../types/onboarding";

const BASE = "/identity/onboarding";
const url = pathIn(BASE);

export const fetchOnboarding = (): Promise<OnboardingState> => client.get<OnboardingState>(BASE);

/** Repeating an outcome a step already has succeeds whatever the version, so retrying after a lost response is safe. */
export const completeOnboardingStep = (
  step: OnboardingStepId,
  outcome: OnboardingStepOutcome,
  version: number,
): Promise<OnboardingState> => client.post<OnboardingState>(url`/steps/${step}`, { outcome, version });

export const finishOnboarding = (version: number): Promise<OnboardingState> =>
  client.post<OnboardingState>(`${BASE}/finish`, { version });

export const restartOnboarding = (): Promise<OnboardingState> => client.post<OnboardingState>(`${BASE}/restart`, null);
