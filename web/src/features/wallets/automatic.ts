import { useState } from "react";

import { formatMoney } from "@/lib/format";
import { addMoney, isPositiveMoney, subtractMoney } from "@/lib/money";

import { usePaymentWallet } from "./api";

/**
 * What a member's wallet pays by itself (BUSINESS_RULES.md §18 *By itself*): of what the desk is
 * recording for them now, and, as it is charged, of what they already owed. The API decides it; this
 * says it beforehand, and again once it is done.
 */

export interface WalletShare {
  /** What comes off the wallet. */
  taken: string;
  /** What it does not cover: this stays a debt. */
  owed: string;
  /** What is still on it afterwards. */
  left: string;
}

/** Of `amount`, a wallet holding `balance` pays all, or everything it has when that is less. */
export function walletShare(amount: string | number, balance: string | number): WalletShare {
  const isEnough = !subtractMoney(balance, amount).startsWith("-");
  // Through `addMoney` so both come out spelled the way the other two are.
  const taken = addMoney(isEnough ? amount : balance);

  return { taken, owed: subtractMoney(amount, taken), left: subtractMoney(balance, taken) };
}

/**
 * What came off the wallet, once the item is recorded, or null when nothing did. The rest of the item
 * is named as the debt it now is.
 */
export function walletTakenText(amount: string | number, taken: string | number): string | null {
  if (!isPositiveMoney(taken)) {
    return null;
  }
  const owed = subtractMoney(amount, taken);

  return isPositiveMoney(owed)
    ? `${formatMoney(taken)} از کیف پول کم شد و ${formatMoney(owed)} بدهی ماند.`
    : `${formatMoney(taken)} از کیف پول کم شد.`;
}

/**
 * The balance an item being recorded will come off, or null when there is none.
 *
 * `held` keeps the one shown while the item is being saved: the refreshed balance is already without it
 * then, and what the form says of this same item must not change under the desk's hand.
 *
 * `sentWith` is the balance an order was sent with whose answer never came (§8). It stands in for the
 * real one until that is settled, also after the page was reloaded, when nothing else remembers it.
 */
export function useAutomaticWallet(
  memberId: string | null,
  held: boolean,
  sentWith?: string | null,
): string | null {
  const live = usePaymentWallet(memberId);
  const [kept, setKept] = useState({ memberId, balance: live });

  const isTheirs = kept.memberId === memberId;
  const balance =
    sentWith !== undefined
      ? sentWith
      : held && isTheirs && kept.balance !== null
        ? kept.balance
        : live;
  if (!isTheirs || kept.balance !== balance) {
    setKept({ memberId, balance });
  }

  return balance;
}
