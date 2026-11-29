import styles from "@/features/onboarding/components/onboarding.module.css";
import { StepFooter } from "@/features/onboarding/components/step-footer";
import { FormField } from "@/shared/ui/form-field";
import { Input } from "@/shared/ui/form-controls";
import { StatusMessage } from "@/shared/ui/status-message";
import setup from "../setup.module.css";
import { toNumber, type ConfigStepProps } from "./step-props";

export function NetworkStep({ context, answers, errors, update, onNext, onBack }: ConfigStepProps) {
  const busy = (context.hostFacts?.busyPorts ?? []).filter((p) => p === answers.httpPort || p === answers.httpsPort);

  return (
    <>
      <div className={styles.fields}>
        <FormField
          id="setup-hostnames"
          label="Host name"
          hint="Point it at this machine in your router's DNS or each device's hosts file. Several names: separate with commas."
          error={errors.hostnames}
        >
          <Input
            id="setup-hostnames"
            value={answers.hostnames}
            invalid={!!errors.hostnames}
            onChange={(e) => update({ hostnames: e.target.value })}
          />
        </FormField>
      </div>

      <div className={styles.fields}>
        <FormField id="setup-http" label="HTTP port" hint="Only redirects to HTTPS and serves the certificate" error={errors.httpPort}>
          <Input
            id="setup-http"
            type="number"
            className={setup.numberInput}
            value={Number.isNaN(answers.httpPort) ? "" : answers.httpPort}
            invalid={!!errors.httpPort}
            onChange={(e) => update({ httpPort: toNumber(e.target.value) })}
          />
        </FormField>
        <FormField id="setup-https" label="HTTPS port" hint="With anything but 443, add it to the URL" error={errors.httpsPort}>
          <Input
            id="setup-https"
            type="number"
            className={setup.numberInput}
            value={Number.isNaN(answers.httpsPort) ? "" : answers.httpsPort}
            invalid={!!errors.httpsPort}
            onChange={(e) => update({ httpsPort: toNumber(e.target.value) })}
          />
        </FormField>
      </div>

      {busy.length > 0 && (
        <StatusMessage
          variant="warning"
          message={`Something else on this machine already listens on port ${busy.join(" and ")}. Stop it or pick another port.`}
        />
      )}

      <p className={styles.muted}>
        <strong>home.arpa</strong> is reserved for home networks, so the name never clashes with a real website.
      </p>

      <StepFooter onBack={onBack} onContinue={onNext} isBusy={false} />
    </>
  );
}
