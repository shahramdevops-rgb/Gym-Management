import type { DiscountCode } from "@/features/discounts/api";
import { codeSmsLine } from "@/features/discounts/smsText";
import { fitsBroadcast } from "@/features/sms/broadcastText";

import type { Announcement } from "./api";

/**
 * The ready text of an announcement's SMS (BUSINESS_RULES.md §19, roadmap 17.10): the whole of it when it
 * fits an SMS, or its title and where to read the rest. The code is named even when only the part left
 * out named it.
 */
export function announcementSmsText(
  { title, text }: Pick<Announcement, "title" | "text">,
  code: DiscountCode | null,
): string {
  const lines = (...own: string[]) =>
    code === null || own.some((line) => line.includes(code.code))
      ? own
      : [...own, codeSmsLine(code)];
  const whole = lines(title, text).join("\n");

  return fitsBroadcast(whole) ? whole : [...lines(title), "ادامه‌اش در اپ باشگاه."].join("\n");
}
