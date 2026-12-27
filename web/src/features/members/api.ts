import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";

export type Member = components["schemas"]["MemberResponse"];
export type MemberDebt = components["schemas"]["MemberDebtResponse"];
export type MemberDebtItem = components["schemas"]["MemberDebtItemResponse"];

export const membersPageSize = 50;

/**
 * Query keys. Every key starts with "members", so one invalidation after any change refreshes
 * the lists, the search results and the profiles together.
 */
export const memberKeys = {
  all: ["members"] as const,
  list: (filter: MemberListFilter) => [...memberKeys.all, "list", filter] as const,
  detail: (id: string) => [...memberKeys.all, "detail", id] as const,
  debt: (id: string) => [...memberKeys.all, "debt", id] as const,
  /** Under "members" like the debt: whatever refreshes one after money moved refreshes the other. */
  wallets: ["members", "wallet"] as const,
  wallet: (id: string) => [...memberKeys.wallets, id] as const,
  walletMovements: (id: string, page: number) =>
    [...memberKeys.wallet(id), "movements", page] as const,
};

export interface MemberListFilter {
  /** Already normalized (normalizeInput). Omitted: no search. */
  search?: string;
  /** Omitted: active and inactive members both. */
  isActive?: boolean;
  /** Only members who owe something (BUSINESS_RULES.md §5 Member debt). Omitted: everyone. */
  debtorsOnly?: boolean;
  /** Only members whose latest visit was a single visit (BUSINESS_RULES.md §2, «تک‌جلسه»). */
  singleSessionOnly?: boolean;
  /** Only members whose plan is over with nothing after it (BUSINESS_RULES.md §2, «پلن تمام‌شده»). */
  planEndedOnly?: boolean;
  /** Only members with a plan frozen now (BUSINESS_RULES.md §2, «فریز»): how many are frozen. */
  frozenOnly?: boolean;
  /** Only members whose plan is a free one still running (BUSINESS_RULES.md §2, «پلن رایگان»). */
  freePlanOnly?: boolean;
  /** Only members with money on their wallet (BUSINESS_RULES.md §2, §18, «کیف پول»). */
  walletOnly?: boolean;
  page: number;
}

/** The list page and the home search: the API serves both from one endpoint. */
export function useMemberList(filter: MemberListFilter, { enabled = true } = {}) {
  return useQuery({
    queryKey: memberKeys.list(filter),
    enabled,
    // Keeps the current rows on screen while the next page or search loads, instead of
    // flashing an empty table on every key press.
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/members", {
        params: {
          query: {
            Search: filter.search,
            IsActive: filter.isActive,
            DebtorsOnly: filter.debtorsOnly,
            SingleSessionOnly: filter.singleSessionOnly,
            PlanEndedOnly: filter.planEndedOnly,
            FrozenOnly: filter.frozenOnly,
            FreePlanOnly: filter.freePlanOnly,
            WalletOnly: filter.walletOnly,
            Page: filter.page,
            PageSize: membersPageSize,
          },
        },
      });
      if (error !== undefined) {
        throw error;
      }
      return {
        items: data.items,
        totalCount: Number(data.totalCount),
        pageCount: Math.max(1, Math.ceil(Number(data.totalCount) / membersPageSize)),
      };
    },
  });
}

export function useMember(id: string, { enabled = true } = {}) {
  return useQuery({
    queryKey: memberKeys.detail(id),
    enabled,
    // A 404 will be a 404 again: asking twice only delays the "not found" message.
    retry: (failureCount, error) => !isClientError(error) && failureCount < 1,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/members/{id}", { params: { path: { id } } });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/**
 * What the member still owes, with the item-by-item breakdown the total opens into
 * (BUSINESS_RULES.md §5 Member debt). Its own query rather than part of the member, because
 * selling, paying and refunding all change it while the member's own details stay as they were.
 *
 * `refetchInterval` is for a screen the desk keeps open while the debt can change elsewhere — the
 * till on another computer — so it catches up without a reload.
 */
export function useMemberDebt(id: string, { refetchInterval }: { refetchInterval?: number } = {}) {
  return useQuery({
    queryKey: memberKeys.debt(id),
    refetchInterval,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/members/{id}/debt", {
        params: { path: { id } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

export interface MemberInput {
  fullName: string;
  phoneNumber: string;
  /** ISO (`1991-08-03`). Required: every member has one (BUSINESS_RULES.md §2). */
  birthDate: string;
  notes: string | null;
}

/**
 * After any change the server's answer goes straight into the profile's cache entry, and
 * everything else under "members" is refetched: a renamed member must not keep the old name
 * in yesterday's search results.
 */
function useMemberMutation<TArgs>(request: (args: TArgs) => Promise<Member>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: request,
    onSuccess: async (member) => {
      queryClient.setQueryData(memberKeys.detail(member.id), member);
      await queryClient.invalidateQueries({
        queryKey: memberKeys.all,
        predicate: (query) => query.queryKey[1] === "list",
      });
    },
  });
}

export function useCreateMember() {
  return useMemberMutation(async (body: MemberInput) => {
    const { data, error } = await api.POST("/api/members", { body });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

export function useUpdateMember() {
  return useMemberMutation(
    async ({ id, version, ...body }: MemberInput & { id: string; version: Member["version"] }) => {
      const { data, error } = await api.PUT("/api/members/{id}", {
        params: { path: { id } },
        // The version this form was filled from. If someone saved since, the API refuses.
        body: { ...body, version },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  );
}

export function useSetMemberActive() {
  return useMemberMutation(async ({ id, active }: { id: string; active: boolean }) => {
    const options = { params: { path: { id } } };
    const { data, error } = active
      ? await api.POST("/api/members/{id}/reactivate", options)
      : await api.POST("/api/members/{id}/deactivate", options);
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

function isClientError(error: unknown): boolean {
  const status =
    typeof error === "object" && error !== null && "status" in error
      ? Number(error.status)
      : Number.NaN;

  return status >= 400 && status < 500;
}
