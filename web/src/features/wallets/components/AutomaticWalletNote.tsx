import { formatMoney } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";

import { walletShare } from "../automatic";

interface AutomaticWalletNoteProps {
  /** What is on the member's wallet (`useAutomaticWallet`); null shows nothing. */
  balance: string | null;
  /** What the wallet is asked for, or null while the price is not known here. */
  amount: string | null;
  /** «این بار از کیف پول کم نشود». */
  leave: boolean;
  onLeaveChange: (leave: boolean) => void;
  /**
   * An order sent already, whose answer never came: ticked otherwise it would no longer be that order,
   * so the tick stays as it was until the desk says this is another one.
   */
  isSent?: boolean;
}

/**
 * On every form that records something for a member with money on their wallet (BUSINESS_RULES.md §18
 * *By itself*): what will come off it, before the desk presses anything, and the tick that leaves it
 * alone this once.
 */
export function AutomaticWalletNote({
  balance,
  amount,
  leave,
  onLeaveChange,
  isSent = false,
}: AutomaticWalletNoteProps) {
  if (balance === null) {
    return null;
  }

  return (
    <div
      role="group"
      aria-label="کیف پول"
      className="w-fit max-w-full space-y-1.5 rounded-md border px-3 py-2 text-sm"
    >
      <p aria-live="polite">{noteText(balance, amount, leave)}</p>
      <label className="flex w-fit items-center gap-2 text-muted-foreground">
        <input
          type="checkbox"
          className="size-4 accent-primary"
          checked={leave}
          disabled={isSent}
          onChange={(event) => onLeaveChange(event.target.checked)}
        />
        این بار از کیف پول کم نشود
      </label>
    </div>
  );
}

function noteText(balance: string, amount: string | null, leave: boolean): string {
  if (leave) {
    return `کیف پول دست نمی‌خورد (موجودی ${formatMoney(balance)}).`;
  }
  if (amount === null) {
    return `مبلغ آن از کیف پول کم می‌شود (موجودی ${formatMoney(balance)}).`;
  }

  const { taken, owed, left } = walletShare(amount, balance);
  if (!isPositiveMoney(taken)) {
    return "چیزی از کیف پول کم نمی‌شود.";
  }

  return isPositiveMoney(owed)
    ? `${formatMoney(taken)} از کیف پول کم می‌شود و ${formatMoney(owed)} بدهی می‌ماند.`
    : `${formatMoney(taken)} از کیف پول کم می‌شود و ${formatMoney(left)} در آن می‌ماند.`;
}
