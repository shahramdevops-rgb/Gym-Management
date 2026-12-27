import type { Attendance, CurrentlyInside } from "@/features/attendance/api";
import type { ServiceCharge } from "@/features/serviceCharges/api";

import { json } from "./mockApi";

const subscriptionId = "0199a000-0000-7000-8000-0000000000d1";
const lockerId = "0199a000-0000-7000-8000-0000000000e1";

export function openVisit(memberId: string): Attendance {
  return {
    id: "0199a000-0000-7000-8000-0000000000c1",
    memberId,
    subscriptionId,
    guestName: null,
    lockerId,
    lockerNumber: 3,
    usesReservePlace: false,
    isCardioOnly: false,
    isBirthdayVisit: false,
    checkedInAt: "2026-09-18T07:00:00Z",
    checkedOutAt: null,
    cancelledAt: null,
    autoClosedAt: null,
    createdAt: "2026-09-18T07:00:00Z",
    serviceCharges: [],
    memberDebt: 0,
    paidFromWallet: 0,
  };
}

/** A هوازی charge on a visit: unpaid and still editable unless a caller says otherwise. */
export function cardioCharge(
  attendance: Attendance,
  overrides: Partial<ServiceCharge> = {},
): ServiceCharge {
  return {
    id: "0199a000-0000-7000-8000-0000000000f1",
    memberId: attendance.memberId,
    attendanceId: attendance.id,
    kind: "Cardio",
    description: null,
    quantity: null,
    unitPrice: null,
    amount: 10000,
    chargedOn: "2026-09-18",
    recordedByUserId: "0199a000-0000-7000-8000-000000000002",
    voidedAt: null,
    voidReason: null,
    netPaid: 0,
    paidOnline: 0,
    paymentStatus: "Unpaid",
    canChangeAmount: attendance.checkedOutAt === null,
    createdAt: "2026-09-18T07:05:00Z",
    ...overrides,
  };
}

export function openVisitNoLocker(memberId: string): Attendance {
  return {
    ...openVisit(memberId),
    id: "0199a000-0000-7000-8000-0000000000c2",
    lockerId: null,
    lockerNumber: null,
    usesReservePlace: true,
  };
}

export function closedVisit(memberId: string): Attendance {
  return {
    ...openVisit(memberId),
    id: "0199a000-0000-7000-8000-0000000000c3",
    checkedOutAt: "2026-09-18T08:00:00Z",
  };
}

export function cancelledVisit(memberId: string): Attendance {
  return {
    ...openVisit(memberId),
    id: "0199a000-0000-7000-8000-0000000000c4",
    checkedOutAt: "2026-09-18T07:10:00Z",
    cancelledAt: "2026-09-18T07:10:00Z",
  };
}

export function autoClosedVisit(memberId: string): Attendance {
  return {
    ...openVisit(memberId),
    id: "0199a000-0000-7000-8000-0000000000c5",
    checkedOutAt: "2026-09-18T23:00:00Z",
    autoClosedAt: "2026-09-18T23:00:00Z",
  };
}

/** One page of GET /api/members/{memberId}/attendance. */
export function attendanceHistoryPage(items: Attendance[], totalCount = items.length): Response {
  return json(200, { items, page: 1, pageSize: 10, totalCount });
}

/**
 * One row of the board. The subscription values default to a comfortable limited subscription —
 * plenty of sessions, expiry far away — so a test that cares about the low or expiring markers
 * has to ask for them, and every other test is unaffected by them.
 */
export function insideRow(
  memberFullName: string,
  attendance: Attendance,
  subscription: Partial<
    Pick<
      CurrentlyInside,
      | "subscriptionId"
      | "totalSessions"
      | "usedSessions"
      | "remainingSessions"
      | "subscriptionEndDate"
      | "isSingleSession"
      | "isFreePlan"
      | "cafeOrders"
      | "memberBirthDate"
      | "hasQueuedRenewal"
    >
  > = {},
): CurrentlyInside {
  return {
    attendanceId: attendance.id,
    memberId: attendance.memberId,
    memberFullName,
    guestName: null,
    lockerId: attendance.lockerId,
    lockerNumber: attendance.lockerNumber,
    usesReservePlace: attendance.usesReservePlace,
    isCardioOnly: attendance.isCardioOnly,
    isBirthdayVisit: attendance.isBirthdayVisit,
    checkedInAt: attendance.checkedInAt,
    subscriptionId: "0199a000-0000-7000-8000-0000000000d1",
    totalSessions: 12,
    usedSessions: 4,
    remainingSessions: 8,
    subscriptionEndDate: "2026-12-31",
    isSingleSession: false,
    isFreePlan: false,
    serviceCharges: attendance.serviceCharges,
    cafeOrders: [],
    memberBirthDate: null,
    hasQueuedRenewal: false,
    ...subscription,
  };
}

/** One page of GET /api/attendance/currently-inside. */
export function currentlyInsidePage(items: CurrentlyInside[], totalCount = items.length): Response {
  return json(200, { items, page: 1, pageSize: 20, totalCount });
}

/**
 * `GET /api/attendance/today-by-hour`: 24 hours, empty unless given, as the API always sends them.
 * With no hours given, nothing has happened and the chart says so.
 */
export function todayByHour(
  filled: Partial<Record<number, { today?: number; average?: number }>> = {},
  { date = "2026-09-30", daysAveraged = 4 }: { date?: string; daysAveraged?: number } = {},
): Response {
  const hours = Array.from({ length: 24 }, (_, hour) => ({
    hour,
    today: filled[hour]?.today ?? 0,
    average: filled[hour]?.average ?? 0,
  }));
  return json(200, { date, daysAveraged, hours });
}

/** A guest's open visit on locker 3 (BUSINESS_RULES.md §7 *Guest visit*): a name, no member, no plan. */
export function guestVisit(
  guestName = "مریم احمدی",
  overrides: Partial<Attendance> = {},
): Attendance {
  return {
    ...openVisit(""),
    id: "0199a000-0000-7000-8000-0000000000c9",
    memberId: null,
    subscriptionId: null,
    guestName,
    ...overrides,
  };
}

/** A guest's row on the board: no member, no subscription, and the cafe orders given. */
export function guestInsideRow(
  attendance: Attendance,
  cafeOrders: CurrentlyInside["cafeOrders"] = [],
): CurrentlyInside {
  return {
    ...insideRow("", attendance),
    memberId: null,
    memberFullName: null,
    guestName: attendance.guestName,
    subscriptionId: null,
    totalSessions: null,
    usedSessions: null,
    remainingSessions: null,
    subscriptionEndDate: null,
    cafeOrders,
  };
}
