import type { MemberDebtItem } from "@/features/members/api";
import { errorMessage } from "@/lib/errors";
import { normalizeMoney, subtractMoney } from "@/lib/money";

import type { PaymentMethod } from "./api";

/**
 * Paying a member's item from their wallet (BUSINESS_RULES.md §18): the same payment forms as ever,
 * with «کیف پول» as one more method. What those forms share about it is here.
 */

/** The refusals of a payment from a wallet, each on the box it is about (`applyServerErrors`). */
export const walletCodeFields = {
  "Wallet.NotEnoughBalance": "amount",
  "Wallet.CannotPayForThis": "method",
  "Wallet.OnlyForMembers": "method",
} as const;

/**
 * Why this amount cannot come off the wallet, in Persian, or null when it can. The API holds the
 * same rule; asked here first, so the desk hears it before the question about the money.
 */
export function walletProblem(
  method: PaymentMethod,
  amount: string,
  balance: string | null,
): string | null {
  if (method !== "Wallet") {
    return null;
  }

  return subtractMoney(balance ?? "0", normalizeMoney(amount)).startsWith("-")
    ? errorMessage({ code: "Wallet.NotEnoughBalance" })
    : null;
}

/**
 * The width of «روش پرداخت» in a row of boxes. Wider with a wallet in it, so the balance is read in
 * the closed list too.
 */
export function paymentMethodWidth(balance: string | null): string {
  return balance === null ? "w-36" : "w-60";
}

/** What a wallet may pay for (§18): a plan, a single visit, هوازی and the cafe. */
export function isPaidFromWallet(item: MemberDebtItem): boolean {
  switch (item.kind) {
    case "Subscription":
    case "CafeOrder":
      return true;
    case "ServiceCharge":
      return item.serviceKind === "Cardio";
    // A wallet is never owed.
    case "Wallet":
      return false;
  }
}
