import { z } from "zod";

import { errorMessages } from "@/lib/errors";
import { normalizeDigits } from "@/lib/normalize";

/** The Persian text for a code. Throws at import if the catalogue lacks it, so a typo fails every test. */
function message(code: string): string {
  const text = errorMessages[code];
  if (text === undefined) {
    throw new Error(`No Persian message for ${code} in lib/errors.ts.`);
  }
  return text;
}

/** The years as typed («۸»), or `null` for an empty box; `NaN` for anything but a whole number. */
export function yearsOf(typed: string): number | null {
  const digits = normalizeDigits(typed).trim();
  if (digits === "") {
    return null;
  }
  return /^\d+$/.test(digits) ? Number(digits) : Number.NaN;
}

/**
 * The same limits as the API's TrainerRules and the member's phone check (BUSINESS_RULES.md §15).
 * Whether the phone is a real Iranian mobile, and whether another trainer has it, only the server
 * can say; the form shows those answers under the phone field.
 */
export const trainerSchema = z.object({
  fullName: z
    .string()
    .trim()
    .min(1, message("Trainers.FullNameRequired"))
    .max(200, message("Trainers.FullNameTooLong")),
  phoneNumber: z
    .string()
    .trim()
    .min(1, message("Members.PhoneRequired"))
    .max(30, message("Members.PhoneInvalid")),
  // The card the members see (§15 *A trainer's card*): every part may stay empty.
  title: z.string().trim().max(100, message("Trainers.TitleTooLong")),
  specialty: z.string().trim().max(300, message("Trainers.SpecialtyTooLong")),
  experienceYears: z.string().refine((typed) => {
    const years = yearsOf(typed);
    return years === null || (years >= 1 && years <= 70);
  }, message("Trainers.ExperienceYearsOutOfRange")),
  certificates: z.string().trim().max(500, message("Trainers.CertificatesTooLong")),
});

export type TrainerValues = z.infer<typeof trainerSchema>;
