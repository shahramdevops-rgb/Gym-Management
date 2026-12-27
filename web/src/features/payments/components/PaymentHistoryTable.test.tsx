import { render, screen, within } from "@testing-library/react";

import { formatMoney } from "@/lib/format";

import type { PaymentHistoryItem } from "../api";
import { PaymentHistoryTable } from "./PaymentHistoryTable";

/**
 * The "بابت" column names what each payment went against. Cafe payments joined the member's
 * history in task 7.3; before that the table read anything that was not a service charge as a
 * subscription, so a cafe row would have shown a blank plan name.
 */
describe("PaymentHistoryTable", () => {
  function payment(overrides: Partial<PaymentHistoryItem>): PaymentHistoryItem {
    return {
      id: crypto.randomUUID(),
      targetKind: "Subscription",
      targetId: crypto.randomUUID(),
      subscriptionPlan: null,
      serviceKind: null,
      serviceDescription: null,
      kind: "Payment",
      amount: "15000",
      method: "Cash",
      referenceNumber: null,
      paidAt: "2026-09-26T08:00:00Z",
      receivedByUserId: crypto.randomUUID(),
      reason: null,
      createdAt: "2026-09-26T08:00:00Z",
      arrivedBy: null,
      neverReceived: false,
      canBeUndone: false,
      settlement: null,
      ...overrides,
    };
  }

  it("labels each kind of target", () => {
    render(
      <PaymentHistoryTable
        payments={[
          payment({
            targetKind: "Subscription",
            subscriptionPlan: { durationDays: 30, totalSessions: 12, isSingleSession: false },
          }),
          payment({ targetKind: "ServiceCharge", serviceKind: "Cardio" }),
          payment({ targetKind: "CafeOrder" }),
        ]}
      />,
    );

    expect(screen.getByText("۱۲ جلسه - ۳۰ روزه")).toBeInTheDocument();
    expect(screen.getByText("هوازی")).toBeInTheDocument();
    expect(screen.getByText("کافه")).toBeInTheDocument();
  });

  it("tells a wallet's charge and its giving back from what was paid from it", () => {
    render(
      <PaymentHistoryTable
        payments={[
          payment({ targetKind: "Wallet", amount: 500000, method: "Card" }),
          payment({
            targetKind: "Wallet",
            kind: "Refund",
            amount: 70000,
            method: "Cash",
            reason: "انصراف عضو",
          }),
          payment({ targetKind: "CafeOrder", amount: 30000, method: "Wallet" }),
        ]}
      />,
    );

    // Money on no item: named as the wallet's own movement, with the method it came or went by.
    const charge = screen.getByText("شارژ کیف پول").closest("tr")!;
    expect(charge).toHaveTextContent("پرداخت");
    expect(charge).toHaveTextContent("کارت");
    expect(charge).toHaveTextContent(formatMoney(500000));
    const givenBack = screen.getByText("پس دادن موجودی کیف پول").closest("tr")!;
    expect(givenBack).toHaveTextContent("استرداد");
    expect(givenBack).toHaveTextContent("نقدی");
    // Paid from it: the item is what the money was for, the wallet is only how.
    const fromIt = screen.getByText("کافه").closest("tr")!;
    expect(within(fromIt).getByText("کیف پول")).toBeInTheDocument();
  });

  it("puts the rows of one settlement under one heading with the whole amount", () => {
    const settlement = { id: crypto.randomUUID(), total: 450000, itemCount: 2 };
    render(
      <PaymentHistoryTable
        payments={[
          payment({ targetKind: "CafeOrder", amount: 50000, method: "Card", settlement }),
          payment({
            targetKind: "ServiceCharge",
            serviceKind: "Cardio",
            amount: 400000,
            method: "Card",
            settlement,
          }),
          payment({ targetKind: "CafeOrder", amount: 20000, method: "Cash" }),
        ]}
      />,
    );

    const heading = screen.getByText("تسویه یکجا").closest("tr")!;
    expect(within(heading).getByText("(۲ قلم)")).toBeInTheDocument();
    expect(within(heading).getByText(formatMoney(450000))).toBeInTheDocument();
    expect(within(heading).getByText("کارت")).toBeInTheDocument();
    // The method is said once, on the heading; the payment on its own keeps its own row.
    expect(screen.getAllByText("کارت")).toHaveLength(1);
    expect(screen.getByText("هوازی").closest("tr")).toHaveTextContent(formatMoney(400000));
    expect(screen.getByText("نقدی").closest("tr")).toHaveTextContent(formatMoney(20000));
  });
});
