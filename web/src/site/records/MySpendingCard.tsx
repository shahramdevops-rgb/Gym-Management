import { useState } from "react";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatMoney, gymToday } from "@/lib/format";

import { MonthNavigator } from "../attendance/AttendanceMonth";
import { monthOf, monthRange } from "../attendance/labels";
import { useMySpending } from "./api";
import { spendingLabels } from "./labels";

/**
 * «هزینه‌های من» (BUSINESS_RULES.md §15 *What the month cost*, roadmap 15.5c): what the member paid
 * the gym in a Jalali month and what for, opening on this month and back month by month. What is
 * still owed is in «بدهی من» above it, and the trainer's fee is in neither: the gym never sees it,
 * and the last line says so, or the total would read as everything they spent.
 */
export function MySpendingCard() {
  const thisMonth = monthOf(gymToday());
  const [month, setMonth] = useState(thisMonth);
  const spending = useMySpending(monthRange(month));

  return (
    <Card accent={false} className="gap-3 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          هزینه‌های من
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        <MonthNavigator month={month} thisMonth={thisMonth} onChange={setMonth} />

        {spending.data === undefined ? (
          spending.isError ? (
            <Alert variant="destructive">{errorMessage(spending.error)}</Alert>
          ) : (
            <LoadingState className="py-2" />
          )
        ) : spending.data.parts.length === 0 ? (
          <p className="text-sm text-muted-foreground">در این ماه هزینه‌ای نداشته‌اید.</p>
        ) : (
          <>
            <p className="flex items-baseline justify-between gap-2">
              <span className="text-sm text-muted-foreground">جمع پرداختی</span>
              <strong className="text-lg font-bold">{paidOrGivenBack(spending.data.total)}</strong>
            </p>
            <ul aria-label="هزینه‌های من" className="divide-y">
              {spending.data.parts.map((part) => (
                <li
                  key={part.source}
                  className="flex items-baseline justify-between gap-3 py-2 first:pt-0 last:pb-0"
                >
                  <span>{spendingLabels[part.source]}</span>
                  <span className="shrink-0 text-sm font-medium">
                    {paidOrGivenBack(part.amount)}
                  </span>
                </li>
              ))}
            </ul>
          </>
        )}

        <p className="text-xs text-muted-foreground">
          پولی که به باشگاه داده‌اید؛ شهریه‌ی مربی که به خود او می‌دهید در این جمع نیست.
        </p>
      </CardContent>
    </Card>
  );
}

/** A month can give back more than it took (a plan paid in Azar, cancelled in Dey): in words, not a minus. */
function paidOrGivenBack(amount: number | string): string {
  const value = Number(amount);

  return value < 0 ? `${formatMoney(-value)} برگشت` : formatMoney(amount);
}
