import { useState } from "react";

import { Pager } from "@/components/Pager";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { paidByMemberLabel, paymentMethodLabels } from "@/features/payments/api";
import { serviceChargeLabel } from "@/features/serviceCharges/api";
import { planLabel } from "@/features/subscriptions/planLabel";
import { errorMessage } from "@/lib/errors";
import { formatDateTime, formatMoney } from "@/lib/format";
import { cn } from "@/lib/utils";

import { useWalletMovements, type WalletMovement } from "../api";

/**
 * «گردش کیف پول»: everything that put money on the wallet or took it off, newest first, each with
 * the balance it left (BUSINESS_RULES.md §18 *In the panel*), so an amount the member asks
 * about is found without adding anything up. A list and not a table: the card is half the page wide.
 */
export function WalletMovements({ memberId }: { memberId: string }) {
  const [page, setPage] = useState(1);
  const movements = useWalletMovements(memberId, page);

  if (movements.isPending) {
    return <LoadingState className="py-2" />;
  }
  if (movements.isError) {
    return <Alert variant="destructive">{errorMessage(movements.error)}</Alert>;
  }
  if (movements.data.totalCount === 0) {
    return <p className="text-sm text-muted-foreground">این کیف پول هنوز گردشی ندارد.</p>;
  }

  return (
    <div className="space-y-3">
      <ul aria-label="گردش کیف پول" className="divide-y rounded-lg border text-sm">
        {movements.data.items.map((movement) => (
          <MovementRow key={movement.id} movement={movement} />
        ))}
      </ul>
      <Pager page={page} pageCount={movements.data.pageCount} onPageChange={setPage} />
    </div>
  );
}

function MovementRow({ movement }: { movement: WalletMovement }) {
  const adds = movement.kind === "Charge" || movement.kind === "Returned";
  // Money that came in or went out had a way to; what was paid from the wallet had none.
  const handedOver = movement.kind === "Charge" || movement.kind === "Withdrawal";

  return (
    <li className="space-y-0.5 px-3 py-2">
      <div className="flex justify-between gap-3">
        <span className="font-medium">{movementLabel(movement)}</span>
        {/* The word before the amount says which way it went; the colour only repeats it. */}
        <span className={cn("shrink-0 font-medium whitespace-nowrap", adds && "text-success-ink")}>
          {adds ? "+ " : "− "}
          {formatMoney(movement.amount)}
        </span>
      </div>
      <div className="flex justify-between gap-3 text-xs text-muted-foreground">
        <span>
          {formatDateTime(movement.paidAt)}
          {handedOver && ` · ${paymentMethodLabels[movement.method]}`}
          {movement.arrivedBy !== null &&
            ` · پرداخت شده بود: ${paymentMethodLabels[movement.arrivedBy]}`}
          {movement.referenceNumber !== null && (
            <>
              {" · "}
              <bdi>{movement.referenceNumber}</bdi>
            </>
          )}
        </span>
        <span className="shrink-0 whitespace-nowrap">
          موجودی: {formatMoney(movement.balanceAfter)}
        </span>
      </div>
      {movement.reason !== null && (
        <p className="text-xs text-muted-foreground">{movement.reason}</p>
      )}
    </li>
  );
}

/** «شارژ», «شارژ آنلاین», «پس دادن موجودی», «پرداخت هوازی», «برگشت اشتراک ۱۲ جلسه». */
function movementLabel(movement: WalletMovement): string {
  switch (movement.kind) {
    case "Charge":
      return paidByMemberLabel(movement.method, movement.targetKind) ?? "شارژ";
    case "Withdrawal":
      return "پس دادن موجودی";
    case "Spent":
      return `پرداخت ${itemLabel(movement)}`;
    case "Returned":
      return `برگشت ${itemLabel(movement)}`;
  }
}

function itemLabel(movement: WalletMovement): string {
  switch (movement.targetKind) {
    case "Subscription":
      return movement.subscriptionPlan === null
        ? "اشتراک"
        : `اشتراک ${planLabel(movement.subscriptionPlan)}`;
    case "ServiceCharge":
      return serviceChargeLabel(movement.serviceKind, null);
    case "CafeOrder":
      return "بوفه";
    // A charge or a giving back, which name themselves.
    case "Wallet":
      return "کیف پول";
  }
}
