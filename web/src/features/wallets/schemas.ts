import type { DefaultValues } from "react-hook-form";
import { z } from "zod";

import {
  amountProblem,
  emptyRegisterPaymentValues,
  registerPaymentSchema,
} from "@/features/payments/schemas";
import { errorMessages } from "@/lib/errors";
import { formatMoney } from "@/lib/format";
import { addMoney, normalizeMoney, subtractMoney } from "@/lib/money";

import type { WalletSettings } from "./api";
import { walletShare } from "./automatic";

/** The Persian text for a code. Throws at import if the catalogue lacks it, so a typo fails every test. */
function message(code: string): string {
  const text = errorMessages[code];
  if (text === undefined) {
    throw new Error(`No Persian message for ${code} in lib/errors.ts.`);
  }
  return text;
}

function isMore(left: string | number, right: string | number): boolean {
  return subtractMoney(right, left).startsWith("-");
}

/**
 * The most a wallet may hold today: what the Owner set, or the price of the largest plan where the
 * prices have gone past it since (BUSINESS_RULES.md §18 *The limits*).
 */
export function maxBalanceNow(settings: WalletSettings): string | null {
  const { maxBalance, largestPlanPrice } = settings;
  if (maxBalance === null) {
    return null;
  }

  return String(
    largestPlanPrice !== null && isMore(largestPlanPrice, maxBalance)
      ? largestPlanPrice
      : maxBalance,
  );
}

/**
 * Why this charge is refused, in Persian, or null when it may go on. The API holds the same limits;
 * asked here first, so the desk hears it before it is asked about the money. What the charge pays of a
 * debt at once does not stay on the wallet, so the most it may hold is not asked about that.
 */
export function chargeProblem(
  amount: string,
  { balance, payableDebt }: { balance: string; payableDebt: string },
  settings: WalletSettings,
): string | null {
  const charge = normalizeMoney(amount);
  if (settings.minCharge !== null && isMore(settings.minCharge, charge)) {
    return message("Wallet.ChargeTooSmall");
  }
  if (settings.maxCharge !== null && isMore(charge, settings.maxCharge)) {
    return message("Wallet.ChargeTooLarge");
  }

  const most = maxBalanceNow(settings);
  return most !== null && isMore(walletShare(payableDebt, addMoney(balance, charge)).left, most)
    ? message("Wallet.BalanceTooLarge")
    : null;
}

/** «هر بار از … تا …؛ موجودی تا …», under the amount, so the desk need not learn it from a refusal. */
export function chargeLimitsText(settings: WalletSettings): string | null {
  const most = maxBalanceNow(settings);
  if (settings.minCharge === null || settings.maxCharge === null || most === null) {
    return null;
  }

  return `هر بار از ${formatMoney(settings.minCharge)} تا ${formatMoney(settings.maxCharge)}؛ موجودی حداکثر ${formatMoney(most)}.`;
}

const withdrawValuesSchema = registerPaymentSchema.extend({
  reason: z
    .string()
    .trim()
    .min(1, "دلیل پس دادن موجودی را وارد کنید.")
    .max(500, message("Payments.RefundReasonTooLong")),
  isDeskMistake: z.boolean(),
});

export type WithdrawValues = z.infer<typeof withdrawValuesSchema>;

/**
 * Money given back from a wallet: a payment's boxes, and why. One that was ever charged online is
 * given back by bank transfer alone, with its tracking number, unless the desk puts its own mistake
 * right (BUSINESS_RULES.md §18 *Money back*).
 */
export function withdrawSchema(wasChargedOnline: boolean) {
  return withdrawValuesSchema.superRefine((values, context) => {
    if (wasChargedOnline && !values.isDeskMistake && values.referenceNumber.trim() === "") {
      context.addIssue({
        code: "custom",
        path: ["referenceNumber"],
        message: message("Wallet.TrackingNumberRequired"),
      });
    }
  });
}

export function emptyWithdrawValues(
  balance: string,
  wasChargedOnline: boolean,
): DefaultValues<WithdrawValues> {
  return {
    ...emptyRegisterPaymentValues,
    amount: balance.replace(/\.00$/, ""),
    reason: "",
    isDeskMistake: false,
    ...(wasChargedOnline && { method: "BankTransfer" }),
  };
}

const limitNames = ["minCharge", "maxCharge", "maxBalance"] as const;

/**
 * The settings card. The limits may stay empty while the switch is off; switched on, each is needed
 * (§18). An amount typed is checked either way, and none may go past the next.
 */
export const walletSettingsSchema = z
  .object({
    isEnabled: z.boolean(),
    isOnlineEnabled: z.boolean(),
    minCharge: z.string(),
    maxCharge: z.string(),
    maxBalance: z.string(),
  })
  .superRefine((values, context) => {
    let complete = true;
    for (const name of limitNames) {
      const empty = normalizeMoney(values[name]).trim() === "";
      const problem = empty
        ? values.isEnabled
          ? "برای روشن کردن، این مبلغ را وارد کنید."
          : null
        : amountProblem(values[name]);
      complete &&= !empty && problem === null;
      if (problem !== null) {
        context.addIssue({ code: "custom", path: [name], message: problem });
      }
    }
    if (!complete) {
      return;
    }

    if (isMore(values.minCharge, values.maxCharge)) {
      context.addIssue({
        code: "custom",
        path: ["minCharge"],
        message: message("Wallet.MinChargeAboveMax"),
      });
    }
    if (isMore(values.maxCharge, values.maxBalance)) {
      context.addIssue({
        code: "custom",
        path: ["maxCharge"],
        message: message("Wallet.MaxChargeAboveMaxBalance"),
      });
    }
  });

export type WalletSettingsValues = z.infer<typeof walletSettingsSchema>;
