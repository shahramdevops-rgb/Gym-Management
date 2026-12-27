import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";

import type { ReportRange } from "./range";

export type FinancialReport = components["schemas"]["FinancialReportResponse"];
export type FinancialPeriod = components["schemas"]["FinancialPeriodResponse"];
export type RevenueSource = components["schemas"]["RevenueSource"];
export type AttendanceReport = components["schemas"]["AttendanceReportResponse"];
export type MembersReport = components["schemas"]["MembersReportResponse"];
export type TopCafeProduct = components["schemas"]["TopCafeProductResponse"];
export type Receivables = components["schemas"]["ReceivablesResponse"];
export type SubscriptionsSnapshot = components["schemas"]["SubscriptionsSnapshotResponse"];
export type NeedsAttention = components["schemas"]["NeedsAttentionResponse"];
export type RefundToSend = components["schemas"]["RefundToSendResponse"];
export type AbsenceSmsEffect = components["schemas"]["AbsenceSmsEffectResponse"];
export type AbsenceSmsMessage = components["schemas"]["AbsenceSmsMessageResponse"];
export type AbsenceSmsOutcome = components["schemas"]["AbsenceSmsOutcome"];
export type TodaySummary = components["schemas"]["TodaySummaryResponse"];
export type FreePlans = components["schemas"]["FreePlansResponse"];
export type FreePlan = components["schemas"]["FreePlanResponse"];

/**
 * The numbers the reports judge by. The API owns them (`ReportThresholds`); this copy only lets
 * the dashboard say which rule put someone on a list.
 */
export const reportThresholds = {
  lowSessions: 3,
  expiringWithinDays: 5,
  absentDays: 10,
  /** Both "left in the last 30 days" and "an old debt" (§12 *Needs attention*). */
  windowDays: 30,
  /** A pending cheque or instalment is shown this many days before its date (§9 *Cheques and instalments*). */
  payableDueWithinDays: 7,
  /** A member who comes within this many days of the absence SMS came back (§12 *The absence SMS's effect*). */
  absenceSmsWindowDays: 5,
  /** «فهرست نام‌ها» of «اثر پیامک غیبت» shows this many days back, today included, so it stays short. */
  absenceSmsListDays: 30,
} as const;

/**
 * The order the dashboard lists the sources in: the API's, with the cafe moved above فروشگاه
 * (asked by the developer, 1405/07/13). The API keeps its own order for every other reader.
 */
export const revenueSourceOrder: RevenueSource[] = [
  "Membership",
  "SingleSession",
  "Cardio",
  "Cafe",
  "Miscellaneous",
  "Analysis",
  "Other",
  // Drawn only when there is something to draw (§18): see `bySourceItems` on the dashboard.
  "WalletCharge",
];

/**
 * The sources whose bar says how many were sold in the range (asked by the developer,
 * 1405/07/13): plans sold matter more to the Owner than new members. What one of them is called.
 */
export const soldCountNouns: Partial<Record<RevenueSource, string>> = {
  Membership: "پلن",
  SingleSession: "تک‌جلسه",
};

/** The sources in the API's own order, and their names on screen (§12 *Financial report*, §18). */
export const revenueSourceLabels: Record<RevenueSource, string> = {
  Membership: "پلن",
  SingleSession: "تک‌جلسه‌ای",
  Cardio: "هوازی",
  Miscellaneous: "فروشگاه",
  Analysis: "آنالیز",
  Other: "متفرقه",
  Cafe: "بوفه",
  WalletCharge: "شارژ کیف پول",
};

/**
 * Query keys. Reports change whenever money or a visit is recorded anywhere, so nothing here is
 * invalidated by hand: each one is fetched again when the dashboard opens (the default
 * `staleTime` of 0). The one exception is written from the dashboard itself
 * (`useRecordRefundSent`).
 */
export const reportKeys = {
  all: ["reports"] as const,
  financial: (range: ReportRange) => [...reportKeys.all, "financial", range] as const,
  attendance: (range: ReportRange) => [...reportKeys.all, "attendance", range] as const,
  members: (range: ReportRange) => [...reportKeys.all, "members", range] as const,
  freePlans: (range: ReportRange) => [...reportKeys.all, "free-plans", range] as const,
  absenceSms: () => [...reportKeys.all, "absence-sms"] as const,
  cafeProducts: (range: ReportRange) => [...reportKeys.all, "cafe-products", range] as const,
  receivables: () => [...reportKeys.all, "receivables"] as const,
  /** What all the wallets hold together (§18). */
  walletsHeld: () => [...reportKeys.all, "wallets"] as const,
  subscriptions: () => [...reportKeys.all, "subscriptions"] as const,
  needsAttention: () => [...reportKeys.all, "needs-attention"] as const,
  today: () => [...reportKeys.all, "today"] as const,
};

