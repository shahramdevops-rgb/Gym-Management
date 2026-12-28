import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { attendanceKeys } from "@/features/attendance/api";
import { cafeKeys } from "@/features/cafe/api";
import { historyKeys } from "@/features/history/api";
import { lockerKeys } from "@/features/lockers/api";
import { memberKeys } from "@/features/members/api";
import { paymentKeys } from "@/features/payments/api";
import { subscriptionKeys } from "@/features/subscriptions/api";
import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";
import { isPositiveMoney } from "@/lib/money";

export type WalletSettings = components["schemas"]["WalletSettingsResponse"];
/** What the settings card sends: the two switches, the three limits and the `version` it was filled from. */
export type WalletSettingsInput = components["schemas"]["UpdateWalletSettingsCommand"];
export type WalletMovement = components["schemas"]["WalletMovementResponse"];
export type WalletMovementKind = components["schemas"]["WalletMovementKind"];
export type WalletChange = components["schemas"]["WalletChangeResponse"];

/**
 * «جدید» on what the panel gained for the members' wallets (roadmap 18.4), one week after the
 * release (`NewBadge`). Set again on the release night.
 */
export const walletNewUntil = "2027-01-15";

export const walletMovementsPageSize = 10;

export const walletSettingsKeys = {
  all: ["walletSettings"] as const,
};

/**
 * The wallet's switch and limits (BUSINESS_RULES.md §18 *The limits*). Everyone at the desk reads
 * them, to know whether a wallet may be charged and between which amounts; only the Owner changes
 * them.
 */
export function useWalletSettings() {
  return useQuery({
    queryKey: walletSettingsKeys.all,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/wallet-settings");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

export function useUpdateWalletSettings() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (body: WalletSettingsInput) => {
      const { data, error } = await api.PUT("/api/wallet-settings", { body });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: (settings) => {
      queryClient.setQueryData(walletSettingsKeys.all, settings);
    },
  });
}

/**
 * Whether the panel shows the wallet at all (§18 *In the panel*): not until the Owner switches it on,
 * and from then on wherever there is something of it to see. While the settings load, or if they
 * fail to, there is no wallet: the desk works on as it always did.
 */
export function useIsWalletInUse(): boolean {
  const settings = useWalletSettings();

  return settings.data !== undefined && (settings.data.isEnabled || settings.data.isUsed);
}

/**
 * What is on a member's wallet. Asked for only while the wallet is in use, so a gym that never
 * switched it on makes no request more than before.
 */
export function useMemberWallet(
  memberId: string | null,
  { refetchInterval }: { refetchInterval?: number } = {},
) {
  const inUse = useIsWalletInUse();

  return useQuery({
    queryKey: memberKeys.wallet(memberId ?? ""),
    enabled: inUse && memberId !== null,
    refetchInterval,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/members/{memberId}/wallet", {
        params: { path: { memberId: memberId! } },
      });
      if (error !== undefined) {
        throw error;
      }
      return {
        balance: String(data.balance),
        /** What a charge would pay at once of what they owe (§18 *By itself*). */
        payableDebt: String(data.payableDebt),
        wasChargedOnline: data.wasChargedOnline,
      };
    },
  });
}

/**
 * The balance a payment form may offer «کیف پول» with, or null when there is nothing to pay from: no
 * member, or an empty wallet (§18). Switching the wallet off does not hide it, for the money on it
 * is still the member's to spend.
 */
export function usePaymentWallet(memberId: string | null): string | null {
  const wallet = useMemberWallet(memberId);

  return isPositiveMoney(wallet.data?.balance) ? wallet.data!.balance : null;
}

/** What moved a member's wallet, newest first, each row with the balance it left. */
export function useWalletMovements(memberId: string, page: number) {
  return useQuery({
    queryKey: memberKeys.walletMovements(memberId, page),
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/members/{memberId}/wallet/movements", {
        params: {
          path: { memberId },
          query: { Page: page, PageSize: walletMovementsPageSize },
        },
      });
      if (error !== undefined) {
        throw error;
      }
      return {
        items: data.items,
        totalCount: Number(data.totalCount),
        pageCount: Math.max(1, Math.ceil(Number(data.totalCount) / walletMovementsPageSize)),
      };
    },
  });
}

/**
 * What to read again once money has moved between a wallet and anything it pays for: the member's
 * balance, plans, visits, cafe orders, payments, the histories and the map, and whether the gym's wallet was ever used,
 * since the first cancel of something paid starts it (§18), whatever its switch says.
 */
export function useMoneyRefresh(): () => Promise<void> {
  const queryClient = useQueryClient();

  return async () => {
    await Promise.all(
      [
        memberKeys.all,
        paymentKeys.all,
        walletSettingsKeys.all,
        subscriptionKeys.all,
        attendanceKeys.all,
        cafeKeys.all,
        lockerKeys.all,
        // Its payments can be undone on the page itself, with the totals above them (18.11).
        historyKeys.all,
      ].map((queryKey) => queryClient.invalidateQueries({ queryKey })),
    );
  };
}

/**
 * A charge or a giving back changes the member's balance, their payments, and whether the gym's
 * wallet was ever used; and a charge pays what they owed, which their plans, visits, cafe orders and
 * the map's «بدهکار» show. After a failure the wallet alone is asked again: when the answer was lost the
 * money may be written all the same, and the balance on screen is what tells the desk. Not the member
 * too, for a page whose own request fails in the same outage would put its error in the form's place.
 */
function useWalletMutation<TArgs>(request: (args: TArgs) => Promise<WalletChange>) {
  const queryClient = useQueryClient();
  const refresh = useMoneyRefresh();

  return useMutation({
    mutationFn: request,
    onSuccess: refresh,
    // Not waited for: the desk has to read what happened at once, not after these have failed too.
    onError: () => {
      void queryClient.invalidateQueries({ queryKey: memberKeys.wallets });
      void queryClient.invalidateQueries({ queryKey: walletSettingsKeys.all });
    },
  });
}

export interface ChargeWalletInput {
  memberId: string;
  amount: string;
  method: WalletChange["method"];
  referenceNumber: string | null;
  /** The same one on every try of one charge (`useWalletRequest`). */
  requestId: string;
}

export function useChargeWallet() {
  return useWalletMutation(async ({ memberId, ...body }: ChargeWalletInput) => {
    const { data, error } = await api.POST("/api/members/{memberId}/wallet/charges", {
      params: { path: { memberId } },
      body,
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

export interface WithdrawFromWalletInput extends ChargeWalletInput {
  reason: string;
  /** A charge the desk entered by mistake, put right the way its money came (§18 *Money back*). */
  isDeskMistake: boolean;
}

/** Owner only (§18 *Money back*). */
export function useWithdrawFromWallet() {
  return useWalletMutation(async ({ memberId, ...body }: WithdrawFromWalletInput) => {
    const { data, error } = await api.POST("/api/members/{memberId}/wallet/withdrawals", {
      params: { path: { memberId } },
      body,
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}
