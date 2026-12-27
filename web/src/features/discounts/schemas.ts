import { z } from "zod";

import { parseWholeNumber } from "@/features/subscriptions/schemas";
import { errorMessages } from "@/lib/errors";
import { gymToday } from "@/lib/format";
import { normalizeMoney } from "@/lib/money";
import { normalizeInput } from "@/lib/normalize";

import type { DiscountCodeInput } from "./api";

/** The Persian text for a code. Throws at import if the catalogue lacks it, so a typo fails every test. */
function message(code: string): string {
  const text = errorMessages[code];
  if (text === undefined) {
    throw new Error(`No Persian message for ${code} in lib/errors.ts.`);
  }
  return text;
}

/** BUSINESS_RULES.md §3 *Discount codes*, mirroring DiscountCode. */
const maxAmount = 100_000_000;
const maxMaxUses = 100_000;

/** As the server keeps it: capitals, English digits. */
export const normalizeCode = (text: string) => normalizeInput(text).toUpperCase();

/**
 * A new code as typed. The percentage and the amount have a box each, since an amount is typed with its
 * thousands separated and read back in words; only the one the kind names is asked for.
 */
export const discountCodeSchema = z
  .object({
    code: z
      .string()
      .refine(
        (text) => /^[A-Z0-9]{3,20}$/.test(normalizeCode(text)),
        message("Discounts.CodeInvalid"),
      ),
    kind: z.enum(["Percent", "Amount"]),
    percent: z.string(),
    amount: z.string(),
    lastDay: z
      .string()
      .min(1, "آخرین روز کد را انتخاب کنید.")
      .refine((iso) => iso === "" || iso >= gymToday(), message("Discounts.LastDayInPast")),
    maxUses: z.string().refine((text) => {
      const uses = parseWholeNumber(text);
      return text.trim() === "" || (uses !== null && uses >= 1 && uses <= maxMaxUses);
    }, message("Discounts.MaxUsesInvalid")),
  })
  .superRefine((values, context) => {
    if (values.kind === "Percent") {
      const percent = parseWholeNumber(values.percent);
      if (percent === null || percent < 1 || percent > 99) {
        context.addIssue({
          code: "custom",
          path: ["percent"],
          message: message("Discounts.PercentInvalid"),
        });
      }
      return;
    }

    const amount = normalizeMoney(values.amount);
    if (!/^\d+$/.test(amount) || Number(amount) < 1 || Number(amount) > maxAmount) {
      context.addIssue({
        code: "custom",
        path: ["amount"],
        message: message("Discounts.AmountInvalid"),
      });
    }
  });

export type DiscountCodeValues = z.infer<typeof discountCodeSchema>;

export const emptyDiscountCodeValues: DiscountCodeValues = {
  code: "",
  kind: "Percent",
  percent: "",
  amount: "",
  lastDay: "",
  maxUses: "",
};

export function toInput(
  values: DiscountCodeValues,
  memberId: string | undefined,
): DiscountCodeInput {
  return {
    code: normalizeCode(values.code),
    kind: values.kind,
    // The schema has already checked each parses.
    value:
      values.kind === "Percent" ? parseWholeNumber(values.percent)! : normalizeMoney(values.amount),
    lastDay: values.lastDay,
    maxUses: parseWholeNumber(values.maxUses),
    memberId: memberId ?? null,
  };
}