function rangeQuery(range: ReportRange) {
  return { params: { query: { From: range.from, To: range.to } } };
}

interface RangeOptions {
  /** False while the range is one the API would refuse, or there is nothing to ask about. */
  enabled: boolean;
}

/** Money of the range and of the range before it, and day by day (§12 *Financial report*). */
export function useFinancialReport(range: ReportRange, { enabled }: RangeOptions) {
  return useQuery({
    queryKey: reportKeys.financial(range),
    enabled,
    // A new range keeps the old figures on screen until its own arrive, instead of a blank page.
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/financial", rangeQuery(range));
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Members' visits of the range, by day and by weekday × hour (§12 *Operational reports*). */
export function useAttendanceReport(range: ReportRange, { enabled }: RangeOptions) {
  return useQuery({
    queryKey: reportKeys.attendance(range),
    enabled,
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/attendance", rangeQuery(range));
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Renewals and new members of the range, day by day (§12 *Operational reports*). */
export function useMembersReport(range: ReportRange, { enabled }: RangeOptions) {
  return useQuery({
    queryKey: reportKeys.members(range),
    enabled,
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/members", rangeQuery(range));
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/**
 * The free plans the Owner gave in the range, newest first (§12 *Free plans*, task 6.5.39): left
 * out of every other figure of the page, so they are listed on their own.
 */
export function useFreePlans(range: ReportRange, { enabled }: RangeOptions) {
  return useQuery({
    queryKey: reportKeys.freePlans(range),
    enabled,
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/free-plans", rangeQuery(range));
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** The cafe's 10 best sellers of the range by quantity (§12 *Operational reports*). */
export function useTopCafeProducts(range: ReportRange, { enabled }: RangeOptions) {
  return useQuery({
    queryKey: reportKeys.cafeProducts(range),
    enabled,
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/cafe-products", rangeQuery(range));
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** What everyone owes now, by age; no range (§12 *Receivables*). */
export function useReceivables() {
  return useQuery({
    queryKey: reportKeys.receivables(),
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/receivables");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/**
 * What is on every member's wallet together, now (§18 *In the reports*): money the gym holds and
 * has not earned yet. Asked for only while the wallet is in use.
 */
export function useWalletsHeld({ enabled }: RangeOptions) {
  return useQuery({
    queryKey: reportKeys.walletsHeld(),
    enabled,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/wallets");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** The membership plans as they stand today; no range (§12 *Operational reports*). */
export function useSubscriptionsSnapshot() {
  return useQuery({
    queryKey: reportKeys.subscriptions(),
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/subscriptions");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Who the Owner should call today; no range (§12 *Needs attention*). */
export function useNeedsAttention() {
  return useQuery({
    queryKey: reportKeys.needsAttention(),
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/needs-attention");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Every absence SMS since the first, whatever the range: «نیاز به اقدام»'s view (§12 *The absence SMS's effect*). */
export function useAbsenceSmsEffect() {
  return useQuery({
    queryKey: reportKeys.absenceSms(),
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/absence-sms");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/**
 * The Owner writes the tracking number of the money sent back to a member's card (§17 *Cancelling*).
 * Written from the dashboard, so its list is asked again; the other pages ask when they open.
 */
export function useRecordRefundSent() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ id, trackingNumber }: { id: string; trackingNumber: string }) => {
      const { error } = await api.POST("/api/online-payments/{id}/refund-sent", {
        params: { path: { id } },
        body: { trackingNumber },
      });
      if (error !== undefined) {
        throw error;
      }
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: reportKeys.needsAttention() }),
  });
}

/**
 * Today at a glance, for the Owner's phone (§12 *Today's summary*, roadmap 13.5). Asked when the
 * page opens and again when the phone comes back to it (unlocked, or back from another app), and
 * when the Owner presses «به‌روزرسانی»; never on a timer (decided by the developer, 1405/08/03). So a
 * locked phone asks nothing, and the figures on screen are those of the moment the page says.
 */
export function useTodaySummary() {
  return useQuery({
    queryKey: reportKeys.today(),
    // The app turns this off for the desk (queryClient.ts); here coming back to the page is the
    // moment the Owner wants today's figures again. TanStack Query hears it as the page becoming
    // visible, which is what unlocking the phone or switching back to the app does.
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/reports/today");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}
