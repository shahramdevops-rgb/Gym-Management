import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";
import { formatMoney, toPersianDigits } from "@/lib/format";

export type DiscountCode = components["schemas"]["DiscountCodeResponse"];
export type DiscountedPrice = components["schemas"]["DiscountedPriceResponse"];

/**
 * «جدید» on «کدهای تخفیف» in the menu and on the box a code is typed into: one week after the release
 * that brings them (`NewBadge`, roadmap 17.8); set it again on the day of the release.
 */
export const discountCodesNewUntil = "2027-01-15";

export const discountCodesPageSize = 20;

export const discountKeys = {
  all: ["discounts"] as const,
  list: (page: number) => [...discountKeys.all, "list", page] as const,
  prices: () => [...discountKeys.all, "price"] as const,
  price: (memberId: string, code: string | null, sessionCount: number | null) =>
    [...discountKeys.prices(), memberId, code, sessionCount] as const,
};

export const discountStateLabels: Record<DiscountCode["state"], string> = {
  Active: "فعال",
  Stopped: "متوقف",
  Expired: "مهلت گذشته",
  UsedUp: "ظرفیت پر",
};

/** What a code takes off: «۲۰٪» or «۱۰۰٬۰۰۰ تومان». */
export function discountText(code: Pick<DiscountCode, "kind" | "value">): string {
  return code.kind === "Percent" ? `${toPersianDigits(code.value)}٪` : formatMoney(code.value);
}

/** The Owner's codes, the newest first (BUSINESS_RULES.md §3 *Discount codes*). */
export function useDiscountCodes(page: number) {
  return useQuery({
    queryKey: discountKeys.list(page),
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/discount-codes", {
        params: { query: { Page: page, PageSize: discountCodesPageSize } },
      });
      if (error !== undefined) {
        throw error;
      }
      return {
        items: data.items,
        totalCount: Number(data.totalCount),
        pageCount: Math.max(1, Math.ceil(Number(data.totalCount) / discountCodesPageSize)),
      };
    },
  });
}

export type DiscountCodeInput = components["schemas"]["CreateDiscountCodeCommand"];

export function useCreateDiscountCode() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (body: DiscountCodeInput) => {
      const { data, error } = await api.POST("/api/discount-codes", { body });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: discountKeys.all }),
  });
}

/** «توقف» and «فعال کردن». Asked twice, the second changes nothing, so no version is sent. */
export function useSetDiscountCodeStopped() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ id, stopped }: { id: string; stopped: boolean }) => {
      const params = { path: { id } };
      const { data, error } = stopped
        ? await api.POST("/api/discount-codes/{id}/stop", { params })
        : await api.POST("/api/discount-codes/{id}/resume", { params });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: discountKeys.all }),
  });
}

/** What a plan of so many sessions costs the member with a code, or why the code takes nothing off. */
export async function fetchDiscountedPrice(
  memberId: string,
  code: string,
  sessionCount: number,
): Promise<DiscountedPrice> {
  const { data, error } = await api.GET("/api/members/{memberId}/discounted-price", {
    params: { path: { memberId }, query: { Code: code, SessionCount: sessionCount } },
  });
  if (error !== undefined) {
    throw error;
  }
  return data;
}
