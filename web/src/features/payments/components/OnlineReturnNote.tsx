import { formatMoney } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";

/**
 * Beside the question that takes something paid back, as `WalletReturnNote` is (BUSINESS_RULES.md §17
 * *Cancelling and giving the money back*, roadmap 17.7): what its member paid at the gateway is not in
 * the drawer, and handed back at the desk it would be given back twice, since the Owner sends it to
 * the member's card.
 */
export function OnlineReturnNote({ paidOnline }: { paidOnline: number | string }) {
  if (!isPositiveMoney(paidOnline)) {
    return null;
  }

  return (
    <p className="mt-1">
      {formatMoney(paidOnline)} آن را عضو آنلاین پرداخت کرده است؛ آن را به عضو ندهید. درگاه پول را
      خودش برنمی‌گرداند و مدیر آن را به کارت عضو واریز می‌کند.
    </p>
  );
}
