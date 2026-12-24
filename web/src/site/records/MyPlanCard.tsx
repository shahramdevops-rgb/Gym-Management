import type { ReactNode } from "react";
import { Link } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatDate, formatMoney, toPersianDigits } from "@/lib/format";

import { sitePaths } from "../paths";
import { usePlanOffer } from "../purchases/api";
import { earlierPaymentUnsettled, membersOnly } from "../purchases/offer";
import { useMyPlan, type SitePlan } from "./api";
import { paymentStatus, planLabel, planStatus } from "./labels";

/**
 * «اشتراک من» (BUSINESS_RULES.md §15 *The member's own records*, roadmap 15.5b): the plan now as
 * three small boxes, what a member looks for first (sessions left, the last day, what is paid),
 * and under it the plan bought for later, if any. «خرید پلن», or «تمدید» for one who has had a plan,
 * opens the buying page (§17, roadmap 17.3).
 */
export function MyPlanCard() {
  const plan = useMyPlan();

  return (
    <Card accent={false} className="gap-3 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          اشتراک من
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        {plan.data === undefined ? (
          plan.isError ? (
            <Alert variant="destructive">{errorMessage(plan.error)}</Alert>
          ) : (
            <LoadingState className="py-2" />
          )
        ) : plan.data.current === null ? (
          <p className="text-sm text-muted-foreground">اشتراک فعالی ندارید.</p>
        ) : (
          <CurrentPlan plan={plan.data.current} />
        )}

        {plan.data?.next != null && (
          <p className="rounded-lg border border-dashed p-3 text-sm">
            پلن بعدی: <strong className="font-semibold">{planLabel(plan.data.next)}</strong>، از{" "}
            {formatDate(plan.data.next.startDate)}
          </p>
        )}

        {plan.data !== undefined && (
          <BuyLink hasPlan={plan.data.current !== null && !plan.data.current.isSingleSession} />
        )}
      </CardContent>
    </Card>
  );
}

/**
 * The way to the buying page, only while there is something behind it: nothing while buying is
 * closed, a plan is already waiting or the answer has not come. Two read why instead: a site user
 * (§16), whose first plan is bought at the desk, and a member whose money has come and whose plan is
 * not here yet, who would otherwise find nothing of it.
 */
function BuyLink({ hasPlan }: { hasPlan: boolean }) {
  const offer = usePlanOffer();

  if (offer.data === undefined) {
    return null;
  }

  if (offer.data.refusal === membersOnly || offer.data.refusal === earlierPaymentUnsettled) {
    return (
      <p className="text-sm text-muted-foreground">{errorMessage({ code: offer.data.refusal })}</p>
    );
  }

  return (
    offer.data.refusal === null && (
      <Button asChild className="w-full">
        <Link to={sitePaths.buy}>{hasPlan ? "تمدید" : "خرید پلن"}</Link>
      </Button>
    )
  );
}

function CurrentPlan({ plan }: { plan: SitePlan }) {
  const status = planStatus[plan.status];
  const paid = paymentStatus[plan.paymentStatus];

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="font-semibold">{planLabel(plan)}</p>
        <Badge variant={status.tone}>{status.label}</Badge>
      </div>

      <dl className="grid grid-cols-3 gap-2 text-center">
        <Box term="جلسه مانده">
          <span className="text-2xl font-bold">{toPersianDigits(plan.remainingSessions)}</span>
          <span className="text-xs text-muted-foreground">
            {" "}
            از {toPersianDigits(plan.totalSessions)}
          </span>
        </Box>
        <Box term="پایان">{formatDate(plan.endDate)}</Box>
        <Box term="پرداخت">
          {/* A plan the gym gave free (§4 Free plan): nothing was paid, so not «پرداخت شده». */}
          {plan.isFree ? (
            <Badge variant="secondary">رایگان</Badge>
          ) : (
            <Badge variant={paid.tone}>{paid.label}</Badge>
          )}
        </Box>
      </dl>

      {plan.frozenSince !== null && (
        <p className="text-sm text-muted-foreground">از {formatDate(plan.frozenSince)} فریز است.</p>
      )}
      {plan.paymentStatus !== "Paid" && (
        <p className="text-sm text-muted-foreground">
          {formatMoney(plan.netPaid)} از {formatMoney(plan.price)} پرداخت شده است.
        </p>
      )}
    </>
  );
}

/** One small box of the three: its name above, the value under it. */
function Box({ term, children }: { term: string; children: ReactNode }) {
  return (
    <div className="flex flex-col items-center justify-center gap-1 rounded-lg border p-2">
      <dt className="text-xs text-muted-foreground">{term}</dt>
      <dd className="text-sm font-medium">{children}</dd>
    </div>
  );
}
