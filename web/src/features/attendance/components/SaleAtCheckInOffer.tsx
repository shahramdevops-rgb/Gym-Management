import { useState } from "react";
import { Link } from "react-router";

import { paths } from "@/app/paths";
import { NewBadge } from "@/components/NewBadge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { FreePlanForm } from "@/features/subscriptions/components/FreePlanForm";
import { PlanForm, type PlanChoice } from "@/features/subscriptions/components/PlanForm";
import { freePlanNewUntil, type FreePlanChoice } from "@/features/subscriptions/freePlan";
import { usePrices } from "@/features/settings/api";
import { useAutomaticWallet } from "@/features/wallets/automatic";
import { AutomaticWalletNote } from "@/features/wallets/components/AutomaticWalletNote";
import { errorMessage } from "@/lib/errors";
import { formatMoney } from "@/lib/format";

import { singleClick } from "../singleClick";

interface SaleAtCheckInOfferProps {
  memberId: string;
  /** Whether a plan sold now would start today (`canSellPlanForToday`). */
  planHere: boolean;
  /** Selling a single visit is in flight. */
  selling: boolean;
  /** With whether the member's wallet is left alone this time (§18 *By itself*). */
  onSellSingleVisit: (leaveWallet: boolean) => void;
  /** Sells the plan and checks the member in; a rejection is shown in the plan form. */
  onSellPlan: (plan: PlanChoice) => Promise<void>;
  /**
   * For the Owner only: the free plan's sessions and reason, chosen here, go on to the box's
   * confirmation (BUSINESS_RULES.md §4 *Free plan*). Left out for Staff, who see no button.
   */
  onGiveFreePlan?: (choice: FreePlanChoice) => void;
}

/** Which form is open under the buttons: one at a time. */
type OpenForm = "plan" | "free" | null;

/**
 * What the desk is offered when someone cannot come in today (roadmap 6.5.4, 6.5.7): a single
 * visit, or a plan — both sold right here and checked in with the locker the desk already clicked,
 * so the locker is chosen once. Payment is not asked for: what is owed is on the visit's box, where
 * the desk can collect it now or later (BUSINESS_RULES.md §5).
 *
 * It appears only after check-in has refused, never before. That is what stops a member who can
 * already come in from being charged for something they do not need: the API is the one that
 * decides whether they can, and this offer exists only because it said no (BUSINESS_RULES.md §4).
 *
 * When a new plan could not start today (the member has a frozen plan, or one bought for later),
 * selling a plan is left to the profile, as before: here it would only be refused.
 *
 * The Owner is also offered «پلن رایگان» (BUSINESS_RULES.md §4 *Free plan*, task 6.5.39), under the
 * same condition as the plan: the sessions and the reason, then the box asks to confirm before the
 * plan is given with the check-in. So the free-plan guest is registered and let in from one box.
 *
 * The prices are the Owner's (BUSINESS_RULES.md §3 *Prices*); the desk never types one. While the
 * Owner has not set the single-visit price, the offer says so instead of offering a button that
 * would fail with nothing to explain it.
 */
export function SaleAtCheckInOffer({
  memberId,
  planHere,
  selling,
  onSellSingleVisit,
  onSellPlan,
  onGiveFreePlan,
}: SaleAtCheckInOfferProps) {
  const prices = usePrices();
  const price = prices.data?.singleVisitPrice ?? null;
  const [open, setOpen] = useState<OpenForm>(null);
  const [leaveWallet, setLeaveWallet] = useState(false);
  const wallet = useAutomaticWallet(memberId, selling);

  function toggle(form: Exclude<OpenForm, null>) {
    setOpen((current) => (current === form ? null : form));
  }

  return (
    <div className="space-y-3">
      {prices.isPending && <p className="text-sm text-muted-foreground">در حال بررسی…</p>}

      {prices.isError && <Alert variant="destructive">{errorMessage(prices.error)}</Alert>}

      {prices.isSuccess && price === null && (
        <Alert>{errorMessage({ code: "Pricing.SingleVisitPriceNotSet" })}</Alert>
      )}

      <div className="flex flex-wrap gap-2">
        {price !== null && (
          <Button disabled={selling} onClick={singleClick(() => onSellSingleVisit(leaveWallet))}>
            {selling ? "در حال ثبت…" : `ورود تک‌جلسه‌ای — ${formatMoney(price)}`}
          </Button>
        )}
        {planHere ? (
          <Button variant="outline" aria-expanded={open === "plan"} onClick={() => toggle("plan")}>
            فروش اشتراک
          </Button>
        ) : (
          <Button asChild variant="outline">
            <Link to={paths.member(memberId)}>فروش اشتراک</Link>
          </Button>
        )}
        {planHere && onGiveFreePlan !== undefined && (
          <Button variant="outline" aria-expanded={open === "free"} onClick={() => toggle("free")}>
            پلن رایگان
            <NewBadge until={freePlanNewUntil} />
          </Button>
        )}
      </div>

      {/* The single visit's: the plan's own form has one too, and a free plan costs nothing. */}
      {open === null && price !== null && (
        <AutomaticWalletNote
          balance={wallet}
          amount={String(price)}
          leave={leaveWallet}
          onLeaveChange={setLeaveWallet}
        />
      )}

      {planHere && open === "plan" && (
        <section aria-label="فروش اشتراک" className="rounded-lg border p-3">
          <PlanForm
            memberId={memberId}
            submitLabel="فروش و ثبت ورود"
            onSubmit={onSellPlan}
            onCancel={() => setOpen(null)}
          />
        </section>
      )}

      {planHere && open === "free" && onGiveFreePlan !== undefined && (
        <section aria-label="پلن رایگان" className="rounded-lg border p-3">
          <FreePlanForm
            submitLabel="ادامه"
            onSubmit={onGiveFreePlan}
            onCancel={() => setOpen(null)}
          />
        </section>
      )}
    </div>
  );
}
