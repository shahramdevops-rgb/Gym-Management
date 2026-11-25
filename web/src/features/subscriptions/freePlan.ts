/**
 * The first day every «جدید» badge of «پلن رایگان» is gone (`NewBadge`): the profile's button, the
 * locker box's button, the members' filter and the free plan's item in the lockers' legend
 * (BUSINESS_RULES.md §4 *Free plan*, §6, task 6.5.39). One
 * week after the release that brings it: set to that release's night plus a week when it is
 * released.
 */
export const freePlanNewUntil = "2026-12-04";

/** What the free plan form hands on: the sessions, as any plan's, and why it is free. */
export interface FreePlanChoice {
  sessionCount: number;
  reason: string;
}
