import { useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@/shared/forms/zod-resolver";
import { FormField } from "@/shared/ui/form-field";
import { Input, Select } from "@/shared/ui/form-controls";
import { SkeletonText } from "@/shared/ui/skeleton";
import { StatusMessage } from "@/shared/ui/status-message";
import { StepFooter } from "../components/step-footer";
import styles from "../components/onboarding.module.css";
import { useSettingsGroup } from "../hooks/useSettingsGroup";
import { clearStepDraft, useDraftDefaults, useDraftPersistence } from "../hooks/useStepDraft";
import { browserTimeZone, fromTimeInput, TIME_ZONES, toTimeInput } from "../lib/time";
import { personalSchema, type PersonalFormData } from "../schemas/household";
import type { StepProps } from "./step-props";

const DRAFT_KEY = "personal";

interface UserCalendarValue {
  timeZone: string | null;
  dayStart: string | null;
}

export function PersonalStep(props: StepProps) {
  const calendar = useSettingsGroup<UserCalendarValue>("calendar-user");

  if (calendar.isLoading) {
    return <SkeletonText lines={3} />;
  }

  const loaded: PersonalFormData = {
    timeZone: calendar.value?.timeZone ?? "",
    dayStart: toTimeInput(calendar.value?.dayStart),
  };

  return <PersonalForm loaded={loaded} save={calendar.save} {...props} />;
}

interface PersonalFormProps extends StepProps {
  loaded: PersonalFormData;
  save: (patch: Partial<UserCalendarValue>) => Promise<unknown>;
}

function PersonalForm({ loaded, save, onComplete, onSkip, onBack, isSaving }: PersonalFormProps) {
  const [error, setError] = useState<string | null>(null);
  const defaults = useDraftDefaults(DRAFT_KEY, loaded);
  const {
    register,
    handleSubmit,
    control,
    formState: { errors, isSubmitting },
  } = useForm<PersonalFormData>({ resolver: zodResolver(personalSchema), defaultValues: defaults });
  useDraftPersistence(control, DRAFT_KEY);

  const onSubmit = async (data: PersonalFormData) => {
    setError(null);
    try {
      await save({ timeZone: data.timeZone || null, dayStart: fromTimeInput(data.dayStart) });
      clearStepDraft(DRAFT_KEY);
      await onComplete();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Saving your settings failed.");
    }
  };

  return (
    <form className={styles.form} onSubmit={handleSubmit(onSubmit)} noValidate>
      <div className={styles.fields}>
        <FormField id="onb-my-time-zone" label="Time zone" hint={`This browser says ${browserTimeZone()}`}>
          <Select id="onb-my-time-zone" {...register("timeZone")}>
            <option value="">Household default</option>
            {TIME_ZONES.map((zone) => (
              <option key={zone} value={zone}>
                {zone}
              </option>
            ))}
          </Select>
        </FormField>
        <FormField
          id="onb-my-day-start"
          label="Day starts at"
          hint="Empty follows the household"
          error={errors.dayStart?.message}
        >
          <Input id="onb-my-day-start" type="time" invalid={!!errors.dayStart} {...register("dayStart")} />
        </FormField>
      </div>

      {error && <StatusMessage variant="error" message={error} />}

      <StepFooter onBack={onBack} onSkip={() => void onSkip()} isBusy={isSaving || isSubmitting} />
    </form>
  );
}
