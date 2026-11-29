import { Check, Minus } from "lucide-react";
import { Link } from "react-router";
import { STEP_META } from "../steps/step-catalog";
import type { OnboardingStep, OnboardingStepId } from "../types/onboarding";
import styles from "./onboarding.module.css";

interface OnboardingStepperProps {
  steps: OnboardingStep[];
  active: OnboardingStepId;
  reachable: OnboardingStepId[];
}

const STATUS_LABEL = { Completed: "done", Skipped: "skipped", Current: "current", Pending: "to do" } as const;

/** The flow's steps as a vertical rail; finished steps link back so they can be revisited. */
export function OnboardingStepper({ steps, active, reachable }: OnboardingStepperProps) {
  return (
    <ol className={styles.stepper} aria-label="Welcome steps">
      {steps.map((step, index) => {
        const meta = STEP_META[step.id as keyof typeof STEP_META];
        const isActive = step.id === active;
        const content = (
          <>
            <span className={styles.stepMarker} data-status={step.status} aria-hidden="true">
              {step.status === "Completed" ? <Check size={12} /> : step.status === "Skipped" ? <Minus size={12} /> : index + 1}
            </span>
            <span className={styles.stepText}>
              <span className={styles.stepLabel}>{meta.label}</span>
              <span className={styles.stepStatus}>{STATUS_LABEL[step.status]}</span>
            </span>
          </>
        );

        return (
          <li key={step.id} className={styles.stepItem} data-active={isActive || undefined}>
            {reachable.includes(step.id) && !isActive ? (
              <Link to={`/onboarding/${step.id}`} className={styles.stepLink}>
                {content}
              </Link>
            ) : (
              <span className={styles.stepLink} aria-current={isActive ? "step" : undefined}>
                {content}
              </span>
            )}
          </li>
        );
      })}
    </ol>
  );
}
