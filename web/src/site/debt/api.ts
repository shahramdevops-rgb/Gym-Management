import { useMutation, useQueryClient } from "@tanstack/react-query";

import type { components } from "@/lib/api/schema";

import { siteApi } from "../api/client";
import { sitePaths } from "../paths";
import { purchasesQueryKey } from "../purchases/api";
import { useBackFromTheBank } from "../purchases/backFromTheBank";
import { leaveForPayment } from "../purchases/leave";
import { myRecordsQueryKey, type MyDebtItem } from "../records/api";

export type DebtPaidFromWallet = components["schemas"]["DebtPaidFromWalletResponse"];

/** The gateway takes nothing smaller (§17 *The amount*); the API refuses it too. */
export const leastOnline = 1_000;

/**
 * What the member ticked, each with what they read as owed on it: the API pays only that, so a debt that
 * changed meanwhile is read again first, and the same request sent twice pays once.
 */
const bodyOf = (items: readonly MyDebtItem[]) => ({
  items: items.map(({ kind, id, outstanding }) => ({ kind, id, outstanding })),
});

/** The debt, the wallet, the plan and the month's spending are read again, and what may be bought next. */
function useReadAgain() {
  const queryClient = useQueryClient();

  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: myRecordsQueryKey }),
      queryClient.invalidateQueries({ queryKey: [...purchasesQueryKey, "offer"], exact: true }),
    ]);
}

/**
 * «پرداخت … در درگاه بانکی» (BUSINESS_RULES.md §17 *Paying a debt*, roadmap 17.7): opens one payment for
 * the ticked items and leaves for the bank. They are paid only once the bank has confirmed it to the gym,
 * which the page the member comes back to waits for.
 */
export function usePayDebtOnline() {
  const readAgain = useReadAgain();
  const paying = useMutation({
    mutationFn: async (items: readonly MyDebtItem[]) => {
      const { data, error } = await siteApi.POST("/api/site/me/debt/payments", {
        body: bodyOf(items),
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: (payment) => leaveForPayment(payment.payUrl),
    // Waited for, so the button is pressed again only under the new figures.
    onError: readAgain,
  });

  useBackFromTheBank(paying.data === undefined ? undefined : sitePaths.debtPayment(paying.data.id));

  return {
    pay: paying.mutate,
    error: paying.error,
    reset: paying.reset,
    /** Until the browser has left: a second press would open a second payment. */
    isLeaving: paying.isPending || paying.isSuccess,
  };
}

/**
 * The same from the member's own wallet (§18 *Paying from it*). When the answer is lost nobody here knows
 * whether it was paid: the debt is read again, and what was paid is not in it any more. Pressed again on
 * the old figures, the API refuses it.
 */
export function usePayDebtFromWallet() {
  const readAgain = useReadAgain();

  return useMutation({
    mutationFn: async (items: readonly MyDebtItem[]) => {
      const { data, error } = await siteApi.POST("/api/site/me/debt/from-wallet", {
        body: bodyOf(items),
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    // Not waited for: the member reads that it is paid first.
    onSuccess: () => void readAgain(),
    onError: readAgain,
  });
}
