import { useMutation } from "@tanstack/react-query";
import styles from "@/features/onboarding/components/onboarding.module.css";
import { StepFooter } from "@/features/onboarding/components/step-footer";
import { StatusMessage } from "@/shared/ui/status-message";
import { applyConfig } from "../api/setup-api";
import type { SetupConfig, SetupProgress } from "../api/types";
import { servicePhase, type ServicePhase } from "../state/checks";
import setup from "../setup.module.css";

const PHASE_TONE: Record<ServicePhase, "ready" | "busy" | "down" | "off"> = {
  waiting: "off",
  starting: "busy",
  ready: "ready",
  done: "ready",
  failed: "down",
};

interface InstallStepProps {
  answers: SetupConfig;
  progress: SetupProgress | undefined;
  onBack: () => void;
  onContinue: () => void;
}

/** What the user should read right now, from the script's report and the readiness probe. */
function headline(progress: SetupProgress | undefined): { variant: "loading" | "success" | "error" | "info"; text: string } {
  if (!progress || progress.pending || !progress.install) {
    return { variant: "loading", text: "Waiting for the installer to pick up the new settings…" };
  }
  if (progress.install.state === "running") {
    return { variant: "loading", text: "docker compose is building images and starting containers…" };
  }
  if (progress.install.state === "failed") {
    return { variant: "error", text: `docker compose failed (exit code ${progress.install.exitCode ?? "?"}). The log below says why.` };
  }
  if (progress.readiness?.reachable) {
    return { variant: "success", text: "Everything is up, and the portal answers over HTTPS." };
  }
  return { variant: "info", text: progress.readiness?.detail ?? "The containers are starting…" };
}

export function InstallStep({ answers, progress, onBack, onContinue }: InstallStepProps) {
  const retry = useMutation({ mutationFn: () => applyConfig(answers) });
  const status = headline(progress);
  const failed = progress?.install?.state === "failed";
  const ready = progress?.readiness?.reachable === true;

  return (
    <>
      <StatusMessage variant={status.variant} message={status.text} />

      {progress && progress.services.length > 0 && (
        <div className={styles.grid} aria-label="Containers">
          {progress.services.map((service) => {
            const phase = servicePhase(service);
            return (
              <div key={service.service} className={styles.tile}>
                <div className={styles.tileHead}>
                  <span>{service.service}</span>
                  <span className={styles.state} data-tone={PHASE_TONE[phase]}>
                    <span className={styles.dot} aria-hidden="true" />
                    {phase}
                  </span>
                </div>
              </div>
            );
          })}
        </div>
      )}

      {progress && progress.modelsLog.length > 0 && (
        <div className={styles.section}>
          <h2 className={styles.sectionTitle}>Model download</h2>
          <pre className={setup.log}>{progress.modelsLog.join("\n")}</pre>
        </div>
      )}

      <details className={setup.details} open={failed}>
        <summary>Installer log</summary>
        <pre className={setup.log} aria-live="off">
          {progress?.log.length ? progress.log.join("\n") : "Nothing yet."}
        </pre>
      </details>

      {retry.error && <StatusMessage variant="error" message={retry.error.message} />}

      <StepFooter
        onBack={failed ? onBack : null}
        onContinue={failed ? () => retry.mutate() : onContinue}
        continueLabel={failed ? "Try again" : "Continue"}
        continueDisabled={!failed && !ready}
        isBusy={retry.isPending}
      />
    </>
  );
}
