import { useState, type ComponentType } from "react";
import { Navigate, useNavigate, useParams } from "react-router";
import { Loader2 } from "lucide-react";
import { useRealtimeConnection } from "@/shared/realtime";
import { StatusMessage } from "@/shared/ui/status-message";
import { OnboardingShell } from "../components/onboarding-shell";
import { useOnboardingActions, useOnboardingState } from "../hooks/useOnboarding";
import {
  nextAfter,
  previousStep,
  resolveStep,
  transitionDirection,
  type TransitionDirection,
} from "../state/onboarding-machine";
import { AiStep } from "../steps/ai-step";
import { DevicesStep } from "../steps/devices-step";
import { HouseholdStep } from "../steps/household-step";
import { PersonalStep } from "../steps/personal-step";
import { ProfileStep } from "../steps/profile-step";
import type { StepProps } from "../steps/step-props";
import { TourStep } from "../steps/tour-step";
import type { OnboardingStepId, OnboardingStepOutcome } from "../types/onboarding";
import styles from "../components/onboarding.module.css";

type ShownStep = Exclude<OnboardingStepId, "account">;

const STEPS: Record<ShownStep, ComponentType<StepProps>> = {
  profile: ProfileStep,
  household: HouseholdStep,
  personal: PersonalStep,
  ai: AiStep,
  devices: DevicesStep,
  tour: TourStep,
};

const HOME = "/";
const stepPath = (step: OnboardingStepId) => `/onboarding/${step}`;

/**
 * `/onboarding/:step`. The server says how far the user got, the URL which step is on screen; a step the user may not
 * open yet (or a bare `/onboarding`) redirects to the current one, and a finished flow goes home.
 */
export function OnboardingView() {
  useRealtimeConnection();
  const { step: requested } = useParams();
  const navigate = useNavigate();
  const { data: state, isError } = useOnboardingState();
  const actions = useOnboardingActions();

  const target = state ? resolveStep(state, requested) : null;

  // Which way the step slides in: remembered across renders, updated while rendering when the step changes.
  const [shown, setShown] = useState<{ step: OnboardingStepId | null; direction: TransitionDirection }>({
    step: null,
    direction: "forward",
  });
  if (state && target && target === requested && target !== shown.step) {
    setShown({ step: target, direction: transitionDirection(state, shown.step, target) });
  }
  const direction = shown.direction;

  // Never lock anyone out of the portal: without its state the flow simply steps aside.
  if (isError) {
    return <Navigate to={HOME} replace />;
  }

  if (!state) {
    return (
      <div className={styles.root} aria-busy="true">
        <Loader2 className="animate-spin" size={40} color="var(--accent)" aria-label="Loading" />
      </div>
    );
  }

  if (target === null) {
    return <Navigate to={HOME} replace />;
  }

  if (target !== requested) {
    return <Navigate to={stepPath(target)} replace />;
  }

  const record = async (outcome: OnboardingStepOutcome) => {
    try {
      const next = nextAfter(await actions.completeStep({ step: target, outcome }));
      navigate(next ? stepPath(next) : HOME);
    } catch {
      // Shown through actions.error; a conflict refetches the state and this view re-resolves the step.
    }
  };

  const finishLater = async () => {
    try {
      await actions.finish();
      navigate(HOME);
    } catch {
      // See record.
    }
  };

  const back = previousStep(state, target);
  const Step = STEPS[target as ShownStep];

  const notice = actions.conflict ? (
    <StatusMessage variant="info" message="Your progress changed in another tab or on another device; this is where it stands now." />
  ) : actions.error ? (
    <StatusMessage variant="error" message={`Saving your progress failed: ${actions.error.message}`} />
  ) : null;

  return (
    <OnboardingShell
      state={state}
      step={target as ShownStep}
      direction={direction}
      onFinishLater={state.isComplete ? null : () => void finishLater()}
      isFinishing={actions.isSaving}
      notice={notice}
    >
      <Step
        onComplete={() => record("Completed")}
        onSkip={() => record("Skipped")}
        onBack={back ? () => navigate(stepPath(back)) : null}
        isSaving={actions.isSaving}
      />
    </OnboardingShell>
  );
}
