import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import type { components } from "@/lib/api/schema";

import { siteApi } from "../api/client";

export type PlanOffer = components["schemas"]["PlanOfferResponse"];
export type MyPurchase = components["schemas"]["MyPurchaseResponse"];

export const purchasesQueryKey = ["site", "me", "purchases"] as const;

/** Whether the member can buy a plan now, why not, and what it would cost (BUSINESS_RULES.md §17). */
export function usePlanOffer() {
  return useQuery({
    queryKey: [...purchasesQueryKey, "offer"],
    // The desk may sell or change the price while the app is in the background.
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/me/purchases/offer");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

export const discountQueryKey = [...purchasesQueryKey, "discount"] as const;

/**
 * What a plan of so many sessions costs this member with a code, or why the code takes nothing off.
 * Nothing is held by it: the payment asks again as it starts.
 */
export function useDiscountedPrice(code: string | null, sessionCount: number) {
  return useQuery({
    queryKey: [...discountQueryKey, code, sessionCount],
    enabled: code !== null,
    retry: false,
    // A code can be stopped or used up at any moment: nothing remembered from before.
    gcTime: 0,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/me/purchases/discounted-price", {
        params: { query: { Code: code!, SessionCount: sessionCount } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Not from the API: what the buying page showed is no longer so (web/src/lib/errors.ts). */
export const offerChanged = "OnlinePayments.OfferChanged";

/** What the member read on the buying page when they pressed «پرداخت». */
interface ShownPurchase {
  sessionCount: number;
  amount: number | undefined;
  startDate: string;
  /** The code whose price they read (BUSINESS_RULES.md §3 *Discount codes*). */
  discountCode?: string;
}

/**
 * Opens a payment for a plan of so many sessions; the answer says where the browser goes to pay it.
 * The server fixes the amount and works out the first day, so when either is not what the member
 * read, they see the new ones first: the Owner changed the price, or another plan of theirs was
 * recorded meanwhile. The payment just opened is left unpaid, which costs nobody anything.
 */
export function useStartPurchase() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ sessionCount, amount, startDate, discountCode }: ShownPurchase) => {
      const { data, error } = await siteApi.POST("/api/site/me/purchases", {
        body: discountCode === undefined ? { sessionCount } : { sessionCount, discountCode },
      });
      if (error !== undefined) {
        throw error;
      }
      if (Number(data.amount) !== amount || data.startDate !== startDate) {
        throw { code: offerChanged };
      }
      return data;
    },
    // What the page offers is out of date: its numbers, what the code takes off, or whether they can
    // buy at all.
    onError: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: [...purchasesQueryKey, "offer"], exact: true }),
        queryClient.invalidateQueries({ queryKey: discountQueryKey }),
      ]),
  });
}

/** How often an unsettled purchase is asked about: quickly at first, then as the server's own job does. */
const quickQuestions = 10;
const quickEvery = 3_000;
const slowEvery = 20_000;

/** Whether the API answered that this member has no such purchase; asking again changes nothing. */
export const isUnknownPurchase = (error: unknown) =>
  (error as { code?: string } | null)?.code === "OnlinePayments.NotFound";

/**
 * What became of a purchase. The bank may answer the gym seconds after the member is back, so an
 * open one is asked about again by itself until it is settled; so is one the gym did not answer
 * about, since the person asking may have just paid.
 */
export function useMyPurchase(purchaseId: string) {
  return useQuery({
    queryKey: [...purchasesQueryKey, purchaseId],
    refetchOnWindowFocus: (query) => !isUnknownPurchase(query.state.error),
    refetchInterval: ({ state }) => {
      const isSettled = state.data !== undefined && state.data.status !== "Open";
      if (isSettled || isUnknownPurchase(state.error)) {
        return false;
      }
      return state.dataUpdateCount + state.errorUpdateCount < quickQuestions
        ? quickEvery
        : slowEvery;
    },
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/me/purchases/{purchaseId}", {
        params: { path: { purchaseId } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}
