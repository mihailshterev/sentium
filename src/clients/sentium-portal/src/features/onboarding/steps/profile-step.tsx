import { useState } from "react";
import { useForm, useWatch } from "react-hook-form";
import type { UserProfile } from "@/features/auth/api/identity.service";
import { AvatarPicker } from "@/features/profile/components/avatar-picker";
import { useAvatar } from "@/features/profile/hooks/useAvatar";
import { useProfile } from "@/features/profile/hooks/useProfile";
import { userProfileSchema, type UserProfileFormData } from "@/features/profile/schemas/user.profile";
import { zodResolver } from "@/shared/forms/zod-resolver";
import { FormField } from "@/shared/ui/form-field";
import { Input } from "@/shared/ui/form-controls";
import { SkeletonText } from "@/shared/ui/skeleton";
import { StatusMessage } from "@/shared/ui/status-message";
import { StepFooter } from "../components/step-footer";
import styles from "../components/onboarding.module.css";
import { clearStepDraft, useDraftDefaults, useDraftPersistence } from "../hooks/useStepDraft";
import type { StepProps } from "./step-props";

const DRAFT_KEY = "profile";

export function ProfileStep(props: StepProps) {
  const { profile } = useProfile();

  return profile ? <ProfileForm profile={profile} {...props} /> : <SkeletonText lines={4} />;
}

function ProfileForm({ profile, onComplete, onSkip, onBack, isSaving }: StepProps & { profile: UserProfile }) {
  const { updateProfile } = useProfile();
  const avatar = useAvatar();
  const [error, setError] = useState<string | null>(null);

  const defaults = useDraftDefaults<UserProfileFormData>(DRAFT_KEY, {
    firstName: profile.firstName ?? "",
    lastName: profile.lastName ?? "",
    userName: profile.userName,
  });
  const {
    register,
    handleSubmit,
    control,
    formState: { errors, isSubmitting },
  } = useForm<UserProfileFormData>({ resolver: zodResolver(userProfileSchema), defaultValues: defaults });
  useDraftPersistence(control, DRAFT_KEY);

  const onSubmit = async (data: UserProfileFormData) => {
    setError(null);
    try {
      await updateProfile({ firstName: data.firstName.trim(), lastName: data.lastName.trim() || null, userName: data.userName });
      clearStepDraft(DRAFT_KEY);
      await onComplete();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Saving your profile failed.");
    }
  };

  const firstName = useWatch({ control, name: "firstName" });

  return (
    <form className={styles.form} onSubmit={handleSubmit(onSubmit)} noValidate>
      <div className={styles.section}>
        <AvatarPicker
          name={firstName || profile.userName}
          avatarUrl={profile.avatarUrl}
          isUploading={avatar.isUploading}
          isRemoving={avatar.isRemoving}
          onPick={avatar.uploadAvatar}
          onRemove={avatar.removeAvatar}
        />
        {avatar.error && <StatusMessage variant="error" message={avatar.error.message} />}
      </div>

      <div className={styles.fields}>
        <FormField id="onb-first-name" label="First name" error={errors.firstName?.message}>
          <Input id="onb-first-name" autoComplete="given-name" invalid={!!errors.firstName} {...register("firstName")} />
        </FormField>
        <FormField id="onb-last-name" label="Last name" hint="Optional" error={errors.lastName?.message}>
          <Input id="onb-last-name" autoComplete="family-name" invalid={!!errors.lastName} {...register("lastName")} />
        </FormField>
        <FormField id="onb-user-name" label="Username" hint="What you sign in with" error={errors.userName?.message}>
          <Input id="onb-user-name" autoComplete="username" invalid={!!errors.userName} {...register("userName")} />
        </FormField>
      </div>

      {error && <StatusMessage variant="error" message={error} />}

      <StepFooter onBack={onBack} onSkip={() => void onSkip()} isBusy={isSaving || isSubmitting} />
    </form>
  );
}
