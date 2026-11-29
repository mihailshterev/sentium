import styles from "@/features/onboarding/components/onboarding.module.css";
import { StepFooter } from "@/features/onboarding/components/step-footer";
import { TIME_ZONES } from "@/features/onboarding/lib/time";
import { FormField } from "@/shared/ui/form-field";
import { Input, Select } from "@/shared/ui/form-controls";
import setup from "../setup.module.css";
import { toNumber, toOptional, type ConfigStepProps } from "./step-props";

export function BackupsStep({ answers, errors, update, onNext, onBack }: ConfigStepProps) {
  return (
    <>
      <div className={styles.fields}>
        <FormField
          id="setup-backup-destination"
          label="Destination"
          hint="A folder on this machine, ideally a NAS mount. Empty keeps ./backups next to docker-compose.yml."
          error={errors.backupDestination}
        >
          <Input
            id="setup-backup-destination"
            placeholder="./backups"
            value={answers.backupDestination ?? ""}
            invalid={!!errors.backupDestination}
            onChange={(e) => update({ backupDestination: toOptional(e.target.value) })}
          />
        </FormField>
      </div>

      <div className={styles.fields}>
        <FormField id="setup-backup-time" label="Nightly at" error={errors.backupTime}>
          <Input
            id="setup-backup-time"
            type="time"
            value={answers.backupTime}
            invalid={!!errors.backupTime}
            onChange={(e) => update({ backupTime: e.target.value })}
          />
        </FormField>
        <FormField id="setup-backup-zone" label="Time zone" error={errors.backupTimeZone}>
          <Select
            id="setup-backup-zone"
            value={answers.backupTimeZone}
            invalid={!!errors.backupTimeZone}
            onChange={(e) => update({ backupTimeZone: e.target.value })}
          >
            {TIME_ZONES.map((zone) => (
              <option key={zone} value={zone}>
                {zone}
              </option>
            ))}
          </Select>
        </FormField>
      </div>

      <div className={styles.fields}>
        <FormField id="setup-keep-daily" label="Daily backups kept" error={errors.backupKeepDaily}>
          <Input
            id="setup-keep-daily"
            type="number"
            className={setup.numberInput}
            value={Number.isNaN(answers.backupKeepDaily) ? "" : answers.backupKeepDaily}
            invalid={!!errors.backupKeepDaily}
            onChange={(e) => update({ backupKeepDaily: toNumber(e.target.value) })}
          />
        </FormField>
        <FormField id="setup-keep-weekly" label="Weekly backups kept" error={errors.backupKeepWeekly}>
          <Input
            id="setup-keep-weekly"
            type="number"
            className={setup.numberInput}
            value={Number.isNaN(answers.backupKeepWeekly) ? "" : answers.backupKeepWeekly}
            invalid={!!errors.backupKeepWeekly}
            onChange={(e) => update({ backupKeepWeekly: toNumber(e.target.value) })}
          />
        </FormField>
      </div>

      <div className={styles.fields}>
        <FormField
          id="setup-age"
          label="Encrypt to (age public key)"
          hint="Optional. Keep the matching identity file off this machine: a restore needs it."
          error={errors.backupAgeRecipient}
        >
          <Input
            id="setup-age"
            placeholder="age1…"
            value={answers.backupAgeRecipient ?? ""}
            invalid={!!errors.backupAgeRecipient}
            onChange={(e) => update({ backupAgeRecipient: toOptional(e.target.value) })}
          />
        </FormField>
      </div>

      <StepFooter onBack={onBack} onContinue={onNext} isBusy={false} />
    </>
  );
}
