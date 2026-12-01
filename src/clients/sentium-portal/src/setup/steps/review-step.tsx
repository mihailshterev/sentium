import { Fragment } from "react";
import { useMutation } from "@tanstack/react-query";
import styles from "@/features/onboarding/components/onboarding.module.css";
import { StepFooter } from "@/features/onboarding/components/step-footer";
import { StatusMessage } from "@/shared/ui/status-message";
import { applyConfig, SetupApiError } from "../api/setup-api";
import type { SetupConfig } from "../api/types";
import setup from "../setup.module.css";
import type { ConfigStepProps } from "./step-props";

interface ReviewStepProps extends ConfigStepProps {
  applyError: string | null;
  onApplied: () => void;
  onApplyFailed: (message: string, errors: SetupApiError["errors"]) => void;
}

const SECRET_COUNT = 7;

function summarize(answers: SetupConfig): [string, string][] {
  const httpsSuffix = answers.httpsPort === 443 ? "" : `:${answers.httpsPort}`;
  return [
    ["Portal", `https://${answers.hostnames.split(",")[0].trim()}${httpsSuffix}`],
    ["Host names", answers.hostnames],
    ["Ports", `HTTP ${answers.httpPort}, HTTPS ${answers.httpsPort}`],
    ["Chat model", answers.chatModel],
    ["Inference", answers.useGpu ? "NVIDIA GPU" : "CPU"],
    ["Voice", answers.speechEnabled ? "on" : "off"],
    ["Sandbox tool servers", answers.mcpEnabled ? "on" : "off"],
    ["Offline library", answers.libraryEnabled ? (answers.libraryDirectory?.trim() || "Docker volume") : "off"],
    ["Backups", `${answers.backupDestination ?? "./backups"} at ${answers.backupTime} ${answers.backupTimeZone}`],
    ["Retention", `${answers.backupKeepDaily} daily, ${answers.backupKeepWeekly} weekly`],
    ["Encryption", answers.backupAgeRecipient ? "age" : "none"],
  ];
}

export function ReviewStep({ context, answers, onBack, applyError, onApplied, onApplyFailed }: ReviewStepProps) {
  const apply = useMutation({
    mutationFn: () => applyConfig(answers),
    onSuccess: onApplied,
    onError: (error) =>
      onApplyFailed(error.message, error instanceof SetupApiError ? error.errors : {}),
  });

  const kept = context.keptSecrets.length;

  return (
    <>
      <dl className={setup.summary}>
        {summarize(answers).map(([label, value]) => (
          <Fragment key={label}>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </Fragment>
        ))}
        <dt>Secrets</dt>
        <dd>{kept > 0 ? `${kept} kept, ${SECRET_COUNT - kept} generated` : `${SECRET_COUNT} generated`}</dd>
      </dl>

      <p className={styles.muted}>
        {context.reconfigure
          ? "The current .env is saved as .env.bak-<time> before it is rewritten."
          : "The answers go to .env; run the installer again at any time to change them."}
      </p>

      {applyError && <StatusMessage variant="error" message={applyError} />}

      <StepFooter
        onBack={onBack}
        onContinue={() => apply.mutate()}
        continueLabel={context.reconfigure ? "Apply and restart" : "Install"}
        isBusy={apply.isPending}
      />
    </>
  );
}
