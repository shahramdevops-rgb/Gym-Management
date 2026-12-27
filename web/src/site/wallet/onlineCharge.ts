import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";

import type { components } from "@/lib/api/schema";
import { formatMoney } from "@/lib/format";
import { normalizeMoney } from "@/lib/money";

import { siteApi } from "../api/client";
import { sitePaths } from "../paths";
import { purchasesQueryKey } from "../purchases/api";
import { useBackFromTheBank } from "../purchases/backFromTheBank";
import { leaveForPayment } from "../purchases/leave";
import { myRecordsQueryKey } from "../records/api";

/** What this member may put on their wallet now, at the gateway; the server works it out (§18 *The limits*). */
export type OnlineChargeRange = components["schemas"]["OnlineChargeRange"];

/** The wallet is so near the gym's limit that not even the smallest charge fits. */
export const isFull = (range: OnlineChargeRange) => Number(range.max) < Number(range.min);

/** Why this amount is not sent, in Persian, or null when it may be. The API holds the same limits. */
export function chargeProblem(text: string, range: OnlineChargeRange): string | null {
  const amount = normalizeMoney(text);
  if (amount === "") {
    return "مبلغ را وارد کنید.";
  }

  const isWithin = Number(amount) >= Number(range.min) && Number(amount) <= Number(range.max);

  return isWithin ? null : `مبلغ باید ${chargeRangeText(range)} باشد.`;
}

/** «از ۱۰۰٬۰۰۰ تومان تا ۲٬۰۰۰٬۰۰۰ تومان». */
export const chargeRangeText = (range: OnlineChargeRange) =>
  `از ${formatMoney(range.min)} تا ${formatMoney(range.max)}`;

/**
 * How much to charge so that the wallet holds what is missing, or null when one charge cannot do it.
 * Never less than the gym's smallest charge; what is over stays on the wallet.
 */
export function chargeForMissing(missing: number, range: OnlineChargeRange | null): number | null {
  if (range === null) {
    return null;
  }
  const amount = Math.max(Math.ceil(missing), Number(range.min));

  return amount <= Number(range.max) ? amount : null;
}

/*
 * The plan a charge was made for, so its result page leads back to it. Kept for the tab, which goes to
 * the bank and comes back; without it the member finds «خرید پلن» on the home as always.
 */
const planKeyOf = (chargeId: string) => `gym-site-charge-for-plan.${chargeId}`;

export interface PlanToBuy {
  sessions: number;
  /** The discount code whose price the charge was worked out from (§3 *Discount codes*). */
  code?: string;
}

function rememberPlan(chargeId: string, plan: PlanToBuy) {
  try {
    sessionStorage.setItem(planKeyOf(chargeId), JSON.stringify(plan));
  } catch {
    // Storage switched off or full.
  }
}

/** The plan the member was buying when they charged, or null. */
export function planOfCharge(chargeId: string): PlanToBuy | null {
  try {
    return JSON.parse(sessionStorage.getItem(planKeyOf(chargeId)) ?? "null") as PlanToBuy | null;
  } catch {
    return null;
  }
}

/**
 * Forgets what the app knew of the balance, once a charge is on it. When the bank was opened in another
 * browser the app was never reloaded, and «خرید پلن» would show for a moment, or for as long as the
 * network is down, that the same amount is missing, with a button to charge it again.
 */
export function useNewBalance() {
  const queryClient = useQueryClient();

  useEffect(() => {
    queryClient.removeQueries({ queryKey: myRecordsQueryKey });
    queryClient.removeQueries({ queryKey: [...purchasesQueryKey, "offer"], exact: true });
  }, [queryClient]);
}

/**
 * «شارژ آنلاین» (BUSINESS_RULES.md §18 *Charging it*, roadmap 18.6): opens a payment and leaves for the
 * bank. The money is on the wallet only after the bank has confirmed it to the gym, which the page the
 * member comes back to waits for.
 */
export function useChargeOnline() {
  const queryClient = useQueryClient();
  const charging = useMutation({
    mutationFn: async ({ amount }: { amount: string; forPlan?: PlanToBuy }) => {
      const { data, error } = await siteApi.POST("/api/site/me/wallet/charges", {
        body: { amount },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: (charge, { forPlan }) => {
      if (forPlan !== undefined) {
        rememberPlan(charge.id, forPlan);
      }
      leaveForPayment(charge.payUrl);
    },
    // What the page shows is out of date: the limits, or an earlier charge that turned out paid. Waited
    // for, so the button is pressed again only under the new balance.
    onError: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: myRecordsQueryKey }),
        queryClient.invalidateQueries({ queryKey: [...purchasesQueryKey, "offer"], exact: true }),
      ]),
  });

  useBackFromTheBank(charging.data === undefined ? undefined : sitePaths.charge(charging.data.id));

  return {
    charge: charging.mutate,
    error: charging.error,
    reset: charging.reset,
    /** Until the browser has left: a second press would open a second payment. */
    isLeaving: charging.isPending || charging.isSuccess,
  };
}
