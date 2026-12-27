import { ArrowRight, Clock, Minus, Plus } from "lucide-react";
import { useState, type ReactNode } from "react";
import { Link, Navigate, useSearchParams } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatDate, formatMoney, toPersianDigits } from "@/lib/format";
import { cn } from "@/lib/utils";

import { useSiteMe } from "../auth/api";
import { SiteFrame } from "../components/SiteFrame";
import { gymSiteAddress, sitePaths } from "../paths";
import { chargeForMissing, isFull, useChargeOnline } from "../wallet/onlineCharge";
import { usePlanOffer, useStartPurchase, type PlanOffer } from "./api";
import { useBackFromTheBank } from "./backFromTheBank";
import { DiscountCode } from "./DiscountCode";
import { leaveForPayment } from "./leave";
import { AskAboutTheNextPlan } from "./NextPlanQuestion";
import { useDiscountCode } from "./useDiscountCode";
import { commonSessions, daysFor, earlierPaymentRecorded, membersOnly, priceFor } from "./offer";
import { HomeButton, Outcome, OutcomeRow, PlanBought } from "./Outcome";
import { PayFromWallet } from "./PayFromWallet";
import { useWalletPurchase, type WalletPurchase } from "./walletPurchase";

/**
 * «خرید پلن» (BUSINESS_RULES.md §17, roadmap 17.3): the member picks the number of sessions, sees the
 * days, the first day and the price as they pick, and pays at the bank or, when it holds enough, from
 * their wallet (§18, roadmap 18.5); one that holds too little can be charged with what is missing, and
 * the member comes back here (18.6). Someone who cannot buy now reads why instead, and someone with a
 * plan in the line is asked first whether they want the next one too (17.6). Opened from «اشتراک من» and from the public page's `/app/buy`, after signing in.
 */
export function BuyPage() {
  const me = useSiteMe();

  // A trainer who is no member has no plan to buy.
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
        <h1 className="text-xl font-bold">خرید پلن</h1>
      </div>

      {me.data?.member != null ? (
        <Buying memberId={me.data.member.memberId} />
      ) : me.isError ? (
        <Alert variant="destructive">{errorMessage(me.error)}</Alert>
      ) : (
        <LoadingState />
      )}
    </SiteFrame>
  );
}

/**
 * What a purchase from the wallet has come to stands before the offer: once it is written, the offer is
 * already about the next plan.
 */
function Buying({ memberId }: { memberId: string }) {
  const offer = usePlanOffer();
  const wallet = useWalletPurchase(memberId);
  const [search] = useSearchParams();

  if (wallet.bought !== undefined) {
    return (
      <PlanBought plan={wallet.bought}>
        {Number(wallet.bought.discountAmount) > 0 && (
          <OutcomeRow term="تخفیف">{formatMoney(wallet.bought.discountAmount)}</OutcomeRow>
        )}
        <OutcomeRow term="پرداخت از کیف پول">{formatMoney(wallet.bought.amount)}</OutcomeRow>
        <OutcomeRow term="مانده در کیف پول">{formatMoney(wallet.bought.balanceAfter)}</OutcomeRow>
      </PlanBought>
    );
  }

  if (wallet.unanswered !== null) {
    return <Unanswered purchase={wallet.unanswered} wallet={wallet} />;
  }

  if (offer.data === undefined) {
    return offer.isError ? (
      <Alert variant="destructive">{errorMessage(offer.error)}</Alert>
    ) : (
      <LoadingState />
    );
  }

  return offer.data.refusal !== null ? (
    <CannotBuy refusal={offer.data.refusal} />
  ) : (
    // Back from charging the wallet for a plan, the question was answered before they left (18.6).
    <AskAboutTheNextPlan isAnswered={search.has("sessions")}>
      <PlanPicker offer={offer.data} wallet={wallet} />
    </AskAboutTheNextPlan>
  );
}

