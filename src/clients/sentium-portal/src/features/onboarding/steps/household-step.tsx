import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@/shared/forms/zod-resolver";
import { FormField } from "@/shared/ui/form-field";
import { Input, Select, SwitchRow } from "@/shared/ui/form-controls";
import { SkeletonText } from "@/shared/ui/skeleton";
import { StatusMessage } from "@/shared/ui/status-message";
import { StepFooter } from "../components/step-footer";
import styles from "../components/onboarding.module.css";
import { useSettingsGroup } from "../hooks/useSettingsGroup";
import { clearStepDraft, useDraftDefaults, useDraftPersistence } from "../hooks/useStepDraft";
import { browserTimeZone, fromTimeInput, TIME_ZONES, toTimeInput } from "../lib/time";
import { householdSchema, type HouseholdFormData } from "../schemas/household";
import type { StepProps } from "./step-props";

const DRAFT_KEY = "household";
const DEFAULT_ZONE = "UTC";
const DEFAULT_DAY_START = "08:00";

interface CalendarValue {
  timeZone: string;
  dayStart: string;
}

interface AccessValue {
  registrationOpen: boolean;
}

export function HouseholdStep(props: StepProps) {
  const calendar = useSettingsGroup<CalendarValue>("calendar");
  const access = useSettingsGroup<AccessValue>("access");

  if (calendar.isLoading || access.isLoading) {
    return <SkeletonText lines={4} />;
  }

  // A zone still at the server's default was most likely never chosen: suggest the browser's instead.
  const storedZone = calendar.value?.timeZone;
  const loaded: HouseholdFormData = {
    timeZone: !storedZone || storedZone === DEFAULT_ZONE ? browserTimeZone() : storedZone,
    dayStart: toTimeInput(calendar.value?.dayStart) || DEFAULT_DAY_START,
    registrationOpen: access.value?.registrationOpen ?? false,
  };

  return <HouseholdForm loaded={loaded} saveCalendar={calendar.save} saveAccess={access.save} {...props} />;
}

interface HouseholdFormProps extends StepProps {
  loaded: HouseholdFormData;
  saveCalendar: (patch: Partial<CalendarValue>) => Promise<unknown>;
  saveAccess: (patch: Partial<AccessValue>) => Promise<unknown>;
}

function HouseholdForm({ loaded, saveCalendar, saveAccess, onComplete, onSkip, onBack, isSaving }: HouseholdFormProps) {
  const [error, setError] = useState<string | null>(null);
  const defaults = useDraftDefaults(DRAFT_KEY, loaded);
  const {
    register,
    handleSubmit,
    control,
    formState: { errors, isSubmitting },
  } = useForm<HouseholdFormData>({ resolver: zodResolver(householdSchema), defaultValues: defaults });
  useDraftPersistence(control, DRAFT_KEY);

  const onSubmit = async (data: HouseholdFormData) => {
    setError(null);
    try {
      await saveCalendar({ timeZone: data.timeZone, dayStart: fromTimeInput(data.dayStart) ?? undefined });
      await saveAccess({ registrationOpen: data.registrationOpen });
      clearStepDraft(DRAFT_KEY);
      await onComplete();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Saving the household settings failed.");
    }
  };

  return (
    <form className={styles.form} onSubmit={handleSubmit(onSubmit)} noValidate>
      <div className={styles.fields}>
        <FormField id="onb-time-zone" label="Time zone" hint="Detected from this browser" error={errors.timeZone?.message}>
          <Select id="onb-time-zone" invalid={!!errors.timeZone} {...register("timeZone")}>
            {TIME_ZONES.map((zone) => (
              <option key={zone} value={zone}>
                {zone}
              </option>
            ))}
          </Select>
        </FormField>
        <FormField
          id="onb-day-start"
          label="Day starts at"
          hint="Reminders for entries without a time fire then"
          error={errors.dayStart?.message}
        >
          <Input id="onb-day-start" type="time" invalid={!!errors.dayStart} {...register("dayStart")} />
        </FormField>
      </div>

      <div className={styles.section}>
        <h2 className={styles.sectionTitle}>Who can join</h2>
        <SwitchRow
          label="Open registration"
          description="Anyone who can reach this portal may create a Member account. Turn it on while someone joins, then off again; it also lives under Settings, Access."
          {...register("registrationOpen")}
        />
      </div>

      {error && <StatusMessage variant="error" message={error} />}

      <StepFooter onBack={onBack} onSkip={() => void onSkip()} isBusy={isSaving || isSubmitting} />
    </form>
  );
}
