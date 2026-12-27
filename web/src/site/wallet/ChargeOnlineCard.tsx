import { useState, type FormEvent } from "react";

import { MoneyField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatMoney } from "@/lib/format";
import { normalizeMoney } from "@/lib/money";

import {
  chargeProblem,
  chargeRangeText,
  isFull,
  useChargeOnline,
  type OnlineChargeRange,
} from "./onlineCharge";

/**
 * «شارژ آنلاین» on «کیف پول من» (BUSINESS_RULES.md §18 *Charging it*, roadmap 18.6): one amount, then the
 * bank. Shown only while the gym takes charges online; what fits is said before it is typed, and so is
 * what of the charge pays a debt at once (18.8).
 */
export function ChargeOnlineCard({
  range,
  balance,
  payableDebt,
}: {
  range: OnlineChargeRange;
  balance: number;
  payableDebt: number;
}) {
  const [text, setText] = useState("");
  const [problem, setProblem] = useState<string | null>(null);
  const online = useChargeOnline();
  const amount = normalizeMoney(text);

  function submit(event: FormEvent) {
    event.preventDefault();
    const found = chargeProblem(text, range);
    setProblem(found);
    if (found === null) {
      online.charge({ amount });
    }
  }

  return (
    <Card accent={false} className="gap-3 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          شارژ آنلاین
        </CardTitle>
      </CardHeader>
      <CardContent>
        {online.error !== null && !online.isLeaving && (
          <Alert variant="destructive" className="mb-4">
            {errorMessage(online.error)}
          </Alert>
        )}
        {isFull(range) ? (
          <p className="text-sm leading-7 text-muted-foreground">
            کیف پولتان پر است و شارژ دیگری در آن جا نمی‌شود. بعد از خرج کردن از آن، دوباره می‌توانید
            شارژ کنید.
          </p>
        ) : (
          <form aria-label="شارژ آنلاین" className="space-y-4" onSubmit={submit} noValidate>
            {payableDebt > 0 && (
              <p className="text-sm leading-7">
                {debtText(
                  payableDebt,
                  chargeProblem(text, range) === null ? balance + Number(amount) : null,
                )}
              </p>
            )}
            <MoneyField
              label="مبلغ شارژ (تومان)"
              value={text}
              error={problem ?? undefined}
              disabled={online.isLeaving}
              onChange={(value) => {
                setText(value);
                setProblem(null);
              }}
            />
            <Button
              type="submit"
              className="h-12 w-full text-base max-lg:h-12"
              disabled={online.isLeaving}
            >
              {online.isLeaving
                ? "در حال رفتن به درگاه…"
                : chargeProblem(text, range) === null
                  ? `پرداخت ${formatMoney(amount)}`
                  : "پرداخت"}
            </Button>
            <p className="text-xs leading-6 text-muted-foreground">
              الان می‌توانید {chargeRangeText(range)} شارژ کنید. پرداخت در درگاه بانکی است و بعد از
              آن خودتان به اپ برمی‌گردید. اگر روزی بخواهید موجودی را پس بگیرید، باشگاه آن را با
              انتقال بانکی به حسابتان برمی‌گرداند.
            </p>
          </form>
        )}
      </CardContent>
    </Card>
  );
}

/** The debt comes first out of any charge: said before the bank, and in figures once an amount is typed. */
function debtText(debt: number, balanceThen: number | null): string {
  const owes = `${formatMoney(debt)} بدهی دارید که از همین شارژ تسویه می‌شود`;
  if (balanceThen === null) {
    return `${owes} و بقیه‌اش در کیف پولتان می‌ماند.`;
  }

  return balanceThen >= debt
    ? `${owes} و ${formatMoney(balanceThen - debt)} در کیف پولتان می‌ماند.`
    : `${owes}؛ ${formatMoney(balanceThen)} آن الان و ${formatMoney(debt - balanceThen)} هنوز بدهی می‌ماند.`;
}
