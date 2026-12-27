import { fireEvent, screen, within } from "@testing-library/react";

import type { WalletMovement, WalletSettings } from "@/features/wallets/api";

import { json, walletSettingsOff, type Handler } from "./mockApi";

/** The wallet switched on, with the limits a gym might set (BUSINESS_RULES.md §18). */
export const walletOn: WalletSettings = {
  ...walletSettingsOff,
  isEnabled: true,
  minCharge: 100000,
  maxCharge: 3000000,
  maxBalance: 5000000,
  isUsed: true,
  version: 4,
};

/** Switched off again after it was used: no new charge, but what is there is still spent. */
export const walletOffAgain: WalletSettings = { ...walletOn, isEnabled: false, version: 5 };

/** What the screens of one member ask about their wallet. */
export function walletHandlers(
  memberId: string,
  balance: number,
  settings: WalletSettings = walletOn,
  wasChargedOnline = false,
  payableDebt = 0,
): Record<string, Handler> {
  return {
    "GET /api/wallet-settings": () => json(200, settings),
    [`GET /api/members/${memberId}/wallet`]: () =>
      json(200, { balance, payableDebt, wasChargedOnline }),
  };
}

/** Newest first: a cancelled plan's money back, a هوازی paid, and the charge before both. */
export const walletMovements: WalletMovement[] = [
  {
    id: "m3",
    kind: "Returned",
    amount: 200000,
    balanceAfter: 700000,
    targetKind: "Subscription",
    targetId: "s1",
    subscriptionPlan: { durationDays: 30, totalSessions: 12, isSingleSession: false },
    serviceKind: null,
    method: "Wallet",
    arrivedBy: null,
    referenceNumber: null,
    paidAt: "2026-09-18T09:00:00Z",
    receivedByUserId: null,
    reason: "انصراف عضو",
  },
  {
    id: "m2",
    kind: "Spent",
    amount: 60000,
    balanceAfter: 500000,
    targetKind: "ServiceCharge",
    targetId: "c1",
    subscriptionPlan: null,
    serviceKind: "Cardio",
    method: "Wallet",
    arrivedBy: null,
    referenceNumber: null,
    paidAt: "2026-09-17T09:00:00Z",
    receivedByUserId: null,
    reason: null,
  },
  {
    id: "m1",
    kind: "Charge",
    amount: 560000,
    balanceAfter: 560000,
    targetKind: "Wallet",
    targetId: "a1",
    subscriptionPlan: null,
    serviceKind: null,
    method: "Card",
    arrivedBy: null,
    referenceNumber: "889911",
    paidAt: "2026-09-16T09:00:00Z",
    receivedByUserId: null,
    reason: null,
  },
];

/** Answers "yes" to the question a payment from the wallet asks, and gives back what it said. */
export async function confirmFromWallet(): Promise<string> {
  const dialog = await screen.findByRole("dialog", { name: "از کیف پول کم شود؟" });
  const text = dialog.textContent ?? "";
  fireEvent.click(within(dialog).getByRole("button", { name: "بله، از کیف پول کم شود" }));

  return text;
}
