import { useIsWalletInUse } from "../api";

/**
 * Beside the question that takes something paid back (BUSINESS_RULES.md §18 *Money back*): what was
 * paid from the wallet returns to it by itself, so the desk hands nothing over for it. Said only once
 * the gym uses wallets, and only for a member's own item.
 */
export function WalletReturnNote({ memberId }: { memberId: string | null }) {
  const inUse = useIsWalletInUse();

  if (!inUse || memberId === null) {
    return null;
  }

  return (
    <p className="mt-1">
      آنچه از کیف پول پرداخت شده، خودکار به همان کیف پول برمی‌گردد؛ آن را به عضو ندهید.
    </p>
  );
}
