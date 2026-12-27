import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import type { components } from "@/lib/api/schema";
import { isAnswerAboutTheRequest, isRefusal } from "@/lib/useRequestId";

import { siteApi } from "../api/client";
import { myRecordsQueryKey } from "../records/api";
import { discountQueryKey, purchasesQueryKey } from "./api";

export type BoughtFromWallet = components["schemas"]["BoughtFromWalletResponse"];

/**
 * What the member said yes to. The first day is also what keeps the plan from being bought twice: the
 * server knows the same request again by it (BUSINESS_RULES.md §18 *Paying from it*).
 */
export type WalletPurchase = Omit<components["schemas"]["BuyPlanFromWalletCommand"], "isRepeat">;

/*
 * A purchase whose answer never came, kept for the tab: an outage that loses an answer also makes the
 * page's next questions fail, and the member reloads. Once the first plan is written the page offers the
 * next one, from its own first day, so pressing «پرداخت» there would really buy a second. What was sent
 * is therefore kept to be sent again as it was. One per member: a phone may be shared.
 */
const keyOf = (memberId: string) => `gym-site-wallet-purchase.${memberId}`;

function readUnanswered(memberId: string): WalletPurchase | null {
  try {
    const stored = sessionStorage.getItem(keyOf(memberId));

    return stored === null ? null : (JSON.parse(stored) as WalletPurchase);
  } catch {
    return null;
  }
}

function keep(memberId: string, purchase: WalletPurchase) {
  try {
    sessionStorage.setItem(keyOf(memberId), JSON.stringify(purchase));
  } catch {
    // Storage switched off or full: the open page still holds it.
  }
}

function forget(memberId: string) {
  try {
    sessionStorage.removeItem(keyOf(memberId));
  } catch {
    // As above.
  }
}

/** Buying a plan from the member's own wallet, and what is left of one whose answer was lost. */
export function useWalletPurchase(memberId: string) {
  const queryClient = useQueryClient();
  const [unanswered, setUnanswered] = useState(() => readUnanswered(memberId));

  // What a code takes off goes with it: a refused purchase may have been refused over the code.
  const refreshOffer = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: [...purchasesQueryKey, "offer"], exact: true }),
      queryClient.invalidateQueries({ queryKey: discountQueryKey }),
    ]);

  const settle = () => {
    forget(memberId);
    setUnanswered(null);
  };

  const buying = useMutation({
    mutationFn: async (purchase: WalletPurchase) => {
      // Before it leaves, since the tab may be gone before its answer comes.
      keep(memberId, purchase);
      const { data, error } = await siteApi.POST("/api/site/me/purchases/from-wallet", {
        // Said when it is one: only the app knows, and the gym may have cancelled the plan since.
        body: { ...purchase, isRepeat: unanswered !== null },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: () => {
      settle();
      // The plan, the wallet, what the month cost, and what may be bought next. Not waited for: the
      // member reads that they have their plan first.
      void queryClient.invalidateQueries({ queryKey: myRecordsQueryKey });
      void refreshOffer();
    },
    onError: async (problem, purchase) => {
      if (
        isAnswerAboutTheRequest(problem) ||
        // Turned away at the door: this try wrote nothing, but it says nothing of one before it.
        (unanswered === null && isRefusal(problem))
      ) {
        settle();
        // Waited for, so the button is pressed again only under the new numbers.
        await refreshOffer();
      } else {
        setUnanswered(purchase);
      }
    },
  });

  return {
    bought: buying.data,
    error: buying.error,
    isPending: buying.isPending,
    unanswered,
    buy: buying.mutate,
    /** The member says that they want something else than the one whose answer was lost. */
    startNew: () => {
      settle();
      buying.reset();
    },
  };
}
