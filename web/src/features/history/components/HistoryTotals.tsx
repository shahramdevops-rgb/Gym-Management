import type { LucideIcon } from "lucide-react";

import { NewBadge } from "@/components/NewBadge";
import { StatTile } from "@/components/StatTile";
import { formatMoney } from "@/lib/format";

export interface HistoryTotal {
  label: string;
  amount: number | string;
  icon: LucideIcon;
  /** Marks the tile «جدید» until this ISO date (`NewBadge`). */
  newUntil?: string;
  /** One small line under the amount, about a part of it. */
  note?: string;
}

/**
 * The totals row under a section's table (BUSINESS_RULES.md §12 Totals in the history): what
 * every row the filters let through comes to, all pages together, not only the one on screen.
 * Each total is a tile in the page's colour (roadmap 13.2e).
 *
 * Three tiles to a row: a fourth and fifth (the sales' prior debt, 6.5.41) start a second row,
 * each under the tile it goes with. On a phone every tile takes the whole line.
 */
export function HistoryTotals({ totals }: { totals: HistoryTotal[] }) {
  return (
    <section aria-label="جمع" className="space-y-2">
      <p className="text-sm font-medium">جمع همهٔ ردیف‌ها</p>
      <dl className="grid gap-3 sm:grid-cols-3">
        {totals.map((total) => (
          <StatTile
            key={total.label}
            label={total.label}
            value={formatMoney(total.amount)}
            icon={total.icon}
            badge={total.newUntil && <NewBadge until={total.newUntil} />}
            note={total.note}
          />
        ))}
      </dl>
    </section>
  );
}
