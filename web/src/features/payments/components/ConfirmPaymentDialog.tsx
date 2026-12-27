import { useState } from "react";

import { formatMoney } from "@/lib/format";
import { subtractMoney } from "@/lib/money";

import { paymentMethodLabels, type PaymentMethod } from "../api";
import { ConfirmMoneyDialog } from "./ConfirmMoneyDialog";

/** The money about to be written: what the desk is asked to have in hand. */
export interface PaymentToConfirm {
  amount: string;
  method: PaymentMethod;
}

interface ConfirmPaymentDialogProps {
  /** Null keeps the box closed. */
  payment: PaymentToConfirm | null;
  /**
   * What is on the member's wallet, for a payment from it. Null when that is not known for sure (the
   * answer to an earlier try was lost): the question then says nothing of what is left.
   */
  walletBalance?: string | null;
  pending: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

/**
 * The last question before any money is written (BUSINESS_RULES.md §5 *Confirming money at the
 * desk*). A payment is a financial record that is never deleted, and undoing a mistaken one means
 * cancelling or voiding what it paid for, so a stray press on "تأیید" is worth one more click that
 * names the amount and the method. Refunds no longer pass through here: none is written by hand
 * since roadmap 6.5.37, only by a cancel or a void, which ask for their reason instead.
 *
 * A payment from the member's wallet hands over no money, so its question is another one (§18): what
 * comes off the wallet, and what is left on it.
 *
 * Every form that records money opens this box from its submit, after its own validation has
 * passed, and sends the request only from `onConfirm`. "No" closes the box and leaves the form as
 * it was.
 */
export function ConfirmPaymentDialog({
  payment,
  walletBalance = null,
  pending,
  onConfirm,
  onCancel,
}: ConfirmPaymentDialogProps) {
  const fromWallet = payment?.method === "Wallet";

  return (
    <ConfirmMoneyDialog
      open={payment !== null}
      title={fromWallet ? "از کیف پول کم شود؟" : "آیا پول دریافت شد؟"}
      confirmLabel={fromWallet ? "بله، از کیف پول کم شود" : "بله، پول دریافت شد"}
      pending={pending}
      onConfirm={onConfirm}
      onCancel={onCancel}
    >
      {payment !== null &&
        (fromWallet ? (
          <OffTheWallet amount={payment.amount} balance={walletBalance} />
        ) : (
          <>
            مبلغ <Amount>{formatMoney(payment.amount)}</Amount> با روش{" "}
            <Amount>{paymentMethodLabels[payment.method]}</Amount>
            {" ثبت می‌شود. فقط اگر پول واقعاً دریافت شده، تأیید کنید."}
          </>
        ))}
    </ConfirmMoneyDialog>
  );
}

function Amount({ children }: { children: string }) {
  return <strong className="text-foreground">{children}</strong>;
}

/**
 * What this payment does to the wallet. The balance is the one the question opened with, for the
 * whole sentence: one that the payment empties is refreshed to none before the box closes.
 */
function OffTheWallet({ amount, balance }: { amount: string; balance: string | null }) {
  const [before] = useState(balance);

  return (
    <>
      مبلغ <Amount>{formatMoney(amount)}</Amount> از کیف پول این عضو کم می‌شود
      {before !== null && (
        <>
          {" "}
          و <WalletLeft balance={before} amount={amount} /> در آن می‌ماند
        </>
      )}
      . پولی از عضو گرفته نمی‌شود.
    </>
  );
}

/**
 * What is left on a wallet once this amount is off it. From the balance the question opened with:
 * the request refreshes the balance before the box closes, and the same money must not be taken off
 * twice on screen.
 */
export function WalletLeft({ balance, amount }: { balance: string; amount: string }) {
  const [before] = useState(balance);

  return <Amount>{formatMoney(subtractMoney(before, amount))}</Amount>;
}
