import { z } from "zod";

export const householdSchema = z.object({
  timeZone: z.string().min(1, "Pick a time zone"),
  dayStart: z.string().regex(/^\d{2}:\d{2}$/, "Pick a time"),
  registrationOpen: z.boolean(),
});

export type HouseholdFormData = z.infer<typeof householdSchema>;

export const personalSchema = z.object({
  /** Empty = follow the household. */
  timeZone: z.string(),
  dayStart: z.string().regex(/^(\d{2}:\d{2})?$/, "Pick a time or leave it empty"),
});

export type PersonalFormData = z.infer<typeof personalSchema>;
