import type {
  AbsenceSmsEffect,
  AttendanceReport,
  FinancialPeriod,
  FinancialReport,
  FreePlans,
  MembersReport,
  NeedsAttention,
  Receivables,
  SubscriptionsSnapshot,
  TopCafeProduct,
} from "@/features/dashboard/api";

import { json } from "./mockApi";

const zero = { received: 0, refunded: 0, net: 0 };

const noMethods: FinancialPeriod["byMethod"] = [
  { method: "Card", money: zero },
  { method: "BankTransfer", money: zero },
  { method: "Online", money: zero },
  { method: "Cash", money: zero },
];

function period(overrides: Partial<FinancialPeriod>): FinancialPeriod {
  return {
    from: "2026-09-23",
    to: "2026-10-04",
    revenue: zero,
    bySource: [
      { source: "Membership", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      { source: "SingleSession", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      { source: "Cardio", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      { source: "Miscellaneous", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      { source: "Analysis", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      { source: "Other", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      { source: "Cafe", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
    ],
    byMethod: noMethods,
    receivedByMethod: noMethods,
    shopAndAnalysisByMethod: noMethods,
    otherByMethod: noMethods,
    byStaff: [],
    sales: 0,
    salesPaid: 0,
    salesOwed: 0,
    expenses: 0,
    expensesByCategory: [],
    netProfit: 0,
    ...overrides,
  };
}

/**
 * Revenue up 20٪ on the range before, expenses up too (bad news, in red), and a range before
 * with no cafe profit at all, where a percent would say nothing.
 */
export const financialReport: FinancialReport = {
  current: period({
    revenue: { received: 13000000, refunded: 1000000, net: 12000000 },
    // 12 plans and 4 single visits sold in the range; the cafe's orders are counted too, never shown.
    // The plans sold are worth more than was paid for them so far.
    bySource: [
      {
        source: "Membership",
        money: { received: 9000000, refunded: 0, net: 9000000 },
        sold: 12,
        soldAmount: 10800000,
        soldPaid: 9000000,
        soldOwed: 1800000,
      },
      {
        source: "SingleSession",
        money: { received: 600000, refunded: 0, net: 600000 },
        sold: 4,
        soldAmount: 600000,
        soldPaid: 600000,
        soldOwed: 0,
      },
      { source: "Cardio", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      {
        source: "Miscellaneous",
        money: { received: 1200000, refunded: 0, net: 1200000 },
        sold: 3,
        soldAmount: 1200000,
        soldPaid: 1200000,
        soldOwed: 0,
      },
      { source: "Analysis", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      { source: "Other", money: zero, sold: 0, soldAmount: 0, soldPaid: 0, soldOwed: 0 },
      {
        source: "Cafe",
        money: { received: 1200000, refunded: 0, net: 1200000 },
        sold: 30,
        soldAmount: 1200000,
        soldPaid: 1200000,
        soldOwed: 0,
      },
    ],
    byMethod: [
      { method: "Card", money: { received: 9000000, refunded: 0, net: 9000000 } },
      { method: "BankTransfer", money: zero },
      { method: "Online", money: zero },
      { method: "Cash", money: { received: 4000000, refunded: 1000000, net: 3000000 } },
    ],
    // The shop's 1,200,000 came by card: the gym's own card money is the rest.
    receivedByMethod: [
      { method: "Card", money: { received: 7800000, refunded: 0, net: 7800000 } },
      { method: "BankTransfer", money: zero },
      { method: "Online", money: zero },
      { method: "Cash", money: { received: 4000000, refunded: 1000000, net: 3000000 } },
    ],
    shopAndAnalysisByMethod: [
      { method: "Card", money: { received: 1200000, refunded: 0, net: 1200000 } },
      { method: "BankTransfer", money: zero },
      { method: "Online", money: zero },
      { method: "Cash", money: zero },
    ],
    // متفرقه's 300,000 came in cash, on a card of its own (task 6.5.36).
    otherByMethod: [
      { method: "Card", money: zero },
      { method: "BankTransfer", money: zero },
      { method: "Online", money: zero },
      { method: "Cash", money: { received: 300000, refunded: 0, net: 300000 } },
    ],
    byStaff: [
      {
        userId: "0199a000-0000-7000-8000-000000000002",
        fullName: "سارا رضایی",
        money: { received: 13000000, refunded: 1000000, net: 12000000 },
      },
    ],
    sales: 15000000,
    salesPaid: 13000000,
    salesOwed: 2000000,
    expenses: 5000000,
    expensesByCategory: [
      { categoryId: "0199a000-0000-7000-8000-0000000000a1", name: "اجاره", amount: 5000000 },
    ],
    netProfit: 7000000,
  }),
  previous: period({
    from: "2026-09-11",
    to: "2026-09-22",
    revenue: { received: 10000000, refunded: 0, net: 10000000 },
    expenses: 4000000,
    netProfit: 6000000,
    sales: 15000000,
  }),
  days: [
    { date: "2026-10-03", revenue: 5000000, expenses: 0 },
    { date: "2026-10-04", revenue: 7000000, expenses: 5000000 },
  ],
};

export const attendanceReport: AttendanceReport = {
  from: "2026-09-23",
  to: "2026-10-04",
  visits: 40,
  previousVisits: 50,
  members: 12,
  days: [{ date: "2026-10-04", visits: 40 }],
  byWeekday: ["Saturday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday"].map(
    (weekday) => ({
      weekday: weekday as AttendanceReport["byWeekday"][number]["weekday"],
      hours: Array.from({ length: 24 }, (_, hour) =>
        weekday === "Sunday" && hour === 18 ? 40 : 0,
      ),
    }),
  ),
};

/**
 * Five plans ended: three renewed, one still waiting, so the rate is 3 of 4. Six new people came
 * for a single visit: two bought a plan, two still have time, so that rate is 2 of 4.
 */
export const membersReport: MembersReport = {
  from: "2026-09-23",
  to: "2026-10-04",
  ended: 5,
  renewed: 3,
  waiting: 1,
  newMembers: 2,
  trials: 6,
  trialsConverted: 2,
  trialsWaiting: 2,
  days: [{ date: "2026-10-01", ended: 5, renewed: 3, waiting: 1, newMembers: 2 }],
};

export const topCafeProducts: TopCafeProduct[] = [
  {
    productId: "0199a000-0000-7000-8000-0000000000c1",
    name: "آب معدنی",
    quantity: 30,
    amount: 600000,
  },
];

export const receivables: Receivables = {
  total: 3500000,
  upTo7Days: 1000000,
  from8To30Days: 500000,
  over30Days: 2000000,
};

export const subscriptionsSnapshot: SubscriptionsSnapshot = {
  today: "2026-10-04",
  active: 42,
  frozen: 3,
  expiringSoon: 6,
  lowSessions: 4,
};

export const ali = {
  memberId: "0199a000-0000-7000-8000-0000000000d1",
  fullName: "علی محمدی",
  phoneNumber: "+989121234567",
};

export const needsAttention: NeedsAttention = {
  today: "2026-10-04",
  runningOut: [{ ...ali, sessionsLeft: 0, endDate: "2026-10-06" }],
  left: [],
  absent: [],
  oldDebts: [{ ...ali, owed: 2000000, oldestSaleOn: "2026-08-20" }],
  oldDebtWithoutMember: 0,
  payablesDue: [],
  refundsToSend: [],
  signInCodeLimitReached: false,
};

/**
 * Five absence SMS: two members came back (after 0 and 3 days), one is still waiting, one did not
 * come, and one plan ended inside the window, so the rate is 2 of 3. Two Jalali months: مهر's
 * four and شهریور's one.
 */
export const absenceSmsEffect: AbsenceSmsEffect = {
  from: "2026-09-12",
  to: "2026-10-04",
  sent: 5,
  cameBack: 2,
  waiting: 1,
  didNotComeBack: 1,
  notMeasurable: 1,
  averageDaysToComeBack: 1.5,
  cameBackByDay: [1, 0, 0, 1, 0, 0],
  costToman: 675,
  costPerReturnToman: 338,
  messages: [
    {
      notificationId: "0199a000-0000-7000-8000-0000000000e1",
      memberId: ali.memberId,
      fullName: ali.fullName,
      sentOn: "2026-10-01",
      outcome: "CameBack",
      daysToComeBack: 0,
      daysLeft: null,
    },
    {
      notificationId: "0199a000-0000-7000-8000-0000000000e2",
      memberId: "0199a000-0000-7000-8000-0000000000d2",
      fullName: "مریم احمدی",
      sentOn: "2026-09-25",
      outcome: "CameBack",
      daysToComeBack: 3,
      daysLeft: null,
    },
    {
      notificationId: "0199a000-0000-7000-8000-0000000000e3",
      memberId: "0199a000-0000-7000-8000-0000000000d3",
      fullName: "رضا کریمی",
      sentOn: "2026-10-03",
      outcome: "Waiting",
      daysToComeBack: null,
      daysLeft: 3,
    },
    {
      notificationId: "0199a000-0000-7000-8000-0000000000e4",
      memberId: "0199a000-0000-7000-8000-0000000000d4",
      fullName: "زهرا رضایی",
      sentOn: "2026-09-12",
      outcome: "DidNotComeBack",
      daysToComeBack: null,
      daysLeft: null,
    },
    {
      notificationId: "0199a000-0000-7000-8000-0000000000e5",
      memberId: "0199a000-0000-7000-8000-0000000000d5",
      fullName: "حسن نوری",
      sentOn: "2026-09-28",
      outcome: "NotMeasurable",
      daysToComeBack: null,
      daysLeft: null,
    },
  ],
};

/**
 * One free plan given in the range (BUSINESS_RULES.md §12 *Free plans*, task 6.5.39): 3 of its 12
 * sessions used, ending 1405/09/07.
 */
export const freePlans: FreePlans = {
  from: "2026-09-23",
  to: "2026-10-04",
  plans: [
    {
      subscriptionId: "0199a000-0000-7000-8000-0000000000f9",
      memberId: "0199a000-0000-7000-8000-0000000000d9",
      fullName: "سارا امینی",
      phoneNumber: "+989121112233",
      totalSessions: 12,
      usedSessions: 3,
      startDate: "2026-10-14",
      endDate: "2026-11-27",
      status: "Active",
      reason: "بستگان درجه یک",
      givenAt: "2026-10-14T07:00:00Z",
    },
  ],
};

/** Every report the dashboard asks for, answering with the figures above. */
export const reportHandlers = {
  "GET /api/reports/financial": () => json(200, financialReport),
  "GET /api/reports/attendance": () => json(200, attendanceReport),
  "GET /api/reports/members": () => json(200, membersReport),
  "GET /api/reports/free-plans": () => json(200, freePlans),
  "GET /api/reports/absence-sms": () => json(200, absenceSmsEffect),
  "GET /api/reports/cafe-products": () => json(200, topCafeProducts),
  "GET /api/reports/receivables": () => json(200, receivables),
  "GET /api/reports/subscriptions": () => json(200, subscriptionsSnapshot),
  "GET /api/reports/needs-attention": () => json(200, needsAttention),
};
