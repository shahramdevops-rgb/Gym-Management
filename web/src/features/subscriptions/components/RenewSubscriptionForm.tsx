import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { DiscountBox, DiscountedPriceLine } from "@/features/discounts/components/DiscountBox";
import { useDiscount } from "@/features/discounts/useDiscount";
import { paymentKeys } from "@/features/payments/api";
import { usePrices } from "@/features/settings/api";
import { useAutomaticWallet } from "@/features/wallets/automatic";
import { AutomaticWalletNote } from "@/features/wallets/components/AutomaticWalletNote";
import { toneButton } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { formatMoney } from "@/lib/format";
import { multiplyMoney } from "@/lib/money";

import { useRenewedPlan, useRenewSubscription, type Subscription } from "../api";
import { planLabel } from "../planLabel";

interface RenewSubscriptionFormProps {
  memberId: string;
  onDone: (renewed: Subscription) => void;
  onCancel: () => void;
}

/**
 * Opens under the current subscription card: confirm before renewing, so a stray click on
 * "تمدید" cannot queue several subscriptions in a row (each renew call queues one more,
 * BUSINESS_RULES.md §4). Renewing sells the same days and sessions again at today's session price.
 * The exact start date depends on the member's existing subscriptions and is computed by the
 * server, not guessed here — `onDone` receives the real result to show it.
 *
 * The plan shown is the one the server sells again (`useRenewedPlan`), which is the last in the line
 * rather than the one on the card, and a discount code is priced for that one (§3 *Discount codes*).
 */
export function RenewSubscriptionForm({ memberId, onDone, onCancel }: RenewSubscriptionFormProps) {
  const renew = useRenewSubscription();
  const queryClient = useQueryClient();
  const prices = usePrices();
  const renewed = useRenewedPlan(memberId);
  const [error, setError] = useState<string | null>(null);
  const [leaveWallet, setLeaveWallet] = useState(false);
  const wallet = useAutomaticWallet(memberId, renew.isPending);

  const plan = renewed.data ?? null;
  const sessionCount = plan === null ? null : Number(plan.totalSessions);
  const discount = useDiscount(memberId, sessionCount);

  async function confirm() {
    setError(null);
    try {
      const sold = await renew.mutateAsync({
        memberId,
        sessionCount: sessionCount ?? undefined,
        discountCode: discount.code,
        leaveWallet,
      });
      // As at a new sale: what the wallet paid of it belongs in «پرداخت‌ها» too.
      void queryClient.invalidateQueries({ queryKey: paymentKeys.all });
      onDone(sold);
    } catch (problem) {
      discount.askAgain();
      // The plan in the line may be another one by now.
      void renewed.refetch();
      setError(errorMessage(problem));
    }
  }

  const sessionPrice = prices.data?.sessionPrice ?? null;
  const price =
    sessionCount !== null && sessionPrice !== null
      ? multiplyMoney(sessionPrice, sessionCount)
      : null;

  if (renewed.isPending) {
    return <LoadingState />;
  }

  return (
    <div className="space-y-3 rounded-md border p-3">
      {error !== null && <Alert variant="destructive">{error}</Alert>}
      {renewed.isError && <Alert variant="destructive">{errorMessage(renewed.error)}</Alert>}
      {/* Three short lines rather than one paragraph (the UX review, 1405/07/21): what is sold,
          what it costs, when it starts. The price is the line the desk reads out. */}
      <dl className="space-y-1 text-sm">
        <div className="flex flex-wrap gap-x-2">
          <dt className="text-muted-foreground">پلن:</dt>
          <dd className="font-medium">
            {plan === null ? "آخرین پلن این عضو" : `همان پلن «${planLabel(plan)}»`}
          </dd>
        </div>
        <div className="flex flex-wrap gap-x-2">
          <dt className="text-muted-foreground">مبلغ:</dt>
          <dd className="font-bold">
            {price !== null ? formatMoney(price) : "با قیمت امروزِ هر جلسه"}
          </dd>
        </div>
        <div className="flex flex-wrap gap-x-2">
          <dt className="text-muted-foreground">شروع:</dt>
          <dd>
            بعد از اشتراک فعلی، اگر هنوز جا دارد؛ وگرنه از امروز. تاریخ دقیق بعد از تأیید همین‌جا
            می‌آید.
          </dd>
        </div>
      </dl>
      {plan !== null && (
        <>
          <DiscountBox discount={discount} />
          <DiscountedPriceLine discount={discount} />
        </>
      )}
      <AutomaticWalletNote
        balance={wallet}
        amount={discount.price === null ? price : String(discount.price.price)}
        leave={leaveWallet}
        onLeaveChange={setLeaveWallet}
      />
      <div className="flex gap-2">
        <Button
          size="sm"
          variant="ghost"
          className={toneButton}
          disabled={renew.isPending || !discount.isSettled}
          onClick={() => void confirm()}
        >
          تأیید تمدید
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </div>
  );
}
