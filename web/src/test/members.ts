import type { Member, MemberDebt } from "@/features/members/api";

import { json } from "./mockApi";

export const reza: Member = {
  id: "0199a000-0000-7000-8000-0000000000a1",
  fullName: "رضا احمدی",
  phoneNumber: "+989121234567",
  notes: "عضو قدیمی",
  birthDate: "1991-08-03",
  isActive: true,
  version: 5,
  createdAt: "2026-09-18T06:30:00Z",
  updatedAt: null,
  debt: 0,
  isFrozen: false,
  lastVisitWasSingleSession: false,
  planEnded: false,
  onFreePlan: false,
  walletBalance: 0,
  plan: null,
};

export const ali: Member = {
  id: "0199a000-0000-7000-8000-0000000000a2",
  fullName: "علی رضایی",
  phoneNumber: "+989351234567",
  notes: null,
  birthDate: "1988-01-20",
  isActive: false,
  version: 7,
  createdAt: "2026-09-17T08:00:00Z",
  updatedAt: null,
  debt: 0,
  isFrozen: false,
  lastVisitWasSingleSession: false,
  planEnded: false,
  onFreePlan: false,
  walletBalance: 0,
  plan: null,
};

/** One page of GET /api/members. */
export function membersPage(items: Member[], totalCount = items.length): Response {
  return json(200, { items, page: 1, pageSize: 50, totalCount });
}

/** GET /api/members/{id}/debt: the total and the items it is made of. */
export function memberDebt(items: MemberDebt["items"] = []): Response {
  return json(200, {
    total: items.reduce((sum, item) => sum + Number(item.outstanding), 0),
    items,
  });
}

type DebtItem = MemberDebt["items"][number];

/** One owed subscription in a debt breakdown. */
export function debtItem(overrides: Partial<DebtItem> = {}): DebtItem {
  return {
    kind: "Subscription",
    id: "0199a000-0000-7000-8000-0000000000b1",
    plan: { durationDays: 30, totalSessions: 12, isSingleSession: false },
    serviceKind: null,
    sale: null,
    startDate: "2026-09-01",
    endDate: "2026-09-30",
    price: 900000,
    netPaid: 300000,
    outstanding: 600000,
    cafeItems: [],
    ...overrides,
  };
}

/** One owed هوازی charge in a debt breakdown (BUSINESS_RULES.md §7 Gym services). */
export function serviceChargeDebtItem(overrides: Partial<DebtItem> = {}): DebtItem {
  return {
    kind: "ServiceCharge",
    id: "0199a000-0000-7000-8000-0000000000b2",
    plan: null,
    serviceKind: "Cardio",
    sale: null,
    startDate: "2026-09-18",
    endDate: null,
    price: 10000,
    netPaid: 0,
    outstanding: 10000,
    cafeItems: [],
    ...overrides,
  };
}

/** One cafe purchase left on the member's account (BUSINESS_RULES.md §8). */
export function cafeDebtItem(overrides: Partial<DebtItem> = {}): DebtItem {
  return {
    kind: "CafeOrder",
    id: "0199a000-0000-7000-8000-0000000000b4",
    plan: null,
    serviceKind: null,
    sale: null,
    startDate: "2026-09-18",
    endDate: null,
    price: 30000,
    netPaid: 0,
    outstanding: 30000,
    cafeItems: [
      {
        id: "0199a000-0000-7000-8000-0000000000c1",
        productId: "0199a000-0000-7000-8000-0000000000c2",
        productName: "آب معدنی",
        unitPrice: 15000,
        quantity: 2,
        lineTotal: 30000,
      },
    ],
    ...overrides,
  };
}

/** The query string the app sent, for asserting on Search, IsActive and Page. */
export function queryOf(request: Request): URLSearchParams {
  return new URL(request.url).searchParams;
}
