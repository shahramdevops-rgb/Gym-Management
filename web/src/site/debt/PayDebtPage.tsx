import { ArrowRight, CircleCheck, Clock } from "lucide-react";
import { useState } from "react";
import { Link, Navigate } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { errorMessage } from "@/lib/errors";
import { formatDate, formatMoney } from "@/lib/format";
import { addMoney } from "@/lib/money";

import { useSiteMe } from "../auth/api";
import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { HomeButton, Outcome, OutcomeRow } from "../purchases/Outcome";
import { useMyDebt, type MyDebt, type MyDebtItem } from "../records/api";
import { cafeItemsLine, debtItemLabel } from "../records/labels";
import {
  leastOnline,
  usePayDebtFromWallet,
  usePayDebtOnline,
  type DebtPaidFromWallet,
} from "./api";
import { payableDebt } from "./payable";

/**
 * «پرداخت بدهی» (BUSINESS_RULES.md §17 *Paying a debt*, §18 *Paying from it*, roadmap 17.7), opened from
 * «بدهی من»: every item that is paid in the app, all ticked, each paid whole; then from the wallet when
 * it holds enough, or at the bank. What is paid at the desk only is listed under them, since it is still
 * owed.
 */
export function PayDebtPage() {
  const me = useSiteMe();

  // A trainer who is no member owes nothing here.
  if (me.data !== undefined && me.data.member === null) {
    return <Navigate to={sitePaths.home} replace />;
  }

  return (
    <SiteFrame>
      <div className="flex items-center gap-2">
        <Button asChild variant="ghost" size="sm">
          <Link to={sitePaths.home} aria-label="بازگشت">
            <ArrowRight aria-hidden />
          </Link>
        </Button>
        <h1 className="text-xl font-bold">پرداخت بدهی</h1>
      </div>
      <Paying />
    </SiteFrame>
  );
}

/** What a payment from the wallet has come to stands before the list, which is already without it. */
function Paying() {
  const debt = useMyDebt();
  const fromWallet = usePayDebtFromWallet();

  if (fromWallet.data !== undefined) {
    return <PaidFromWallet paid={fromWallet.data} />;
  }

  if (debt.data === undefined) {
    return debt.isError ? (
      <Alert variant="destructive">{errorMessage(debt.error)}</Alert>
    ) : (
      <LoadingState />
    );
  }

  return <PickAndPay debt={debt.data} fromWallet={fromWallet} />;
}

