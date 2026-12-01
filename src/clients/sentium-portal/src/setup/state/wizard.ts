import type { z } from "zod";
import type { SetupConfig, SetupField } from "../api/types";
import { aiSchema, backupsSchema, featuresSchema, networkSchema, validate, type FieldErrors } from "./schemas";

/**
 * The wizard's state: the answers, the step on screen and the server's last verdict. The answers live here (and in a
 * sessionStorage draft) until Install sends them; the server holds nothing until then, and afterwards the progress
 * the installer reports is the truth.
 */

export const STEPS = ["welcome", "network", "ai", "features", "backups", "review", "install", "done"] as const;

export type WizardStep = (typeof STEPS)[number];

/** Steps that collect answers, with the fields each owns. */
const FIELDS_BY_STEP: Partial<Record<WizardStep, SetupField[]>> = {
  network: ["hostnames", "httpPort", "httpsPort"],
  ai: ["chatModel", "useGpu", "huggingFaceToken"],
  features: ["speechEnabled", "sandboxJobsDirectory", "mcpEnabled", "libraryEnabled", "libraryDirectory"],
  backups: ["backupDestination", "backupTime", "backupTimeZone", "backupKeepDaily", "backupKeepWeekly", "backupAgeRecipient"],
};

const SCHEMAS: Partial<Record<WizardStep, z.ZodType>> = {
  network: networkSchema,
  ai: aiSchema,
  features: featuresSchema,
  backups: backupsSchema,
};

export interface WizardState {
  step: WizardStep;
  answers: SetupConfig;
  errors: FieldErrors;
  /** Set by a failed apply; cleared by the next one. */
  applyError: string | null;
}

export type WizardAction =
  | { type: "update"; patch: Partial<SetupConfig> }
  | { type: "next" }
  | { type: "back" }
  | { type: "goTo"; step: WizardStep }
  | { type: "applied" }
  | { type: "applyFailed"; message: string; errors: Partial<Record<SetupField, string[]>> }
  | { type: "installed" };

export function initialState(answers: SetupConfig, step: WizardStep = "welcome"): WizardState {
  return { step, answers, errors: {}, applyError: null };
}

export const stepIndex = (step: WizardStep) => STEPS.indexOf(step);

export function stepOfField(field: SetupField): WizardStep {
  const owner = (Object.keys(FIELDS_BY_STEP) as WizardStep[]).find((step) => FIELDS_BY_STEP[step]?.includes(field));
  return owner ?? "review";
}

export function validateStep(step: WizardStep, answers: SetupConfig): FieldErrors {
  const schema = SCHEMAS[step];
  return schema ? validate(schema, answers) : {};
}

export function wizardReducer(state: WizardState, action: WizardAction): WizardState {
  switch (action.type) {
    case "update": {
      const answers = { ...state.answers, ...action.patch };
      // Clear only the errors of the fields just changed, so the rest stay visible until fixed.
      const errors = { ...state.errors };
      for (const field of Object.keys(action.patch) as SetupField[]) {
        delete errors[field];
      }
      return { ...state, answers, errors };
    }
    case "next": {
      const errors = validateStep(state.step, state.answers);
      if (Object.keys(errors).length > 0) {
        return { ...state, errors };
      }
      const next = STEPS[Math.min(stepIndex(state.step) + 1, stepIndex("review"))];
      return { ...state, step: next, errors: {} };
    }
    case "back":
      return { ...state, step: STEPS[Math.max(stepIndex(state.step) - 1, 0)], errors: {} };
    case "goTo":
      return { ...state, step: action.step, errors: {} };
    case "applied":
      return { ...state, step: "install", applyError: null, errors: {} };
    case "applyFailed": {
      const errors: FieldErrors = {};
      for (const [field, messages] of Object.entries(action.errors) as [SetupField, string[]][]) {
        errors[field] = messages[0];
      }
      const first = Object.keys(errors)[0] as SetupField | undefined;
      return { ...state, step: first ? stepOfField(first) : "review", errors, applyError: action.message };
    }
    case "installed":
      return { ...state, step: "done" };
  }
}

const DRAFT_KEY = "sentium.setup.draft";

/** The draft never holds the Hugging Face token: it is a secret. */
export function saveDraft(state: WizardState): void {
  try {
    sessionStorage.setItem(DRAFT_KEY, JSON.stringify({ step: state.step, answers: { ...state.answers, huggingFaceToken: null } }));
  } catch {
    // A convenience only.
  }
}

export function loadDraft(): { step: WizardStep; answers: SetupConfig } | null {
  try {
    const raw = sessionStorage.getItem(DRAFT_KEY);
    const draft = raw ? (JSON.parse(raw) as { step: WizardStep; answers: SetupConfig }) : null;
    return draft && STEPS.includes(draft.step) ? draft : null;
  } catch {
    return null;
  }
}
