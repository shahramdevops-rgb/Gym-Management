import type { UseQueryResult } from "@tanstack/react-query";

import { NewBadge } from "@/components/NewBadge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { hasRole, useCurrentUser } from "@/features/auth/api";
import { errorMessage } from "@/lib/errors";
import { formatMoney } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";

import { moneyToWallet, neverReceivedNewUntil, type CancelPreview } from "../cancelledMoney";
import { AlreadyOnWalletNote, HandoverItems } from "./HandoverItems";

interface CancelledMoneyNoteProps {
  preview: UseQueryResult<CancelPreview>;
  neverReceived: boolean;
  onNeverReceivedChange: (value: boolean) => void;
}

/**
 * In the form of a cancel or a void, where the money goes (BUSINESS_RULES.md §18 *What is cancelled
 * goes to the wallet first*): a member's on their wallet, so nothing is handed over; a guest's and a
 * walk-in's back the way it came. The Owner may say here that the money never came; Staff are told
 * not to cancel then but to tell the Owner, or it would be on a wallet nobody paid into.
 */
export function CancelledMoneyNote({
  preview,
  neverReceived,
  onNeverReceivedChange,
}: CancelledMoneyNoteProps) {
  const isOwner = hasRole(useCurrentUser().data, "Owner");

  if (preview.isPending) {
    return <Alert role="status">در حال بررسی پول پرداخت‌شده…</Alert>;
  }
  if (preview.isError) {
    return (
      <Alert variant="destructive">
        <p>{errorMessage(preview.error)}</p>
        <Button
          type="button"
          size="sm"
          variant="outline"
          className="mt-2"
          onClick={() => void preview.refetch()}
        >
          تلاش دوباره
        </Button>
      </Alert>
    );
  }

  const { givenBack, takenAtTheDesk, paidTogether, toUndo } = preview.data;
  const toWallet = moneyToWallet(preview.data, neverReceived);
  const mayBeAMistake = isPositiveMoney(takenAtTheDesk);

  return (
    <Alert className="space-y-2">
      {isPositiveMoney(givenBack) && (
        <p>
          {formatMoney(givenBack)} پرداخت‌شده، به همان روشی که پرداخت شده بود بازگردانده می‌شود؛ آن
          را پس بدهید.
        </p>
      )}
      {isPositiveMoney(toWallet) && (
        <p>
          {formatMoney(toWallet)} پرداخت‌شده به کیف پول عضو می‌رود؛ چیزی به او ندهید. اگر پولش را
          بخواهد، {isOwner ? "در پرونده‌اش از «پس دادن موجودی» به او بدهید." : "مدیر به او می‌دهد."}
        </p>
      )}
      {mayBeAMistake && !isOwner && (
        <p className="font-medium text-warning-ink">
          اگر این پول را از این عضو نگرفته‌اید، لغو نکنید و به مدیر بگویید.
        </p>
      )}
      {mayBeAMistake && isOwner && (
        <label className="flex w-fit items-center gap-2 font-medium">
          <input
            type="checkbox"
            className="size-4 accent-primary"
            checked={neverReceived}
            onChange={(event) => onNeverReceivedChange(event.target.checked)}
          />
          این پول دریافت نشده بود
          <NewBadge until={neverReceivedNewUntil} />
        </label>
      )}
      {mayBeAMistake && isOwner && neverReceived && (
        <>
          <p>{formatMoney(toUndo)} از «دریافتی» امروز کم می‌شود و به کیف پول نمی‌رود.</p>
          {paidTogether.length > 0 && (
            <>
              <p>این‌ها هم با همان پول یکجا تسویه شده بودند و دوباره بدهی عضو می‌شوند:</p>
              <HandoverItems items={paidTogether} />
            </>
          )}
          <AlreadyOnWalletNote amount={preview.data.alreadyOnWallet} />
        </>
      )}
    </Alert>
  );
}