/**
 * The answer of a purchase from the wallet was lost, so nobody here knows whether the plan is bought.
 * Sending the very same again finds out, and buys it only if it is not (§18 *Paying from it*).
 */
function Unanswered({
  purchase,
  wallet,
}: {
  purchase: WalletPurchase;
  wallet: ReturnType<typeof useWalletPurchase>;
}) {
  return (
    <>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="نتیجهٔ خرید به گوشی شما نرسید"
      >
        خرید پلن {toPersianDigits(purchase.sessionCount)} جلسه با {formatMoney(purchase.amount)} از
        کیف پول فرستاده شد، ولی جوابش نیامد. دوباره بفرستید: اگر ثبت شده باشد همان پلن را می‌بینید و
        دو بار خریده نمی‌شود.
      </Outcome>
      {wallet.error !== null && !wallet.isPending && (
        <Alert variant="destructive">{errorMessage(wallet.error)}</Alert>
      )}
      <Button className="w-full" disabled={wallet.isPending} onClick={() => wallet.buy(purchase)}>
        {wallet.isPending ? "در حال پرسیدن…" : "دوباره بفرست"}
      </Button>
      <HomeButton quiet />
      <Button
        variant="ghost"
        className="w-full text-muted-foreground"
        disabled={wallet.isPending}
        onClick={wallet.startNew}
      >
        خرید دیگری می‌خواهم
      </Button>
    </>
  );
}

function CannotBuy({ refusal }: { refusal: string }) {
  return (
    <>
      <Alert role="status">{errorMessage({ code: refusal })}</Alert>
      {refusal === membersOnly && (
        <Button asChild variant="outline" className="w-full">
          <a href={`${gymSiteAddress}contact/`} target="_blank" rel="noopener">
            آدرس و تلفن باشگاه
          </a>
        </Button>
      )}
      <HomeButton quiet />
    </>
  );
}

