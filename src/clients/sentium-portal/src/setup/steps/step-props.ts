import type { SetupConfig, SetupContext } from "../api/types";
import type { FieldErrors } from "../state/schemas";

/** What every answer-collecting step gets. */
export interface ConfigStepProps {
  context: SetupContext;
  answers: SetupConfig;
  errors: FieldErrors;
  update: (patch: Partial<SetupConfig>) => void;
  onNext: () => void;
  onBack: (() => void) | null;
}

/** `""` from an emptied number input becomes NaN, which the step's schema then reports. */
export const toNumber = (value: string) => (value.trim() === "" ? Number.NaN : Number(value));

/** Optional text answers are `null` when empty, as the server expects. */
export const toOptional = (value: string) => (value.trim() === "" ? null : value);
