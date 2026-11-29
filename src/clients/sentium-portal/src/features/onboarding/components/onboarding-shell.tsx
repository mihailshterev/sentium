import type { ReactNode } from "react";
import { Animated, EASE_OUT_EXPO } from "@/shared/ui/motion";
import { Button } from "@/shared/ui/button";
import { CosmosBackground } from "@/shared/ui/cosmos-background";
import { SentiumMark } from "@/shared/ui/sentium-mark";
import { progress, reachableSteps, visibleSteps, type TransitionDirection } from "../state/onboarding-machine";
import { STEP_META } from "../steps/step-catalog";
import type { OnboardingState, OnboardingStepId } from "../types/onboarding";
import { OnboardingStepper } from "./onboarding-stepper";
import styles from "./onboarding.module.css";

const SLIDE_PX = 28;
const ENTER = { duration: 420, easing: EASE_OUT_EXPO };

interface OnboardingShellProps {
  state: OnboardingState;
  step: Exclude<OnboardingStepId, "account">;
  direction: TransitionDirection;
  onFinishLater: (() => void) | null;
  isFinishing: boolean;
  notice?: ReactNode;
  children: ReactNode;
}

/** The welcome flow's frame: step rail, progress, the step's heading, and the step itself sliding in. */
export function OnboardingShell({ state, step, direction, onFinishLater, isFinishing, notice, children }: OnboardingShellProps) {
  const meta = STEP_META[step];
  const Icon = meta.icon;
  const share = progress(state);

  return (
    <div className={styles.root}>
      <CosmosBackground />

      <main className={`frame ${styles.panel}`}>
        <aside className={styles.rail}>
          <span className={styles.brand}>
            <SentiumMark />
            Sentium
          </span>

          <div>
            <span className={styles.eyebrow}>
              {state.flow === "Sovereign" ? "first-time setup" : "welcome"} · {Math.round(share * 100)}%
            </span>
            <div
              className={styles.progressTrack}
              role="progressbar"
              aria-label="Welcome progress"
              aria-valuemin={0}
              aria-valuemax={100}
              aria-valuenow={Math.round(share * 100)}
            >
              <div className={styles.progressFill} style={{ width: `${share * 100}%` }} />
            </div>
          </div>

          <OnboardingStepper steps={visibleSteps(state)} active={step} reachable={reachableSteps(state)} />

          {onFinishLater && (
            <div className={styles.railFooter}>
              <Button variant="ghost" size="sm" onClick={onFinishLater} loading={isFinishing}>
                Finish later
              </Button>
              <p className={styles.muted}>Skips what is left. Replay it any time from your profile.</p>
            </div>
          )}
        </aside>

        <section className={styles.content} aria-labelledby="onboarding-step-title">
          <Animated
            key={step}
            className={styles.stage}
            from={{ opacity: 0, x: direction === "back" ? -SLIDE_PX : SLIDE_PX }}
            enter={ENTER}
          >
            <header className={styles.header}>
              <span className={styles.eyebrow}>
                step {visibleSteps(state).findIndex((s) => s.id === step) + 1} of {visibleSteps(state).length}
              </span>
              <div className={styles.titleRow}>
                <span className={styles.titleIcon} aria-hidden="true">
                  <Icon size={20} />
                </span>
                <h1 id="onboarding-step-title" className={styles.title}>
                  {meta.title}
                </h1>
              </div>
              <p className={styles.lede}>{meta.lede}</p>
            </header>

            {notice}

            <div className={styles.body}>{children}</div>
          </Animated>
        </section>
      </main>
    </div>
  );
}
