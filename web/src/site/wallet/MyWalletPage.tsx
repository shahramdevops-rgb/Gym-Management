import { ArrowRight } from "lucide-react";
import { useState } from "react";
import { Link, Navigate } from "react-router";

import { Pager } from "@/components/Pager";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatDateTime, formatMoney, toPersianDigits } from "@/lib/format";
import { cn } from "@/lib/utils";

import { useSiteMe } from "../auth/api";
import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { cafeLabel, paymentMethodLabels, planLabel, serviceLabel } from "../records/labels";
import { ChargeOnlineCard } from "./ChargeOnlineCard";
import { useMyWallet, useMyWalletMovements, type MyWallet, type MyWalletMovement } from "./api";

/**
 * «کیف پول من» (BUSINESS_RULES.md §18 *In the app*, roadmap 18.5): the balance, what it is for, and
 * every movement with what was left after it, so a member sees money taken from their wallet that they
 * did not spend. It is charged at the desk or, while the gym lets it, here at the gateway (18.6), and
 * spent on a plan from «خرید پلن».
 */
export function MyWalletPage() {
  const me = useSiteMe();
  const wallet = useMyWallet();

  // A trainer who is no member has none, and nobody is told of a wallet the gym has not opened.
  if (
    (me.data !== undefined && me.data.member === null) ||
    (wallet.data !== undefined && !wallet.data.isShown)
  ) {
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
        <h1 className="text-xl font-bold">کیف پول من</h1>
      </div>

      {wallet.data === undefined ? (
        wallet.isError ? (
          <Alert variant="destructive">{errorMessage(wallet.error)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : (
        <>
          <Balance wallet={wallet.data} />
          {wallet.data.onlineCharge !== null && (
            <ChargeOnlineCard
              range={wallet.data.onlineCharge}
              balance={Number(wallet.data.balance)}
              payableDebt={Number(wallet.data.payableDebt)}
            />
          )}
          <Movements />
        </>
      )}
    </SiteFrame>
  );
}

function Balance({ wallet }: { wallet: MyWallet }) {
  return (
    <Card accent={false} className="shadow-raised">
      <CardContent className="space-y-3 text-center">
        <p className="text-sm text-muted-foreground">موجودی</p>
        <p role="status" aria-label="موجودی کیف پول" className="text-3xl font-bold">
          {formatMoney(wallet.balance)}
        </p>
        <div className="text-sm leading-7 text-muted-foreground">
          <p>{howToCharge(wallet)}</p>
          <p>
            پلن، تک‌جلسه‌ای، هوازی و بوفه‌ای که باشگاه برایتان ثبت کند، خودکار از آن کم می‌شود؛
            فروشگاه، آنالیز و متفرقه نه.
          </p>
        </div>
      </CardContent>
    </Card>
  );
}

function howToCharge(wallet: MyWallet): string {
  if (!wallet.canBeCharged) {
    return "شارژ کیف پول فعلاً بسته است، ولی موجودی‌تان را می‌توانید خرج کنید.";
  }

  return wallet.onlineCharge === null
    ? "برای شارژ به پذیرش باشگاه بیایید."
    : "از همین صفحه یا در پذیرش باشگاه شارژ می‌شود.";
}

function Movements() {
  const [page, setPage] = useState(1);
  const movements = useMyWalletMovements(page);

  return (
    <Card accent={false} className="gap-3 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          گردش
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-4">
        {movements.data === undefined ? (
          movements.isError ? (
            <Alert variant="destructive">{errorMessage(movements.error)}</Alert>
          ) : (
            <LoadingState className="py-2" />
          )
        ) : movements.data.items.length === 0 ? (
          <p className="text-sm text-muted-foreground">هنوز گردشی ندارد.</p>
        ) : (
          <>
            <ul aria-label="گردش کیف پول" className="divide-y">
              {movements.data.items.map((movement) => (
                <MovementRow key={movement.id} movement={movement} />
              ))}
            </ul>
            <Pager page={page} pageCount={movements.data.pageCount} onPageChange={setPage} />
          </>
        )}
      </CardContent>
    </Card>
  );
}

function MovementRow({ movement }: { movement: MyWalletMovement }) {
  const adds = movement.kind === "Charge" || movement.kind === "Returned";
  // Money that came in or went out had a way to; what was paid from the wallet had none.
  const handedOver = movement.kind === "Charge" || movement.kind === "Withdrawal";

  return (
    <li className="space-y-1 py-3 first:pt-0 last:pb-0">
      <div className="flex items-baseline justify-between gap-3">
        <span className="min-w-0 font-medium">{movementLabel(movement)}</span>
        {/* The sign says which way it went; the colour only repeats it. */}
        <span
          className={cn(
            "shrink-0 text-sm font-medium whitespace-nowrap",
            adds && "text-success-ink",
          )}
        >
          {adds ? "+ " : "− "}
          {formatMoney(movement.amount)}
        </span>
      </div>
      <div className="flex flex-wrap justify-between gap-x-3 text-sm text-muted-foreground">
        <span>
          {formatDateTime(movement.paidAt)}
          {handedOver && ` · ${paymentMethodLabels[movement.method]}`}
          {movement.referenceNumber !== null &&
            ` · پیگیری ${toPersianDigits(movement.referenceNumber)}`}
        </span>
        <span className="whitespace-nowrap">مانده: {formatMoney(movement.balanceAfter)}</span>
      </div>
    </li>
  );
}

/** «شارژ», «شارژ آنلاین», «پس دادن موجودی», «پرداخت بوفه», «برگشت اشتراک ۱۲ جلسه - ۳۰ روزه»: as the panel says them. */
function movementLabel(movement: MyWalletMovement): string {
  switch (movement.kind) {
    case "Charge":
      return movement.method === "Online" ? "شارژ آنلاین" : "شارژ";
    case "Withdrawal":
      return "پس دادن موجودی";
    case "Spent":
      return `پرداخت ${itemLabel(movement)}`;
    case "Returned":
      return `برگشت ${itemLabel(movement)}`;
  }
}

function itemLabel(movement: MyWalletMovement): string {
  switch (movement.targetKind) {
    case "Subscription":
      return movement.subscriptionPlan === null
        ? "اشتراک"
        : `اشتراک ${planLabel(movement.subscriptionPlan)}`;
    case "ServiceCharge":
      return serviceLabel(movement.serviceKind, null);
    case "CafeOrder":
      return cafeLabel;
    // A charge or a giving back, which name themselves.
    case "Wallet":
      return "کیف پول";
  }
}
