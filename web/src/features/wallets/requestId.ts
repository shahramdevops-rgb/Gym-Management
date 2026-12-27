import { hasCode, useRequestId } from "@/lib/useRequestId";

/** What a key is for; each kind has its own, so a charge never answers for a giving back. */
export type WalletRequestKind = "charge" | "withdrawal";

/** The key of a charge or a giving back (BUSINESS_RULES.md §18 *Charging it*), one per member. */
export function useWalletRequest(kind: WalletRequestKind, memberId: string) {
  return useRequestId(`gym.wallet.${kind}.${memberId}`);
}

/** The API's answer to the second of two: the first one was written, only its answer was lost. */
export function isAlreadyEntered(problem: unknown): boolean {
  return hasCode(problem, "Wallet.AlreadyEntered");
}

/** The first one was written, but with another amount or method than what the form now says. */
export function isAlreadyEnteredDifferently(problem: unknown): boolean {
  return hasCode(problem, "Wallet.AlreadyEnteredDifferently");
}
