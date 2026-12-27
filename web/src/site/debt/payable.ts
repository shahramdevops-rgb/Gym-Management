import type { MyDebt, MyDebtItem } from "../records/api";

export interface PayableDebt {
  /** What may be paid here; فروشگاه, آنالیز and متفرقه are paid at the desk. */
  items: MyDebtItem[];
  /** Whether any of it can be paid now, at the bank or from what is on the wallet. */
  isPossible: boolean;
}

/** What of a debt the app pays (BUSINESS_RULES.md §17 *Paying a debt*). The API checks it all again. */
export function payableDebt(debt: MyDebt): PayableDebt {
  const items = debt.items.filter((item) => item.canPayInApp);
  const least = Math.min(...items.map((item) => Number(item.outstanding)));

  return {
    items,
    isPossible: items.length > 0 && (debt.canPayOnline || Number(debt.walletBalance) >= least),
  };
}
