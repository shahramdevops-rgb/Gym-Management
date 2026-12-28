import { formatDate } from "@/lib/format";

import { discountText, type DiscountCode } from "./api";

/**
 * The ready text of a code's SMS (BUSINESS_RULES.md §10 *The broadcast*, roadmap 17.10), which the Owner
 * may change. A Persian word follows the code's letters each time, or the numbers after them would jump
 * before them on the phone.
 */
export function codeSmsText(
  code: Pick<DiscountCode, "code" | "kind" | "value" | "lastDay">,
): string {
  return `کد تخفیف ${code.code} برای شما: ${discountText(code)} تخفیف پلن باشگاه تا ${formatDate(code.lastDay)}. کد را موقع خرید بگویید یا در اپ بزنید.`;
}

/** The code in one short line, for an SMS that says something else. */
export function codeSmsLine(code: Pick<DiscountCode, "code" | "lastDay">): string {
  return `کد تخفیف ${code.code} تا ${formatDate(code.lastDay)}`;
}
