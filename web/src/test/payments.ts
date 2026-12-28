import { fireEvent, screen, within } from "@testing-library/react";

import type { CancelPreview } from "@/features/payments/cancelledMoney";
import type { Payment, PaymentHistoryItem, PaymentMethod } from "@/features/payments/api";

import { json, type Handler } from "./mockApi";
import { activeSubscription } from "./subscriptions";

export const paymentOfActiveSubscription: Payment = {
  id: "0199a000-0000-7000-8000-0000000000d1",
  subscriptionId: activeSubscription.id,
  serviceChargeId: null,
  kind: "Payment",
  amount: 400000,
  method: "Cash",
  referenceNumber: null,
  paidAt: "2026-09-05T09:00:00Z",
  receivedByUserId: "0199a000-0000-7000-8000-000000000002",
  reason: null,
  targetNetPaid: 400000,
  targetPaymentStatus: "Partial",
  createdAt: "2026-09-05T09:00:00Z",
};

export const paymentHistoryItem: PaymentHistoryItem = {
  id: paymentOfActiveSubscription.id,
  targetKind: "Subscription",
  targetId: activeSubscription.id,
  subscriptionPlan: { durationDays: 30, totalSessions: 12, isSingleSession: false },
  serviceKind: null,
  serviceDescription: null,
  kind: "Payment",
  amount: 400000,
  method: "Cash",
  referenceNumber: null,
  paidAt: "2026-09-05T09:00:00Z",
  receivedByUserId: "0199a000-0000-7000-8000-000000000002",
  reason: null,
  createdAt: "2026-09-05T09:00:00Z",
  arrivedBy: null,
  neverReceived: false,
  canBeUndone: false,
  settlement: null,
};

/** One page of GET /api/members/{memberId}/payments. */
export function paymentsPage(items: PaymentHistoryItem[], totalCount = items.length): Response {
  return json(200, { items, page: 1, pageSize: 10, totalCount });
}

/** Where the money of something would go if it were cancelled now (BUSINESS_RULES.md §18). */
export function cancelPreview(preview: Partial<CancelPreview>): Record<string, Handler> {
  return {
    "GET /api/payments/cancel-preview": () =>
      json(200, {
        toWallet: 0,
        givenBack: 0,
        takenAtTheDesk: 0,
        paidTogether: [],
        toUndo: 0,
        alreadyOnWallet: 0,
        ...preview,
      }),
  };
}

/** Picks a payment method: every money form starts with none chosen (BUSINESS_RULES.md §5). */
export function pickMethod(
  scope: HTMLElement,
  method: PaymentMethod = "Cash",
  label = "روش پرداخت",
) {
  fireEvent.change(within(scope).getByLabelText(label), { target: { value: method } });
}

/** Answers "yes" in the "was the money received?" box every payment opens before it is sent. */
export async function confirmMoneyReceived() {
  const dialog = await screen.findByRole("dialog", { name: "آیا پول دریافت شد؟" });
  fireEvent.click(within(dialog).getByRole("button", { name: "بله، پول دریافت شد" }));
}
