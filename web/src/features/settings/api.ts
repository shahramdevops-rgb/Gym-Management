import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { walletSettingsKeys } from "@/features/wallets/api";
import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";

/** The gym's two prices (BUSINESS_RULES.md §3 *Prices*). Either is `null` until the Owner sets it. */
export type Prices = components["schemas"]["PricesResponse"];

export const priceKeys = {
  all: ["prices"] as const,
};

/**
 * The prices the desk sells at. Everyone reads them — the sale form shows the price before it is
 * confirmed, and the single-visit offer shows its price on the button — but only the Owner changes
 * them, on the settings screen.
 */
export function usePrices() {
  return useQuery({
    queryKey: priceKeys.all,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/pricing");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/**
 * What the settings form sends. Prices are decimal strings (`"150000.50"`), never JavaScript
 * numbers, for the same reason as every amount in the app: the API reads a JSON string into its
 * `decimal` without passing through floating point.
 */
export interface PricesInput {
  sessionPrice: string;
  singleVisitPrice: string;
  /** The `version` the form was filled from; if someone saved since, the API refuses. */
  version: Prices["version"];
}

export function useUpdatePrices() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (body: PricesInput) => {
      const { data, error } = await api.PUT("/api/pricing", { body });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: async (prices) => {
      queryClient.setQueryData(priceKeys.all, prices);
      // The wallet's card below says what the largest plan costs (§18 *The limits*).
      await queryClient.invalidateQueries({ queryKey: walletSettingsKeys.all });
    },
  });
}

/**
 * The last entry of each day (BUSINESS_RULES.md §7 *Last entry*): «21:00:00», or `null` where the
 * day has no limit.
 */
export type LastEntry = components["schemas"]["LastEntryResponse"];

/** What the settings form sends: all seven days, a day turned off as `null`, and the `version`. */
export type LastEntryInput = components["schemas"]["UpdateLastEntryCommand"];

export const lastEntryKeys = {
  all: ["lastEntry"] as const,
};

/**
 * Everyone reads it: the Owner on the settings screen, and the desk's map, which says when today's
 * last entry has passed before anyone tries to come in. Only the Owner changes it.
 */
export function useLastEntry() {
  return useQuery({
    queryKey: lastEntryKeys.all,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/last-entry");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

export function useUpdateLastEntry() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (body: LastEntryInput) => {
      const { data, error } = await api.PUT("/api/last-entry", { body });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: (lastEntry) => {
      queryClient.setQueryData(lastEntryKeys.all, lastEntry);
    },
  });
}
