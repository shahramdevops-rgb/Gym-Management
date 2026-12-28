import { formatMoney } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";

import { handoverItemLabel, type HandoverItem } from "../cancelledMoney";

/** What was paid in one go and is owed again once it is undone (BUSINESS_RULES.md §18). */
export function HandoverItems({ items }: { items: HandoverItem[] }) {
  return (
    <ul aria-label="دوباره بدهی می‌شود" className="divide-y rounded-lg border px-3 text-sm">
      {items.map((item) => (
        <li key={item.paymentId} className="flex justify-between gap-3 py-1.5">
          <span>{handoverItemLabel(item)}</span>
          <span className="shrink-0 font-medium whitespace-nowrap">{formatMoney(item.amount)}</span>
        </li>
      ))}
    </ul>
  );
}

/**
 * What else came in the same go and is on the wallet by now, its item having been cancelled before
 * (§18): undoing the rest leaves it there, and only the Owner can take it off. Nothing when there is none.
 */
export function AlreadyOnWalletNote({ amount }: { amount: number | string }) {
  return isPositiveMoney(amount) ? (
    <p className="font-medium text-warning-ink">
      {formatMoney(amount)} دیگر از همین پول قبلاً با یک لغو به کیف پول عضو رفته است و از آن کم
      نمی‌شود. در پرونده‌اش، «پس دادن موجودی» را بزنید و «اصلاح پولی است که پذیرش اشتباه ثبت کرده»
      را تیک بزنید.
    </p>
  ) : null;
}
