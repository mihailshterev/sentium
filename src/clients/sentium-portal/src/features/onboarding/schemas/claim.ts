import { z } from "zod";
import { registerSchema } from "@/features/auth/schemas/auth.register";
import { newPasswordSchema } from "@/features/auth/schemas/auth.password";

export const claimSchema = z
  .object({
    firstName: z.string().trim().min(1, "Tell us your first name").max(100),
    lastName: z.string().trim().max(100),
    userName: registerSchema.shape.userName,
    password: newPasswordSchema,
    confirmPassword: z.string(),
  })
  .refine((data) => data.password === data.confirmPassword, {
    path: ["confirmPassword"],
    message: "The passwords do not match",
  });

export type ClaimFormData = z.infer<typeof claimSchema>;

export type PasswordStrength = "weak" | "fair" | "strong";

const STRONG_LENGTH = 14;
const FAIR_LENGTH = 10;

/** A rough hint, not a rule: the server's rules are the ones in {@link newPasswordSchema}. */
export function passwordStrength(password: string): PasswordStrength {
  const classes = [/[a-z]/, /[A-Z]/, /\d/, /[^A-Za-z0-9]/].filter((re) => re.test(password)).length;
  if (password.length >= STRONG_LENGTH && classes >= 3) {
    return "strong";
  }
  if (password.length >= FAIR_LENGTH && classes >= 2) {
    return "fair";
  }
  return "weak";
}
