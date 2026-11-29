import type { ReactNode } from "react";
import { Check } from "lucide-react";
import styles from "@/features/onboarding/components/onboarding.module.css";
import { Animated, EASE_OUT_EXPO } from "@/shared/ui/motion";
import { CosmosBackground } from "@/shared/ui/cosmos-background";
import { SentiumMark } from "@/shared/ui/sentium-mark";
import { STEPS, stepIndex, type WizardStep } from "../state/wizard";
import { STEP_META } from "./step-meta";

const ENTER = { duration: 420, easing: EASE_OUT_EXPO };
const SLIDE_PX = 28;

interface SetupShellProps {
  step: WizardStep;
  direction: "forward" | "back";
  reconfigure: boolean;
  /** Steps the user may jump back to from the rail. */
  onJump: ((step: WizardStep) => void) | null;
  children: ReactNode;
}

export function SetupShell({ step, direction, reconfigure, onJump, children }: SetupShellProps) {
  const meta = STEP_META[step];
  const Icon = meta.icon;
  const current = stepIndex(step);
  const share = current / (STEPS.length - 1);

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
            <span className={styles.eyebrow}>{reconfigure ? "reconfigure" : "setup"} · {Math.round(share * 100)}%</span>
            <div
              className={styles.progressTrack}
              role="progressbar"
              aria-label="Setup progress"
              aria-valuemin={0}
              aria-valuemax={100}
              aria-valuenow={Math.round(share * 100)}
            >
              <div className={styles.progressFill} style={{ width: `${share * 100}%` }} />
            </div>
          </div>

          <ol className={styles.stepper} aria-label="Setup steps">
            {STEPS.map((id, index) => {
              const status = index < current ? "Completed" : index === current ? "Current" : "Pending";
              const content = (
                <>
                  <span className={styles.stepMarker} data-status={status} aria-hidden="true">
                    {status === "Completed" ? <Check size={12} /> : index + 1}
                  </span>
                  <span className={styles.stepText}>
                    <span className={styles.stepLabel}>{STEP_META[id].label}</span>
                  </span>
                </>
              );
              return (
                <li key={id} className={styles.stepItem} data-active={index === current || undefined}>
                  {onJump && index < current ? (
                    <button type="button" className={`${styles.stepLink} ${styles.stepButton}`} onClick={() => onJump(id)}>
                      {content}
                    </button>
                  ) : (
                    <span className={styles.stepLink} aria-current={index === current ? "step" : undefined}>
                      {content}
                    </span>
                  )}
                </li>
              );
            })}
          </ol>
        </aside>

        <section className={styles.content} aria-labelledby="setup-step-title">
          <Animated key={step} className={styles.stage} from={{ opacity: 0, x: direction === "back" ? -SLIDE_PX : SLIDE_PX }} enter={ENTER}>
            <header className={styles.header}>
              <span className={styles.eyebrow}>
                step {current + 1} of {STEPS.length}
              </span>
              <div className={styles.titleRow}>
                <span className={styles.titleIcon} aria-hidden="true">
                  <Icon size={20} />
                </span>
                <h1 id="setup-step-title" className={styles.title}>
                  {meta.title}
                </h1>
              </div>
              <p className={styles.lede}>{meta.lede}</p>
            </header>
            <div className={styles.body}>{children}</div>
          </Animated>
        </section>
      </main>
    </div>
  );
}