function PlanPicker({
  offer,
  wallet,
}: {
  offer: PlanOffer;
  wallet: ReturnType<typeof useWalletPurchase>;
}) {
  const min = Number(offer.minSessions);
  const max = Number(offer.maxSessions);
  const [search] = useSearchParams();
  const [sessions, setSessions] = useState(() => firstSessions(offer, search.get("sessions")));
  const start = useStartPurchase();
  const online = useChargeOnline();
  useBackFromTheBank(start.data === undefined ? undefined : sitePaths.purchase(start.data.id));

  const days = daysFor(offer, sessions);
  const discount = useDiscountCode(sessions, search.get("code") ?? "");
  const price = discount.price === null ? priceFor(offer, sessions) : Number(discount.price.price);
  const leaving = start.isPending || start.isSuccess;
  const busy = leaving || online.isLeaving || wallet.isPending;
  const balance = offer.wallet === null ? undefined : Number(offer.wallet.balance);
  const walletHoldsIt = balance !== undefined && price !== undefined && balance >= price;
  const missing =
    balance === undefined || price === undefined || walletHoldsIt ? 0 : price - balance;
  // A charge pays what they owe before anything is left on the wallet for the plan (§18 *By itself*).
  const debt = Number(offer.wallet?.payableDebt ?? 0);
  const toCharge =
    missing === 0 ? null : chargeForMissing(missing + debt, offer.wallet?.onlineCharge ?? null);
  // The ways to pay share the page, so the last one tried is the one it speaks about.
  const problem = start.error ?? online.error ?? wallet.error;

  const toBuy = (amount: number) => ({
    sessionCount: sessions,
    amount,
    startDate: offer.startDate,
    discountCode: discount.price?.code,
  });

  const chargeTheRest = (amount: number) => {
    wallet.startNew();
    start.reset();
    online.charge({ amount: String(amount), forPlan: { sessions, code: discount.price?.code } });
  };

  const payAtTheBank = () => {
    wallet.startNew();
    online.reset();
    start.mutate(
      {
        sessionCount: sessions,
        amount: price,
        startDate: offer.startDate,
        discountCode: discount.price?.code,
      },
      { onSuccess: (purchase) => leaveForPayment(purchase.payUrl) },
    );
  };

  // They have the plan they came for: no button here for a second one by mistake. Someone who does
  // want the next plan too finds «خرید پلن جدید» on the home.
  if ((problem as { code?: string } | null)?.code === earlierPaymentRecorded) {
    return <CannotBuy refusal={earlierPaymentRecorded} />;
  }

  return (
    <>
      <Card accent={false} className="gap-4 shadow-raised">
        <CardHeader>
          <CardTitle role="heading" aria-level={2}>
            چند جلسه؟
          </CardTitle>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="flex items-center justify-center gap-5">
            <Step
              label="یک جلسه کمتر"
              disabled={busy || sessions <= min}
              onClick={() => setSessions(sessions - 1)}
            >
              <Minus aria-hidden />
            </Step>
            <output aria-label="تعداد جلسه" className="min-w-24 text-center">
              <span className="text-4xl font-bold">{toPersianDigits(sessions)}</span>
              <span className="text-muted-foreground"> جلسه</span>
            </output>
            <Step
              label="یک جلسه بیشتر"
              disabled={busy || sessions >= max}
              onClick={() => setSessions(sessions + 1)}
            >
              <Plus aria-hidden />
            </Step>
          </div>

          <div role="group" aria-label="تعدادهای رایج" className="grid grid-cols-6 gap-2">
            {commonSessions.map((count) => (
              <button
                key={count}
                type="button"
                aria-label={`${toPersianDigits(count)} جلسه`}
                aria-pressed={count === sessions}
                disabled={busy}
                onClick={() => setSessions(count)}
                className={cn(
                  "h-11 cursor-pointer rounded-lg border text-sm font-semibold transition-colors outline-none focus-visible:ring-[3px] focus-visible:ring-ring/30 disabled:pointer-events-none disabled:opacity-50",
                  count === sessions
                    ? "border-primary bg-primary text-primary-foreground"
                    : "bg-card hover:bg-muted/40",
                )}
              >
                {toPersianDigits(count)}
              </button>
            ))}
          </div>

          <dl className="grid grid-cols-3 gap-2 text-center">
            <Box term="مهلت">{days === undefined ? "—" : `${toPersianDigits(days)} روز`}</Box>
            <Box term="شروع">{formatDate(offer.startDate)}</Box>
            <Box term="هر جلسه">{formatMoney(offer.sessionPrice)}</Box>
          </dl>
        </CardContent>
      </Card>

      <DiscountCode discount={discount} disabled={busy} />

      {problem !== null && !busy && <Alert variant="destructive">{errorMessage(problem)}</Alert>}

      {balance !== undefined && (
        <p className="text-center text-sm leading-7">
          {walletHoldsIt || price === undefined
            ? `موجودی کیف پول شما ${formatMoney(balance)} است.`
            : `موجودی کیف پول شما ${formatMoney(balance)} است و برای این پلن ${formatMoney(missing)} کم دارد. ${toCharge === null ? whatToDoAboutTheRest(offer) : ""}`.trimEnd()}
        </p>
      )}

      {toCharge !== null && (
        <div className="space-y-1">
          <Button
            variant="outline"
            className="h-12 w-full text-base max-lg:h-12"
            disabled={busy || !discount.isSettled}
            onClick={() => chargeTheRest(toCharge)}
          >
            {online.isLeaving
              ? "در حال رفتن به درگاه…"
              : `شارژ کیف پول با ${formatMoney(toCharge)}`}
          </Button>
          <p className="text-center text-xs leading-6 text-muted-foreground">
            {debt > 0 &&
              `${formatMoney(debt)} آن بدهی‌ای است که دارید و اول از همین شارژ تسویه می‌شود. `}
            {toCharge > missing + debt &&
              "این کمترین شارژ باشگاه است و بقیه‌اش در کیف پولتان می‌ماند. "}
            بعد از شارژ به همین خرید برمی‌گردید و از کیف پول پرداخت می‌کنید.
          </p>
        </div>
      )}

      {walletHoldsIt &&
        (wallet.isPending ? (
          <Button className="h-12 w-full text-base max-lg:h-12" disabled>
            در حال ثبت خرید…
          </Button>
        ) : (
          <PayFromWallet
            purchase={toBuy(price)}
            balance={balance}
            disabled={busy || !discount.isSettled}
            onConfirm={() => {
              start.reset();
              online.reset();
              wallet.buy(toBuy(price));
            }}
          />
        ))}

      {offer.canPayOnline && (
        <Button
          variant={walletHoldsIt ? "outline" : "default"}
          className="h-12 w-full text-base max-lg:h-12"
          disabled={busy || !discount.isSettled}
          onClick={payAtTheBank}
        >
          {leaving
            ? "در حال رفتن به درگاه…"
            : balance !== undefined
              ? `پرداخت ${formatMoney(price)} در درگاه بانکی`
              : `پرداخت ${formatMoney(price)}`}
        </Button>
      )}

      <p className="text-center text-xs leading-6 text-muted-foreground">
        {offer.canPayOnline &&
          (walletHoldsIt
            ? "درگاه بانکی بیرون از اپ است و بعد از پرداخت خودتان به اپ برمی‌گردید. "
            : "پرداخت در درگاه بانکی است و بعد از آن خودتان به اپ برمی‌گردید. ")}
        تا از پلن استفاده نکرده‌اید می‌توانید لغوش کنید
        {walletHoldsIt && " و پولی که از کیف پول داده‌اید به همان برمی‌گردد"}:{" "}
        <a
          href={`${gymSiteAddress}returns/`}
          target="_blank"
          rel="noopener"
          className="underline underline-offset-4"
        >
          لغو و برگشت پول
        </a>
      </p>
    </>
  );
}

