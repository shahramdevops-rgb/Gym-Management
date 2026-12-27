import { IdCard } from "lucide-react";
import { useState } from "react";

import { NewBadge } from "@/components/NewBadge";
import { EmptyState, LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { hasRole, useCurrentUser } from "@/features/auth/api";
import { PaymentStatusBadge } from "@/features/payments/components/PaymentStatusBadge";
import { walletTakenText } from "@/features/wallets/automatic";
import { toneButton } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";

import { useCurrentSubscription, useSellFreeSubscription, type Subscription } from "../api";
import { freePlanNewUntil } from "../freePlan";
import { planLabel } from "../planLabel";
import { AssignSubscriptionForm } from "./AssignSubscriptionForm";
import { FreePlanBadge } from "./FreePlanBadge";
import { FreePlanForm } from "./FreePlanForm";
import { RenewSubscriptionForm } from "./RenewSubscriptionForm";
import { SubscriptionStatusBadge } from "./SubscriptionStatusBadge";

type Panel = "assign" | "renew" | "free" | null;

/** What was sold, and what of it came off the member's wallet by itself (§18). */
function soldText(sold: string, plan: Subscription): string {
  const fromWallet = walletTakenText(plan.price, plan.netPaid);

  return fromWallet === null ? sold : `${sold} ${fromWallet}`;
}

/** What the Owner reads once a free plan is given: from today, or after the plan before it. */
function freePlanGivenText(plan: Subscription): string {
  return plan.status === "Upcoming"
    ? `پلن رایگان ثبت شد؛ بعد از پایان پلن فعلی شروع می‌شود (فعلاً از ${formatDate(plan.startDate)}) و ${formatNumber(Number(plan.durationDays))} روز اعتبار دارد.`
    : `پلن رایگان ثبت شد و از همین امروز تا ${formatDate(plan.endDate)} فعال است.`;
}

interface Notice {
  kind: "success" | "destructive";
  text: string;
}

/**
 * The member's latest subscription, at a glance (BUSINESS_RULES.md §4): plan, calculated status,
 * dates, sessions left and payment status. Only selling and renewing happen here, because both
 * always create a new row with no ambiguity about which subscription they target. Every action on
 * an *existing* subscription (payment, freeze, unfreeze, cancel, refund) lives on that
 * subscription's own row in the history table below instead (task 4.6 follow-up) — a member can
 * have more than one live subscription (an active one plus a queued renewal), and this card only
 * ever shows one of them.
 */
export function CurrentSubscriptionCard({ memberId }: { memberId: string }) {
  const subscription = useCurrentSubscription(memberId);
  const currentUser = useCurrentUser();
  // Only the Owner gives a free plan (BUSINESS_RULES.md §1); the API refuses Staff as well.
  const isOwner = hasRole(currentUser.data, "Owner");
  const sellFree = useSellFreeSubscription();
  const [panel, setPanel] = useState<Panel>(null);
  const [notice, setNotice] = useState<Notice | null>(null);

  function togglePanel(next: Exclude<Panel, null>) {
    setNotice(null);
    setPanel((current) => (current === next ? null : next));
  }

  function done(text: string) {
    setPanel(null);
    setNotice({ kind: "success", text });
  }

  if (subscription.isPending) {
    return (
      <Card edge>
        <CardHeader>
          <CardTitle>اشتراک فعلی</CardTitle>
        </CardHeader>
        <CardContent>
          <LoadingState />
        </CardContent>
      </Card>
    );
  }

  if (subscription.isError) {
    return (
      <Card edge>
        <CardHeader>
          <CardTitle>اشتراک فعلی</CardTitle>
        </CardHeader>
        <CardContent>
          <Alert variant="destructive">{errorMessage(subscription.error)}</Alert>
        </CardContent>
      </Card>
    );
  }

  const current = subscription.data;

  return (
    <Card edge>
      <CardHeader>
        <CardTitle>اشتراک فعلی</CardTitle>
      </CardHeader>
      <CardContent className="space-y-4">
        {notice !== null && (
          <Alert variant={notice.kind} role={notice.kind === "success" ? "status" : "alert"}>
            {notice.text}
          </Alert>
        )}

        {current === null ? (
          <EmptyState icon={IdCard}>این عضو هنوز اشتراکی ندارد.</EmptyState>
        ) : (
          <dl className="grid gap-x-6 gap-y-3 text-sm sm:grid-cols-[max-content_1fr]">
            <dt className="text-muted-foreground">پلن</dt>
            <dd>{planLabel(current)}</dd>

            <dt className="text-muted-foreground">وضعیت</dt>
            <dd>
              <SubscriptionStatusBadge status={current.status} />
            </dd>

            <dt className="text-muted-foreground">تاریخ شروع</dt>
            <dd>{formatDate(current.startDate)}</dd>

            <dt className="text-muted-foreground">تاریخ پایان</dt>
            <dd>{formatDate(current.endDate)}</dd>

            <dt className="text-muted-foreground">جلسات باقی‌مانده</dt>
            <dd>{formatNumber(Number(current.remainingSessions))}</dd>

            <dt className="text-muted-foreground">وضعیت پرداخت</dt>
            {current.isFree ? (
              // A free plan has nothing to pay (§4 Free plan): its reason instead of «۰ از ۰».
              <dd className="flex flex-wrap items-center gap-2">
                <FreePlanBadge />
                <span className="text-muted-foreground">{current.freeReason}</span>
              </dd>
            ) : (
              <dd className="flex flex-wrap items-center gap-2">
                <PaymentStatusBadge status={current.paymentStatus} />
                <span className="text-muted-foreground">
                  {formatMoney(current.netPaid)} از {formatMoney(current.price)}
                </span>
                {isPositiveMoney(current.discountAmount) && (
                  <span className="text-muted-foreground">
                    ({formatMoney(current.discountAmount)} تخفیف)
                  </span>
                )}
              </dd>
            )}
          </dl>
        )}

        <div className="flex flex-wrap gap-2">
          {/* The card's main button edged in the page's tone (`toneButton`, 13.2j). */}
          <Button
            size="sm"
            variant="ghost"
            className={toneButton}
            onClick={() => togglePanel("assign")}
          >
            فروش اشتراک
          </Button>
          <Button
            size="sm"
            variant="outline"
            disabled={current === null}
            onClick={() => togglePanel("renew")}
          >
            تمدید
          </Button>
          {isOwner && (
            <Button size="sm" variant="outline" onClick={() => togglePanel("free")}>
              پلن رایگان
              <NewBadge until={freePlanNewUntil} />
            </Button>
          )}
        </div>

        {panel === "free" && (
          <FreePlanForm
            submitLabel="ثبت پلن رایگان"
            onSubmit={async (choice) => {
              const plan = await sellFree.mutateAsync({ memberId, ...choice });
              done(freePlanGivenText(plan));
            }}
            onCancel={() => setPanel(null)}
          />
        )}
        {panel === "assign" && (
          <AssignSubscriptionForm
            memberId={memberId}
            onDone={(sold) => done(soldText("اشتراک فروخته شد.", sold))}
            onCancel={() => setPanel(null)}
          />
        )}
        {panel === "renew" && current !== null && (
          <RenewSubscriptionForm
            memberId={memberId}
            onDone={(renewed) =>
              done(
                soldText(
                  // Renew only queues behind a plan that is still running (§4), so an upcoming
                  // renewal always waits for it, and its dates move with it.
                  renewed.status === "Upcoming"
                    ? `اشتراک تمدید شد؛ بعد از پایان پلن فعلی شروع می‌شود (فعلاً از ${formatDate(renewed.startDate)}) و ${formatNumber(Number(renewed.durationDays))} روز اعتبار دارد.`
                    : `اشتراک تمدید شد و از همین امروز تا ${formatDate(renewed.endDate)} فعال است.`,
                  renewed,
                ),
              )
            }
            onCancel={() => setPanel(null)}
          />
        )}
      </CardContent>
    </Card>
  );
}
