import { ArrowRight, Minus, Plus } from "lucide-react";
import { useEffect, useState, type ReactNode } from "react";
import { Link, Navigate, useNavigate } from "react-router";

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
import { usePlanOffer, useStartPurchase, type PlanOffer } from "./api";
import { DiscountCode } from "./DiscountCode";
import { leaveForPayment } from "./leave";
import { AskAboutTheNextPlan } from "./NextPlanQuestion";
import { useDiscountCode } from "./useDiscountCode";
import { commonSessions, daysFor, earlierPaymentRecorded, membersOnly, priceFor } from "./offer";

/**
 * «خرید پلن» (BUSINESS_RULES.md §17, roadmap 17.3): the member picks the number of sessions, sees the
 * days, the first day and the price as they pick, and pays at the bank. Someone who cannot buy now
 * reads why instead, and someone with a plan in the line is asked first whether they want the next one
 * too. Opened from «اشتراک من» and from the public page's `/app/buy`, after signing in.
 */
export function BuyPage() {
  const me = useSiteMe();
  const offer = usePlanOffer();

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

      {offer.data === undefined ? (
        offer.isError ? (
          <Alert variant="destructive">{errorMessage(offer.error)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : offer.data.refusal !== null ? (
        <CannotBuy refusal={offer.data.refusal} />
      ) : (
        <AskAboutTheNextPlan>
          <PlanPicker offer={offer.data} />
        </AskAboutTheNextPlan>
      )}
    </SiteFrame>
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
      <Button asChild variant="ghost" className="w-full">
        <Link to={sitePaths.home}>صفحهٔ اول</Link>
      </Button>
    </>
  );
}

function PlanPicker({ offer }: { offer: PlanOffer }) {
  const min = Number(offer.minSessions);
  const max = Number(offer.maxSessions);
  const [sessions, setSessions] = useState(Number(offer.suggestedSessions));
  const start = useStartPurchase();
  const navigate = useNavigate();
  const purchaseId = start.data?.id;

  // The browser is on its way to the bank and this page goes with it. When it is seen again, the
  // member pressed «back» or closed the bank's page: what became of the payment is the next question,
  // not another one.
  useEffect(() => {
    if (purchaseId === undefined) {
      return;
    }
    const backAgain = () => {
      if (document.visibilityState === "visible") {
        void navigate(sitePaths.purchase(purchaseId), { replace: true });
      }
    };
    const fromHistory = (event: PageTransitionEvent) => {
      if (event.persisted) {
        backAgain();
      }
    };
    document.addEventListener("visibilitychange", backAgain);
    window.addEventListener("pageshow", fromHistory);
    return () => {
      document.removeEventListener("visibilitychange", backAgain);
      window.removeEventListener("pageshow", fromHistory);
    };
  }, [purchaseId, navigate]);

  const days = daysFor(offer, sessions);
  const discount = useDiscountCode(sessions);
  const price = discount.price === null ? priceFor(offer, sessions) : Number(discount.price.price);
  const leaving = start.isPending || start.isSuccess;

  const pay = () =>
    start.mutate(
      {
        sessionCount: sessions,
        amount: price,
        startDate: offer.startDate,
        discountCode: discount.price?.code,
      },
      { onSuccess: (purchase) => leaveForPayment(purchase.payUrl) },
    );

  // They have the plan they came for: no button here for a second one by mistake. Someone who does
  // want the next plan too finds «خرید پلن جدید» on the home.
  if ((start.error as { code?: string } | null)?.code === earlierPaymentRecorded) {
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
              disabled={leaving || sessions <= min}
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
              disabled={leaving || sessions >= max}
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
                disabled={leaving}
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

      <DiscountCode discount={discount} disabled={leaving} />

      {start.isError && <Alert variant="destructive">{errorMessage(start.error)}</Alert>}

      <Button
        className="h-12 w-full text-base max-lg:h-12"
        disabled={leaving || !discount.isSettled}
        onClick={pay}
      >
        {leaving ? "در حال رفتن به درگاه…" : `پرداخت ${formatMoney(price)}`}
      </Button>

      <p className="text-center text-xs leading-6 text-muted-foreground">
        پرداخت در درگاه بانکی است و بعد از آن خودتان به اپ برمی‌گردید. تا از پلن استفاده نکرده‌اید
        می‌توانید لغوش کنید:{" "}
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

/** One small box of the three, as «اشتراک من» has them. */
function Box({ term, children }: { term: string; children: ReactNode }) {
  return (
    <div className="flex flex-col items-center justify-center gap-1 rounded-lg border p-2">
      <dt className="text-xs text-muted-foreground">{term}</dt>
      <dd className="text-sm font-medium">{children}</dd>
    </div>
  );
}
