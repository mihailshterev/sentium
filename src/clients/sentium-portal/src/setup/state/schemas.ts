import { z } from "zod";
import type { SetupConfig, SetupField } from "../api/types";

/**
 * Client-side mirrors of Sentium.Setup's validator, per step, so mistakes show where they are made. The server checks
 * again; its errors are routed back to the step that owns the field.
 */

const port = z.number().int().min(1, "Pick a port between 1 and 65535").max(65535, "Pick a port between 1 and 65535");
const hostname = /^(?=.{1,253}$)[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$/;
const envSafe = /^[^$#"'`\r\n]+$/;

export const networkSchema = z
  .object({
    hostnames: z
      .string()
      .refine(
        (value) => value.split(",").every((h) => hostname.test(h.trim())),
        "Use host names (letters, digits, dots and dashes), separated by commas",
      ),
    httpPort: port,
    httpsPort: port,
  })
  .refine((v) => v.httpPort !== v.httpsPort, { path: ["httpsPort"], message: "Use a different port than for HTTP" });

export const aiSchema = z.object({
  chatModel: z.string().min(1, "Pick a model"),
  huggingFaceToken: z
    .string()
    .regex(/^[A-Za-z0-9_-]*$/, "A Hugging Face token has only letters, digits, - and _")
    .nullable(),
});

export const featuresSchema = z.object({
  sandboxJobsDirectory: z.string().regex(/^\/[A-Za-z0-9._/-]*$/, "Use an absolute Linux path such as /tmp/sentium-sandbox"),
  libraryDirectory: z.string().regex(envSafe, "Use a plain path without $, #, quotes or line breaks").nullable().or(z.literal("")),
});

export const backupsSchema = z.object({
  backupDestination: z.string().regex(envSafe, "Use a plain path without $, #, quotes or line breaks").nullable().or(z.literal("")),
  backupTime: z.string().regex(/^([01][0-9]|2[0-3]):[0-5][0-9]$/, "Use a 24-hour time such as 03:00"),
  backupTimeZone: z.string().regex(/^(UTC|[A-Za-z]+(\/[A-Za-z0-9_+-]+){1,2})$/, "Use an IANA time zone such as Europe/Sofia"),
  backupKeepDaily: z.number().int().min(1, "Keep at least one").max(365),
  backupKeepWeekly: z.number().int().min(0).max(365),
  backupAgeRecipient: z
    .string()
    .regex(/^(age1[02-9ac-hj-np-z]{58})?$/, "An age public key starts with age1 and is 62 characters long")
    .nullable(),
});

export type FieldErrors = Partial<Record<SetupField, string>>;

/** The first message per field, or an empty object when the answers pass. */
export function validate(schema: z.ZodType, answers: SetupConfig): FieldErrors {
  const result = schema.safeParse(answers);
  if (result.success) {
    return {};
  }

  const errors: FieldErrors = {};
  for (const issue of result.error.issues) {
    const field = issue.path[0] as SetupField | undefined;
    if (field && !errors[field]) {
      errors[field] = issue.message;
    }
  }
  return errors;
}
