import { formatMoney } from "@/lib/format";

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
