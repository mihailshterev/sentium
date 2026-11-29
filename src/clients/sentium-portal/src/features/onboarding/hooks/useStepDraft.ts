import { useEffect, useState } from "react";
import { useFormState, useWatch, type Control, type FieldValues } from "react-hook-form";

const PREFIX = "sentium.onboarding.draft.";
const SAVE_DELAY_MS = 300;

function readDraft<T>(key: string): Partial<T> | null {
  try {
    const raw = sessionStorage.getItem(PREFIX + key);
    return raw ? (JSON.parse(raw) as Partial<T>) : null;
  } catch {
    return null;
  }
}

function writeDraft(key: string, values: unknown): void {
  try {
    sessionStorage.setItem(PREFIX + key, JSON.stringify(values));
  } catch {
    // Storage full or blocked: the draft is a convenience, the form still works.
  }
}

export function clearStepDraft(key: string): void {
  try {
    sessionStorage.removeItem(PREFIX + key);
  } catch {
    // See writeDraft.
  }
}

/**
 * A step form's starting values: what the server has, with the user's unsaved draft from this browser session on
 * top. Read once, when the form mounts - mount the form only after the server values have loaded.
 */
export function useDraftDefaults<T extends FieldValues>(key: string, serverValues: T): T {
  const [defaults] = useState(() => ({ ...serverValues, ...readDraft<T>(key) }));
  return defaults;
}

/**
 * Mirrors a step form's values into sessionStorage while they differ from what was loaded, so a reload or a detour to
 * an earlier step keeps what the user typed. Call {@link clearStepDraft} after a successful save. Never use it for a
 * form holding secrets.
 */
export function useDraftPersistence<T extends FieldValues>(control: Control<T>, key: string): void {
  const values = useWatch({ control });
  const { isDirty } = useFormState({ control });

  useEffect(() => {
    if (!isDirty) {
      return undefined;
    }
    const timer = setTimeout(() => writeDraft(key, values), SAVE_DELAY_MS);
    return () => clearTimeout(timer);
  }, [key, values, isDirty]);
}