function PickAndPay({
  debt,
  fromWallet,
}: {
  debt: MyDebt;
  fromWallet: ReturnType<typeof usePayDebtFromWallet>;
}) {
  const online = usePayDebtOnline();
  // The ones left out, not the ones chosen: something new in the list starts ticked, as all do.
  const [leftOut, setLeftOut] = useState<ReadonlySet<string>>(new Set());

  const { items } = payableDebt(debt);
  const atTheDesk = debt.items.filter((item) => !item.canPayInApp);
  const chosen = items.filter((item) => !leftOut.has(item.id));
  const total = Number(addMoney(...chosen.map((item) => item.outstanding)));
  const balance = Number(debt.walletBalance);
  const walletHoldsIt = total > 0 && balance >= total;
  const busy = online.isLeaving || fromWallet.isPending;
  // The two ways share the page, so the last one tried is the one it speaks about.
  const problem = online.error ?? fromWallet.error;

  function toggle(id: string, checked: boolean) {
    const next = new Set(leftOut);
    if (checked) {
      next.delete(id);
    } else {
      next.add(id);
    }
    setLeftOut(next);
  }

  return (
    <>
      {problem !== null && !busy && <Alert variant="destructive">{problemText(problem)}</Alert>}

      {debt.isBeingVerified ? (
        <>
          <Outcome
            icon={<Clock aria-hidden className="text-muted-foreground" />}
            title="پرداخت قبلی‌تان رسید"
          >
            بانک هنوز آن را تأیید نهایی نکرده است. معمولاً تا چند دقیقهٔ دیگر بدهی‌تان تسویه می‌شود؛
            تا آن وقت دوباره پرداخت نکنید.
          </Outcome>
          <HomeButton />
        </>
      ) : items.length === 0 ? (
        <p className="text-sm leading-7 text-muted-foreground">
          {atTheDesk.length === 0 ? "بدهی ندارید." : "بدهی‌ای که این‌جا پرداخت می‌شود ندارید."}
        </p>
      ) : (
        <Card accent={false} className="gap-3 shadow-raised">
          <CardHeader>
            <CardTitle role="heading" aria-level={2}>
              کدام را پرداخت می‌کنید؟
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <ul aria-label="بدهی‌هایی که این‌جا پرداخت می‌شوند" className="divide-y">
              {items.map((item) => (
                <li key={item.id}>
                  <label className="flex cursor-pointer items-start gap-3 py-3">
                    <input
                      type="checkbox"
                      className="mt-0.5 size-5 shrink-0 accent-primary"
                      checked={!leftOut.has(item.id)}
                      disabled={busy}
                      onChange={(event) => toggle(item.id, event.target.checked)}
                    />
                    <DebtLine item={item} />
                  </label>
                </li>
              ))}
            </ul>
            <p className="flex items-baseline justify-between gap-2 border-t pt-3">
              <span className="text-sm text-muted-foreground">جمع انتخاب‌شده</span>
              <strong className="text-lg font-bold">{formatMoney(total)}</strong>
            </p>
          </CardContent>
        </Card>
      )}

      {!debt.isBeingVerified && items.length > 0 && (
        <>
          {balance > 0 && total > 0 && (
            <p className="text-center text-sm leading-7">
              {`موجودی کیف پول شما ${formatMoney(balance)} است${walletHoldsIt ? "." : ` و برای این مبلغ ${formatMoney(total - balance)} کم دارد.`}`}
            </p>
          )}

          {walletHoldsIt && (
            <PayFromWallet
              total={total}
              balance={balance}
              disabled={busy}
              isPending={fromWallet.isPending}
              onConfirm={() => {
                online.reset();
                fromWallet.mutate(chosen);
              }}
            />
          )}

          {debt.canPayOnline && total >= leastOnline && (
            <Button
              variant={walletHoldsIt ? "outline" : "default"}
              className="h-12 w-full text-base max-lg:h-12"
              disabled={busy}
              onClick={() => {
                fromWallet.reset();
                online.pay(chosen);
              }}
            >
              {online.isLeaving
                ? "در حال رفتن به درگاه…"
                : `پرداخت ${formatMoney(total)} در درگاه بانکی`}
            </Button>
          )}

          <p className="text-center text-xs leading-6 text-muted-foreground">
            {hint({ total, walletHoldsIt, canPayOnline: debt.canPayOnline })}
          </p>
        </>
      )}

      {atTheDesk.length > 0 && !debt.isBeingVerified && <AtTheDesk items={atTheDesk} />}
    </>
  );
}

/** What stands under the buttons, or in their place when what is ticked cannot be paid here. */
function hint({
  total,
  walletHoldsIt,
  canPayOnline,
}: {
  total: number;
  walletHoldsIt: boolean;
  canPayOnline: boolean;
}): string {
  if (total === 0) {
    return "دست‌کم یکی را تیک بزنید.";
  }
  if (canPayOnline && total >= leastOnline) {
    return "درگاه بانکی بیرون از اپ است و بعد از پرداخت خودتان به اپ برمی‌گردید.";
  }
  if (walletHoldsIt) {
    return "هر چه تیک بزنید کامل پرداخت می‌شود.";
  }

  return canPayOnline
    ? `کمتر از ${formatMoney(leastOnline)} را درگاه نمی‌گیرد؛ آن را در پذیرش باشگاه بپردازید.`
    : "تیک بعضی را بردارید تا کیف پولتان به بقیه برسد، یا در پذیرش باشگاه بپردازید.";
}

