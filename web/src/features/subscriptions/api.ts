import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { memberKeys } from "@/features/members/api";
import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";

import type { PlanChoice } from "./components/PlanForm";

export type Subscription = components["schemas"]["SubscriptionResponse"];

export const subscriptionsPageSize = 10;

/** Query keys. Every key starts with "subscriptions", so one invalidation refreshes the current
 * subscription card and every history page together. */
export const subscriptionKeys = {
  all: ["subscriptions"] as const,
  memberList: (memberId: string, page: number) =>
    [...subscriptionKeys.all, "memberList", memberId, page] as const,
  current: (memberId: string) => [...subscriptionKeys.all, "current", memberId] as const,
  lookback: (memberId: string) => [...subscriptionKeys.all, "lookback", memberId] as const,
};

async function fetchMemberSubscriptions(memberId: string, page: number, pageSize: number) {
  const { data, error } = await api.GET("/api/members/{memberId}/subscriptions", {
    params: { path: { memberId }, query: { Page: page, PageSize: pageSize } },
  });
  if (error !== undefined) {
    throw error;
  }
  return {
    items: data.items,
    totalCount: Number(data.totalCount),
    pageCount: Math.max(1, Math.ceil(Number(data.totalCount) / pageSize)),
  };
}

/** The history tab: every subscription the member has ever had, newest first. */
export function useMemberSubscriptions(memberId: string, page: number, { enabled = true } = {}) {
  return useQuery({
    queryKey: subscriptionKeys.memberList(memberId, page),
    enabled,
    queryFn: () => fetchMemberSubscriptions(memberId, page, subscriptionsPageSize),
  });
}

/** How far back the summary card looks to find the relevant subscription (see `pickCurrent`). */
const currentSubscriptionLookback = 50;

const relevanceRank: Record<Subscription["status"], number> = {
  Active: 0,
  Frozen: 0,
  Upcoming: 1,
  Expired: 2,
  Exhausted: 2,
  Cancelled: 3,
};

/**
 * The subscription the front desk actually cares about right now, not just the newest one by
 * start date: an active (or frozen) subscription always wins, even when a later-starting queued
 * renewal exists; failing that, the soonest upcoming one; failing that, the most recently ended
 * one; a member whose whole history is cancelled falls back to the newest of those. `items` must
 * already be newest-first (by start date), what the history endpoint returns.
 */
export function pickCurrentSubscription(items: Subscription[]): Subscription | null {
  const live = items.find((item) => relevanceRank[item.status] === 0);
  if (live !== undefined) {
    return live;
  }

  const upcoming = items.filter((item) => item.status === "Upcoming");
  if (upcoming.length > 0) {
    return upcoming.reduce((soonest, item) =>
      item.startDate < soonest.startDate ? item : soonest,
    );
  }

  // Newest-first order already puts the most recently ended (or, failing that, the most recent
  // cancelled) subscription first within whatever is left.
  return items[0] ?? null;
}

/**
 * The member's most relevant subscription — exactly what the "current subscription" card shows.
 * Reuses the history endpoint with a generous page instead of a dedicated endpoint: correct for
 * any realistic member history, and the history table below remains the exact source for anyone
 * with an unusually long one.
 */
export function useCurrentSubscription(memberId: string) {
  return useQuery({
    queryKey: subscriptionKeys.current(memberId),
    queryFn: async () => {
      const page = await fetchMemberSubscriptions(memberId, 1, currentSubscriptionLookback);
      return pickCurrentSubscription(page.items);
    },
  });
}

/**
 * One subscription of the member, by id, from the same lookback as the current card: the one a
 * visit used, which is no longer the current one once that visit took its last session and a
 * queued plan is waiting. `null` while the id is `null` or when it is not in the lookback.
 */
export function useMemberSubscription(memberId: string, subscriptionId: string | null) {
  return useQuery({
    queryKey: subscriptionKeys.lookback(memberId),
    enabled: subscriptionId !== null,
    queryFn: async () =>
      (await fetchMemberSubscriptions(memberId, 1, currentSubscriptionLookback)).items,
    select: (items) => items.find((item) => item.id === subscriptionId) ?? null,
  });
}

