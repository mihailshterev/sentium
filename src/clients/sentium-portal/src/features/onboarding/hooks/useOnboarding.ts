import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError } from "@/shared/api/client";
import { REALTIME_TOPICS, useRealtimeInvalidate } from "@/shared/realtime";
import { onboardingKeys, onboardingQueries } from "../api/onboarding.queries";
import { completeOnboardingStep, finishOnboarding, restartOnboarding } from "../api/onboarding.service";
import type { OnboardingState, OnboardingStepId, OnboardingStepOutcome } from "../types/onboarding";

/** The signed-in user's welcome flow, kept in step with their other tabs and devices. */
export function useOnboardingState(enabled = true) {
  useRealtimeInvalidate(REALTIME_TOPICS.onboarding, [onboardingKeys.state()]);

  return useQuery({ ...onboardingQueries.state(), enabled, retry: 1, staleTime: 30_000 });
}

interface StepChange {
  step: OnboardingStepId;
  outcome: OnboardingStepOutcome;
}

/**
 * Changes to the flow. Each is sent with the version the user saw; when another tab got there first the server
 * refuses it (409), the state is refetched and `conflict` is set, so the user sees what changed instead of a failure.
 */
export function useOnboardingActions() {
  const queryClient = useQueryClient();
  const [conflict, setConflict] = useState(false);

  const current = () => queryClient.getQueryData<OnboardingState>(onboardingKeys.state());

  const apply = (state: OnboardingState) => {
    queryClient.setQueryData(onboardingKeys.state(), state);
    setConflict(false);
  };

  const reconcile = async (error: unknown) => {
    if (error instanceof ApiError && error.isConflict) {
      setConflict(true);
      await queryClient.invalidateQueries({ queryKey: onboardingKeys.state() });
    }
  };

  const completeStep = useMutation<OnboardingState, Error, StepChange>({
    mutationFn: ({ step, outcome }: StepChange) => completeOnboardingStep(step, outcome, current()?.version ?? 0),
    onSuccess: apply,
    onError: reconcile,
  });

  const finish = useMutation<OnboardingState, Error, void>({
    mutationFn: () => finishOnboarding(current()?.version ?? 0),
    onSuccess: apply,
    onError: reconcile,
  });

  const restart = useMutation({ mutationFn: restartOnboarding, onSuccess: apply });

  const failure: Error | null = completeStep.error ?? finish.error ?? null;

  return {
    completeStep: completeStep.mutateAsync,
    finish: finish.mutateAsync,
    restart: restart.mutateAsync,
    isSaving: completeStep.isPending || finish.isPending,
    isRestarting: restart.isPending,
    error: conflict ? null : failure,
    conflict,
    dismissConflict: () => setConflict(false),
  };
}
