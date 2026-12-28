import { useMutation, useQuery } from "@tanstack/react-query";

import { serviceChargeLabel } from "@/features/serviceCharges/api";
import { planLabel } from "@/features/subscriptions/planLabel";
import { useMoneyRefresh } from "@/features/wallets/api";
import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";
import { formatMoney } from "@/lib/format";
import { isPositiveMoney, subtractMoney } from "@/lib/money";

import { paymentKeys } from "./api";

export type CancelPreview = components["schemas"]["CancelPreviewResponse"];
export type Handover = components["schemas"]["HandoverResponse"];
export type HandoverItem = components["schemas"]["HandoverItemResponse"];
/** What can be cancelled: a plan, a service charge or a cafe order. */
export type CancelTarget = Exclude<HandoverItem["targetKind"], "Wallet">;

/** «جدید» on «این پول دریافت نشده بود» (18.11), one week. Set again on the release night. */
export const neverReceivedNewUntil = "2027-01-15";

/**
 * Where the money of something would go if it were cancelled now (BUSINESS_RULES.md §18 *What is
 * cancelled goes to the wallet first*). Asked when the form opens, and only for something paid; the
 * form waits for it, so nobody cancels without having read it.
 */
export function useCancelPreview(
  kind: CancelTarget,
  id: string,
  { enabled }: { enabled: boolean },
) {
  return useQuery({
    queryKey: [...paymentKeys.all, "cancelPreview", kind, id],
    enabled,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/payments/cancel-preview", {
        params: { query: { TargetKind: kind, TargetId: id } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** What came in the same go as one payment, all of it undone together (§18). Owner only. */
export function useHandover(paymentId: string) {
  return useQuery({
    queryKey: [...paymentKeys.all, "handover", paymentId],
    // Undone or cancelled elsewhere meanwhile: the answer is about now, never an older one.
    gcTime: 0,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/payments/{id}/handover", {
        params: { path: { id: paymentId } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

interface UndoInput {
  id: string;
  reason: string;
  /** The whole handover as the box showed it. */
  amount: number | string;
}

/** «این پول دریافت نشده بود» of one payment, with the reason. Owner only. */
export function useUndoPayment() {
  const refresh = useMoneyRefresh();

  return useMutation({
    mutationFn: async ({ id, ...body }: UndoInput) => {
      const { data, error } = await api.POST("/api/payments/{id}/undo", {
        params: { path: { id } },
        body,
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: refresh,
    // Most likely somebody was first: the box and the list behind it then show it. Not waited for.
    onError: () => {
      void refresh();
    },
  });
}

/** «۱۲ جلسه», «هوازی», «بوفه»: what one payment of a handover was for. */
export function handoverItemLabel(item: HandoverItem): string {
  switch (item.targetKind) {
    case "Subscription":
      return item.subscriptionPlan === null
        ? "اشتراک"
        : `اشتراک ${planLabel(item.subscriptionPlan)}`;
    case "ServiceCharge":
      return serviceChargeLabel(item.serviceKind, item.serviceDescription);
    case "CafeOrder":
    case "Wallet":
      return "بوفه";
  }
}

/** What the cancel is told to undo: the very amount the form showed, so nothing entered since goes with it. */
export function amountToUndo(
  preview: CancelPreview | undefined,
  neverReceived: boolean,
): number | string | null {
  return neverReceived && preview !== undefined ? preview.toUndo : null;
}

/** What stays to go on the wallet, once what never came is left out. */
export function moneyToWallet(preview: CancelPreview, neverReceived: boolean): string {
  return subtractMoney(preview.toWallet, neverReceived ? preview.takenAtTheDesk : 0);
}

/**
 * What a cancel did with the money, one sentence for each way it went, or an empty string when nothing
 * was paid. Beside «لغو شد», so the desk knows whether anything is handed over.
 */
export function cancelledMoneyText(
  preview: CancelPreview | undefined,
  neverReceived: boolean,
): string {
  if (preview === undefined) {
    return "";
  }

  const toWallet = moneyToWallet(preview, neverReceived);

  return [
    isPositiveMoney(toWallet) ? `${formatMoney(toWallet)} به کیف پول عضو رفت.` : "",
    isPositiveMoney(preview.givenBack)
      ? `${formatMoney(preview.givenBack)} به همان روش پرداخت بازگردانده شد.`
      : "",
    neverReceived && isPositiveMoney(preview.toUndo)
      ? `${formatMoney(preview.toUndo)} دریافت‌نشده از دریافتی کم شد.`
      : "",
  ]
    .filter((sentence) => sentence !== "")
    .join(" ");
}
