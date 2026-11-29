/** What the onboarding view hands every step. Each step saves its own data first, then calls `onComplete`. */
export interface StepProps {
  onComplete: () => Promise<void>;
  onSkip: () => Promise<void>;
  /** `null` on the first step. */
  onBack: (() => void) | null;
  isSaving: boolean;
}