function Step({
  label,
  disabled,
  onClick,
  children,
}: {
  label: string;
  disabled: boolean;
  onClick: () => void;
  children: ReactNode;
}) {
  return (
    <Button
      type="button"
      variant="outline"
      aria-label={label}
      className="size-12 rounded-full p-0 max-lg:h-12 [&_svg]:size-5"
      disabled={disabled}
      onClick={onClick}
    >
      {children}
    </Button>
  );
}

/** The number the page opens on: the one the member had picked before they charged for it, or the usual. */
function firstSessions(offer: PlanOffer, asked: string | null): number {
  const sessions = Number(asked);

  return asked !== null &&
    Number.isInteger(sessions) &&
    sessions >= Number(offer.minSessions) &&
    sessions <= Number(offer.maxSessions)
    ? sessions
    : Number(offer.suggestedSessions);
}

/**
 * A wallet that holds too little for the plan picked: a purchase is never paid half from it and half at
 * the bank (§18). It is charged at the desk, or in more than one go from «کیف پول من» when one charge
 * here is not enough; the bank has its own button.
 */
function whatToDoAboutTheRest(offer: PlanOffer): string {
  const online = offer.wallet?.onlineCharge ?? null;
  const ways = [
    ...(offer.wallet?.canBeCharged !== true || (online !== null && isFull(online))
      ? []
      : online === null
        ? ["برای شارژ به پذیرش باشگاه بیایید"]
        : ["کیف پول را در چند بار از «کیف پول من» یا در پذیرش شارژ کنید"]),
    ...(offer.canPayOnline ? [] : ["جلسه‌های کمتری انتخاب کنید"]),
  ];

  return ways.length === 0 ? "" : `${ways.join(" یا ")}.`;
}

/** One small box of the three, as «اشتراک من» has them. */
function Box({ term, children }: { term: string; children: ReactNode }) {
  return (
    <div className="flex flex-col items-center justify-center gap-1 rounded-lg border p-2">
      <dt className="text-xs text-muted-foreground">{term}</dt>
      <dd className="text-sm font-medium">{children}</dd>
    </div>
  );
}