/** The desk's own words speak of «این عضو», and a payment whose answer was lost may be why the debt changed. */
function problemText(problem: unknown): string {
  return (problem as { code?: string } | null)?.code === "Settlements.DebtChanged"
    ? "بدهی‌تان در این فاصله تغییر کرد و چیز تازه‌ای پرداخت نشد. فهرست تازه را ببینید و اگر چیزی مانده، دوباره پرداخت را بزنید."
    : errorMessage(problem);
}

function DebtLine({ item }: { item: MyDebtItem }) {
  return (
    <span className="flex min-w-0 flex-1 items-start justify-between gap-3">
      <span className="min-w-0 space-y-0.5">
        <span className="block font-medium">{debtItemLabel(item)}</span>
        <span className="block text-sm text-muted-foreground">
          {formatDate(item.startDate)}
          {item.cafeItems.length > 0 && ` · ${cafeItemsLine(item.cafeItems)}`}
        </span>
      </span>
      <span className="shrink-0 text-sm font-medium">{formatMoney(item.outstanding)}</span>
    </span>
  );
}

/** Someone else's money (§18): the desk takes it and the app does not. */
function AtTheDesk({ items }: { items: MyDebtItem[] }) {
  return (
    <Card accent={false} className="gap-3 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          فقط در پذیرش
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        <ul aria-label="بدهی‌هایی که در پذیرش پرداخت می‌شوند" className="divide-y">
          {items.map((item) => (
            <li key={item.id} className="py-2 first:pt-0 last:pb-0">
              <DebtLine item={item} />
            </li>
          ))}
        </ul>
        <p className="text-xs leading-6 text-muted-foreground">
          این‌ها را از کیف پول یا درگاه نمی‌شود داد؛ در پذیرش باشگاه بپردازید.
        </p>
      </CardContent>
    </Card>
  );
}

/** There is no bank to say yes at, so the question comes first, as for a plan (18.5). */
function PayFromWallet({
  total,
  balance,
  disabled,
  isPending,
  onConfirm,
}: {
  total: number;
  balance: number;
  disabled: boolean;
  isPending: boolean;
  onConfirm: () => void;
}) {
  const [open, setOpen] = useState(false);

  return (
    <>
      <Button
        className="h-12 w-full text-base max-lg:h-12"
        disabled={disabled}
        onClick={() => setOpen(true)}
      >
        {isPending ? "در حال ثبت پرداخت…" : `پرداخت ${formatMoney(total)} از کیف پول`}
      </Button>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>از کیف پول کم شود؟</DialogTitle>
            <DialogDescription className="leading-7">
              {formatMoney(total)} از کیف پول شما برای بدهی‌تان کم می‌شود و{" "}
              {formatMoney(balance - total)} در آن می‌ماند.
            </DialogDescription>
          </DialogHeader>
          <div className="flex flex-wrap gap-2">
            <Button
              onClick={() => {
                setOpen(false);
                onConfirm();
              }}
            >
              بله، پرداخت کن
            </Button>
            <Button variant="outline" onClick={() => setOpen(false)}>
              انصراف
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </>
  );
}

function PaidFromWallet({ paid }: { paid: DebtPaidFromWallet }) {
  return (
    <>
      <Outcome
        icon={<CircleCheck aria-hidden className="text-success" />}
        title="بدهی‌تان پرداخت شد"
      >
        {`${formatMoney(paid.amount)} از کیف پولتان کم شد.`}
      </Outcome>
      <Card accent={false} className="shadow-raised">
        <CardContent>
          <dl className="divide-y text-sm">
            <OutcomeRow term="مانده در کیف پول">{formatMoney(paid.balanceAfter)}</OutcomeRow>
            {Number(paid.remainingDebt) > 0 && (
              <OutcomeRow term="بدهی مانده">{formatMoney(paid.remainingDebt)}</OutcomeRow>
            )}
          </dl>
        </CardContent>
      </Card>
      <HomeButton />
    </>
  );
}
