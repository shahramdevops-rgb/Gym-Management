import { hasCode, useRequestId } from "@/lib/useRequestId";

interface Buyer {
  /** Null for a guest inside and for a walk-in customer. */
  memberId: string | null;
  attendanceId?: string;
}

/**
 * The key of the order being rung up (BUSINESS_RULES.md §8), one per buyer: a member's lost answer
 * waits for that member, whether the order is sent again from the till or from their locker's box.
 */
export function useOrderRequest({ memberId, attendanceId }: Buyer) {
  return useRequestId(`gym.cafe.order.${memberId ?? attendanceId ?? "walk-in"}`);
}

/** The API's answer to the second of two: the first one was written, only its answer was lost. */
export function isOrderAlreadyEntered(problem: unknown): boolean {
  return hasCode(problem, "CafeOrders.AlreadyEntered");
}

/** The first one was written, but it is not the order that was sent now. */
export function isOrderAlreadyEnteredDifferently(problem: unknown): boolean {
  return hasCode(problem, "CafeOrders.AlreadyEnteredDifferently");
}
