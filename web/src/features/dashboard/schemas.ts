import { z } from "zod";

import { errorMessages } from "@/lib/errors";

/** Payment.ReferenceNumberMaxLength: the tracking number of a transfer is as long as any other. */
const trackingNumberMaxLength = 100;

/** The Persian text for a code. Throws at import if the catalogue lacks it, so a typo fails every test. */
function message(code: string): string {
  const text = errorMessages[code];
  if (text === undefined) {
    throw new Error(`No Persian message for ${code} in lib/errors.ts.`);
  }
  return text;
}

/** The bank's tracking number of the money sent back to a member's card (BUSINESS_RULES.md §17). */
export const refundSentSchema = z.object({
  trackingNumber: z
    .string()
    .trim()
    .min(1, message("OnlinePayments.RefundTrackingNumberRequired"))
    .max(trackingNumberMaxLength, message("OnlinePayments.RefundTrackingNumberTooLong")),
});
