import { keepPreviousData, useQuery } from "@tanstack/react-query";

import type { components } from "@/lib/api/schema";

import { siteApi } from "../api/client";
import { historyPageSize, myRecordsQueryKey } from "../records/api";

export type MyWallet = components["schemas"]["MyWalletResponse"];
export type MyWalletMovement = components["schemas"]["MyWalletMovementResponse"];

/** With the other records, since a plan bought changes them all at once. */
const walletQueryKey = [...myRecordsQueryKey, "wallet"] as const;

/** The balance, and whether the app speaks of a wallet at all (BUSINESS_RULES.md §18 *In the app*). */
export function useMyWallet() {
  return useQuery({
    queryKey: [...walletQueryKey, "balance"],
    // The desk may charge it, or take a payment from it, while the app is in the background.
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/me/wallet");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** One page of everything that moved the wallet, newest first, each with what was left after it. */
export function useMyWalletMovements(page: number) {
  return useQuery({
    queryKey: [...walletQueryKey, "movements", page],
    // As the balance above them: the two are read side by side.
    refetchOnWindowFocus: true,
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/me/wallet/movements", {
        params: { query: { Page: page, PageSize: historyPageSize } },
      });
      if (error !== undefined) {
        throw error;
      }
      return {
        items: data.items,
        pageCount: Math.max(1, Math.ceil(Number(data.totalCount) / historyPageSize)),
      };
    },
  });
}
