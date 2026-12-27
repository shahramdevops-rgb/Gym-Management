import type { PlanOffer } from "./api";

/** The numbers most plans are sold with, as boxes; any other from 5 to 30 with − and +. */
export const commonSessions = [8, 10, 12, 16, 20, 30] as const;

/** How many days a plan of so many sessions lasts, from the table the server sent (§3). */
export function daysFor(offer: PlanOffer, sessions: number): number | undefined {
  const row = offer.durations.find((duration) => sessions <= Number(duration.maxSessions));

  return row === undefined ? undefined : Number(row.days);
}

/**
 * What a plan of so many sessions costs, for showing: the server works it out again and fixes it
 * when the purchase starts.
 */
export function priceFor(offer: PlanOffer, sessions: number): number | undefined {
  return offer.sessionPrice === null ? undefined : Number(offer.sessionPrice) * sessions;
}

/** The refusal of a site user (§16), who buys their first plan at the desk. */
export const membersOnly = "OnlinePayments.MembersOnly";

/** The refusal of a member with as many plans in the line as can be bought online. */
export const tooManyPlansWaiting = "OnlinePayments.TooManyPlansWaiting";

/** The refusal of a member whose earlier payment the bank confirmed just now: its plan is there. */
export const earlierPaymentRecorded = "OnlinePayments.EarlierPaymentRecorded";

/** The refusal of a member whose last payment has come and is still being verified. */
export const earlierPaymentUnsettled = "OnlinePayments.EarlierPaymentUnsettled";
