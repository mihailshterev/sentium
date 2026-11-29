import { ArrowLeft, ArrowRight } from "lucide-react";
import { Button } from "@/shared/ui/button";
import styles from "./onboarding.module.css";

interface StepFooterProps {
  onBack: (() => void) | null;
  onSkip?: () => void;
  /** Without it the primary button submits the surrounding form. */
  onContinue?: () => void;
  continueLabel?: string;
  isBusy: boolean;
  continueDisabled?: boolean;
}

export function StepFooter({
  onBack,
  onSkip,
  onContinue,
  continueLabel = "Continue",
  isBusy,
  continueDisabled = false,
}: StepFooterProps) {
  return (
    <footer className={styles.footer}>
      {onBack ? (
        <Button variant="ghost" icon={<ArrowLeft size={16} aria-hidden="true" />} onClick={onBack} disabled={isBusy}>
          Back
        </Button>
      ) : (
        <span />
      )}
      <div className={styles.footerActions}>
        {onSkip && (
          <Button variant="ghost" onClick={onSkip} disabled={isBusy}>
            Skip for now
          </Button>
        )}
        <Button
          type={onContinue ? "button" : "submit"}
          variant="primary"
          onClick={onContinue}
          loading={isBusy}
          disabled={continueDisabled}
          iconRight={<ArrowRight size={16} aria-hidden="true" />}
        >
          {continueLabel}
        </Button>
      </div>
    </footer>
  );
}
