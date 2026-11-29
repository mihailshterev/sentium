import { useState } from "react";
import { useForm, useWatch } from "react-hook-form";
import { Navigate } from "react-router";
import { ArrowRight, Crown } from "lucide-react";
import { registerAccount } from "@/features/auth/api/identity.service";
import { useRegistrationStatus } from "@/features/auth/hooks/useRegistrationStatus";
import { ApiError } from "@/shared/api/client";
import { zodResolver } from "@/shared/forms/zod-resolver";
import { Button } from "@/shared/ui/button";
import { CosmosBackground } from "@/shared/ui/cosmos-background";
import { FormField } from "@/shared/ui/form-field";
import { Input } from "@/shared/ui/form-controls";
import { SentiumMark } from "@/shared/ui/sentium-mark";
import { StatusMessage } from "@/shared/ui/status-message";
import { claimSchema, passwordStrength, type ClaimFormData } from "../schemas/claim";
import styles from "../components/onboarding.module.css";
import welcome from "./welcome.module.css";

/**
 * `/welcome`: claiming a fresh installation. Only reachable while no account exists; the account created here
 * becomes the Sovereign and continues straight into the welcome flow.
 */
export function WelcomeView() {
  const registration = useRegistrationStatus();
  const [error, setError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    control,
    formState: { errors, isSubmitting },
  } = useForm<ClaimFormData>({
    resolver: zodResolver(claimSchema),
    defaultValues: { firstName: "", lastName: "", userName: "", password: "", confirmPassword: "" },
  });

  const password = useWatch({ control, name: "password" });

  if (registration.isLoading) {
    return null;
  }

  if (!registration.bootstrap) {
    return <Navigate to="/login" replace />;
  }

  const onSubmit = async (data: ClaimFormData) => {
    setError(null);
    try {
      await registerAccount({
        userName: data.userName,
        password: data.password,
        firstName: data.firstName,
        lastName: data.lastName || undefined,
      });
      // A full load, so the session the response just set is picked up from scratch.
      window.location.assign("/onboarding");
    } catch (e) {
      setError(
        e instanceof ApiError && e.status === 403
          ? "Someone claimed this installation a moment ago. Sign in instead."
          : "Creating the account failed. The username may break the rules, or the server is still starting.",
      );
    }
  };

  const strength = password ? passwordStrength(password) : null;

  return (
    <div className={styles.root}>
      <CosmosBackground />

      <main className={`frame ${welcome.panel}`}>
        <span className={styles.brand}>
          <SentiumMark />
          Sentium
        </span>

        <header className={styles.header}>
          <span className={styles.eyebrow}>new installation · step 1</span>
          <div className={styles.titleRow}>
            <span className={styles.titleIcon} aria-hidden="true">
              <Crown size={20} />
            </span>
            <h1 className={styles.title}>Claim this installation</h1>
          </div>
          <p className={styles.lede}>
            Nobody has an account here yet. The account you create now becomes the <strong>Sovereign</strong>: it runs
            the household, decides who may join and can see everything. There is no other way to get one, so keep the
            password safe.
          </p>
        </header>

        <form className={styles.form} onSubmit={handleSubmit(onSubmit)} noValidate>
          <div className={styles.fields}>
            <FormField id="claim-first-name" label="First name" error={errors.firstName?.message}>
              <Input id="claim-first-name" autoComplete="given-name" invalid={!!errors.firstName} {...register("firstName")} />
            </FormField>
            <FormField id="claim-last-name" label="Last name" hint="Optional" error={errors.lastName?.message}>
              <Input id="claim-last-name" autoComplete="family-name" invalid={!!errors.lastName} {...register("lastName")} />
            </FormField>
          </div>

          <FormField id="claim-user-name" label="Username" hint="What you sign in with" error={errors.userName?.message}>
            <Input id="claim-user-name" autoComplete="username" invalid={!!errors.userName} {...register("userName")} />
          </FormField>

          <div className={styles.fields}>
            <FormField
              id="claim-password"
              label="Password"
              hint={strength ? `Strength: ${strength}` : "At least 8 characters, with a digit and a lowercase letter"}
              error={errors.password?.message}
            >
              <Input
                id="claim-password"
                type="password"
                autoComplete="new-password"
                invalid={!!errors.password}
                {...register("password")}
              />
            </FormField>
            <FormField id="claim-confirm" label="Repeat password" error={errors.confirmPassword?.message}>
              <Input
                id="claim-confirm"
                type="password"
                autoComplete="new-password"
                invalid={!!errors.confirmPassword}
                {...register("confirmPassword")}
              />
            </FormField>
          </div>

          {strength && (
            <div className={welcome.meter} data-strength={strength} aria-hidden="true">
              <span />
              <span />
              <span />
            </div>
          )}

          {error && <StatusMessage variant="error" message={error} />}

          <footer className={styles.footer}>
            <span className={styles.muted}>Next: your profile, the household and the models.</span>
            <Button
              type="submit"
              variant="primary"
              size="lg"
              loading={isSubmitting}
              iconRight={<ArrowRight size={16} aria-hidden="true" />}
            >
              Create the Sovereign account
            </Button>
          </footer>
        </form>
      </main>
    </div>
  );
}