/**
 * The plan «تمدید» sells again: the latest by its last day, one queued or cancelled included, single
 * visits never (BUSINESS_RULES.md §4, as `RenewSubscriptionHandler` picks it). Not always the one on the
 * card: with plans in the line it is the last of them. `null` when there is none.
 */
export function useRenewedPlan(memberId: string) {
  return useQuery({
    queryKey: subscriptionKeys.lookback(memberId),
    queryFn: async () =>
      (await fetchMemberSubscriptions(memberId, 1, currentSubscriptionLookback)).items,
    select: pickRenewedPlan,
  });
}

export function pickRenewedPlan(items: Subscription[]): Subscription | null {
  // ISO dates and moments compare as text.
  const order = (item: Subscription) => `${item.endDate} ${item.createdAt}`;

  return items
    .filter((item) => !item.isSingleSession)
    .reduce<Subscription | null>(
      (latest, item) => (latest === null || order(item) > order(latest) ? item : latest),
      null,
    );
}

/**
 * Every mutation refreshes the card and every history page for this member, and the members cache
 * with them: selling adds to what the member owes and cancelling takes it away
 * (BUSINESS_RULES.md §5 Member debt).
 */
function useSubscriptionMutation<TArgs>(request: (args: TArgs) => Promise<Subscription>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: request,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: subscriptionKeys.all }),
        queryClient.invalidateQueries({ queryKey: memberKeys.all }),
      ]);
    },
    // The answer may have been lost though the sale was written, and paid from the wallet (§18): the
    // desk should see the plan and the balance before it presses again. Not waited for, since the
    // reason it failed is what they need first.
    onError: () => {
      void queryClient.invalidateQueries({ queryKey: subscriptionKeys.all });
      void queryClient.invalidateQueries({ queryKey: memberKeys.all });
    },
  });
}

export function useAssignSubscription() {
  return useSubscriptionMutation(
    async ({ memberId, ...body }: { memberId: string } & PlanChoice) => {
      const { data, error } = await api.POST("/api/members/{memberId}/subscriptions", {
        params: { path: { memberId } },
        body,
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  );
}

/** A free plan, given by the Owner (BUSINESS_RULES.md §4 *Free plan*); the API refuses Staff. */
export function useSellFreeSubscription() {
  return useSubscriptionMutation(
    async ({
      memberId,
      sessionCount,
      reason,
    }: {
      memberId: string;
      sessionCount: number;
      reason: string;
    }) => {
      const { data, error } = await api.POST("/api/members/{memberId}/subscriptions/free", {
        params: { path: { memberId } },
        body: { sessionCount, reason },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  );
}

export function useRenewSubscription() {
  return useSubscriptionMutation(
    async ({
      memberId,
      ...body
    }: {
      memberId: string;
      /** The plan on the screen; the server refuses when it would sell another. */
      sessionCount?: number;
      discountCode?: string;
      leaveWallet: boolean;
    }) => {
      const { data, error } = await api.POST("/api/members/{memberId}/subscriptions/renew", {
        params: { path: { memberId } },
        body,
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  );
}

export function useFreezeSubscription() {
  return useSubscriptionMutation(async ({ id }: { id: string }) => {
    const { data, error } = await api.POST("/api/subscriptions/{id}/freeze", {
      params: { path: { id } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

export function useUnfreezeSubscription() {
  return useSubscriptionMutation(async ({ id }: { id: string }) => {
    const { data, error } = await api.POST("/api/subscriptions/{id}/unfreeze", {
      params: { path: { id } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** What cancelling a plan, a service charge or a cafe order asks for. */
export interface CancelInput {
  id: string;
  reason: string;
  /**
   * «این پول دریافت نشده بود», the Owner's alone (§18): all that is undone, as the form showed it, and
   * then its money goes on no wallet. Null when it is not ticked.
   */
  neverReceivedAmount: number | string | null;
}

export function useCancelSubscription() {
  return useSubscriptionMutation(async ({ id, ...body }: CancelInput) => {
    const { data, error } = await api.POST("/api/subscriptions/{id}/cancel", {
      params: { path: { id } },
      body,
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}
