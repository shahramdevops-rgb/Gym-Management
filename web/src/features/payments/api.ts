import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { memberKeys } from "@/features/members/api";
import { subscriptionKeys } from "@/features/subscriptions/api";
import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";

export type Payment = components["schemas"]["PaymentResponse"];
export type PaymentHistoryItem = components["schemas"]["PaymentHistoryResponse"];
export type PaymentMethod = components["schemas"]["PaymentMethod"];

export const paymentsPageSize = 10;

/**
 * The order every "روش پرداخت" list shows: card, bank transfer, cash (BUSINESS_RULES.md §5). No
 * method is chosen in advance; the list starts on an empty "انتخاب کنید…". «درگاه» is not in it: the
 * desk never takes money that way, a member pays it on the site (§17). «کیف پول» is offered beside
 * them only where a member with a balance pays (§18, `PaymentMethodField`).
 */
export const paymentMethods: PaymentMethod[] = ["Card", "BankTransfer", "Cash"];

/**
 * The methods money can be looked back at by (§12 *History*): the desk's three, «درگاه» for what
 * members paid on the site and what a cancel gave back of it, and «کیف پول» for what was paid from
 * the members' wallets, listed only while the wallet is in use (§18).
 */
export const recordedPaymentMethods: PaymentMethod[] = [
  "Card",
  "BankTransfer",
  "Online",
  "Cash",
  "Wallet",
];

/** «ثبت توسط» of a plan a member bought on the site and of its payment: no staff member did (§17). */
export const onlinePurchaseLabel = "خرید آنلاین";

/** The same for a plan bought in the app from the member's wallet, where no bank had a part (§18). */
export const appPurchaseLabel = "خرید در اپ";

/** The same for a wallet its member charged in the app, at the gateway (§18). */
export const onlineChargeLabel = "شارژ آنلاین";

/** The same for a debt a member paid in the app, at the gateway or from their wallet (§17, §18). */
export const appPaymentLabel = "پرداخت در اپ";

/**
 * «ثبت توسط» of money nobody at the desk took, or `null` when somebody did: only what a member paid by
 * themselves has no name. A debt paid in the app (§17 *Paying a debt*), or at once by a charge at the
 * gateway (§18 *By itself*), is one of a settlement: `ofSettlement` tells it from a plan bought there.
 */
export function paidByMemberLabel(
  method: PaymentMethod,
  source: components["schemas"]["PaymentTargetKind"],
  ofSettlement = false,
): string | null {
  if (method === "Online") {
    return source === "Wallet"
      ? onlineChargeLabel
      : ofSettlement
        ? appPaymentLabel
        : onlinePurchaseLabel;
  }

  if (method === "Wallet") {
    return ofSettlement ? appPaymentLabel : appPurchaseLabel;
  }

  return null;
}

export const paymentMethodLabels: Record<PaymentMethod, string> = {
  Cash: "نقدی",
  Card: "کارت",
  BankTransfer: "انتقال بانکی",
  Online: "درگاه",
  Wallet: "کیف پول",
};

/** Query keys. Every key starts with "payments". */
export const paymentKeys = {
  all: ["payments"] as const,
  memberList: (memberId: string, page: number) =>
    [...paymentKeys.all, "memberList", memberId, page] as const,
};

/** A member's payment history across all of their subscriptions (task 4.5). */
export function useMemberPayments(memberId: string, page: number, { enabled = true } = {}) {
  return useQuery({
    queryKey: paymentKeys.memberList(memberId, page),
    enabled,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/members/{memberId}/payments", {
        params: { path: { memberId }, query: { Page: page, PageSize: paymentsPageSize } },
      });
      if (error !== undefined) {
        throw error;
      }
      return {
        items: data.items,
        totalCount: Number(data.totalCount),
        pageCount: Math.max(1, Math.ceil(Number(data.totalCount) / paymentsPageSize)),
      };
    },
  });
}

/**
 * Registering a payment or a refund changes the subscription's net paid amount and payment
 * status, so the payments cache and the subscriptions cache (the current-subscription card) are
 * invalidated — and the members cache with them, because the same money is what the member's
 * debt is made of (BUSINESS_RULES.md §5 Member debt).
 */
function usePaymentMutation<TArgs>(request: (args: TArgs) => Promise<Payment>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: request,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: paymentKeys.all }),
        queryClient.invalidateQueries({ queryKey: subscriptionKeys.all }),
        queryClient.invalidateQueries({ queryKey: memberKeys.all }),
      ]);
    },
    // «کیف پول» may have been spent on another computer: the balance it is offered with is asked again.
    // Not waited for, so the reason shows at once whatever the network does.
    onError: () => {
      void queryClient.invalidateQueries({ queryKey: memberKeys.wallets });
    },
  });
}

export interface RegisterPaymentInput {
  subscriptionId: string;
  amount: string;
  method: PaymentMethod;
  referenceNumber: string | null;
}

export function useRegisterPayment() {
  return usePaymentMutation(async ({ subscriptionId, ...body }: RegisterPaymentInput) => {
    const { data, error } = await api.POST("/api/subscriptions/{subscriptionId}/payments", {
      params: { path: { subscriptionId } },
      body,
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}
