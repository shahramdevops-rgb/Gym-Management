import { formatDateTime, toPersianDigits } from "@/lib/format";

import type { PaymentHistoryItem } from "../api";

/**
 * Under a refund of a plan bought on the site: whether the Owner's transfer to the member's card is
 * recorded yet, and its tracking number (BUSINESS_RULES.md §17 *Cancelling*). The refund itself was
 * written with the cancel; the money goes back later, outside the gateway.
 */
export function OnlineRefundNote({
  refund,
}: {
  refund: NonNullable<PaymentHistoryItem["onlineRefund"]>;
}) {
  return refund.sentAt === null ? (
    <p className="font-medium text-warning-ink">هنوز به کارت عضو واریز نشده</p>
  ) : (
    <p>
      به کارت عضو واریز شد · {formatDateTime(refund.sentAt)} · پیگیری{" "}
      {toPersianDigits(refund.trackingNumber ?? "")}
    </p>
  );
}
