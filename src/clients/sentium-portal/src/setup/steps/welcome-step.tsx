import { AlertTriangle, CheckCircle2, XCircle } from "lucide-react";
import styles from "@/features/onboarding/components/onboarding.module.css";
import { StepFooter } from "@/features/onboarding/components/step-footer";
import { StatusMessage } from "@/shared/ui/status-message";
import { blocksInstall, hostChecks, type CheckLevel } from "../state/checks";
import setup from "../setup.module.css";
import type { ConfigStepProps } from "./step-props";

const ICONS: Record<CheckLevel, typeof CheckCircle2> = { pass: CheckCircle2, warn: AlertTriangle, fail: XCircle };

export function WelcomeStep({ context, onNext }: ConfigStepProps) {
  const facts = context.hostFacts;
  const checks = facts ? hostChecks(facts) : [];
  const blocked = blocksInstall(checks);

  return (
    <>
      {context.reconfigure && (
        <StatusMessage
          variant="info"
          message={`This installation is already configured. Your answers are pre-filled and its ${context.keptSecrets.length} secrets are kept, so the data stays readable.`}
        />
      )}

      {facts ? (
        <ul className={setup.checks} aria-label="Host checks">
          {checks.map((check) => {
            const Icon = ICONS[check.level];
            return (
              <li key={check.id} className={setup.check} data-level={check.level}>
                <Icon size={16} className={setup.checkIcon} aria-label={check.level} />
                <span className={setup.checkLabel}>{check.label}</span>
                <span className={setup.checkDetail}>{check.detail}</span>
              </li>
            );
          })}
        </ul>
      ) : (
        <StatusMessage variant="warning" message="The installer did not report the host's details, so nothing was checked." />
      )}

      {facts?.stackRunning && (
        <p className={styles.muted}>
          A Sentium stack is running from this folder. Installing applies the new settings and restarts what changed.
        </p>
      )}

      {blocked && (
        <StatusMessage variant="error" message="Update Docker first (Docker Engine 24+ with Compose v2), then run the installer again." />
      )}

      <StepFooter onBack={null} onContinue={onNext} continueLabel="Start" continueDisabled={blocked} isBusy={false} />
    </>
  );
}
