import { useState } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";

import { FormField, MoneyField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { UnansweredNotice } from "@/components/UnansweredNotice";
import { Button } from "@/components/ui/button";
import { ConfirmPaymentDialog } from "@/features/payments/components/ConfirmPaymentDialog";
import { PaymentMethodField } from "@/features/payments/components/PaymentMethodField";
import {
  emptyRegisterPaymentValues,
  registerPaymentSchema,
  type RegisterPaymentValues,
} from "@/features/payments/schemas";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { formatMoney } from "@/lib/format";
import { addMoney, isPositiveMoney, normalizeMoney } from "@/lib/money";

import { useChargeWallet, type WalletSettings } from "../api";
import { walletShare } from "../automatic";
import { isAlreadyEntered, isAlreadyEnteredDifferently, useWalletRequest } from "../requestId";
import { chargeLimitsText, chargeProblem } from "../schemas";

const codeFields = {
  "Payments.AmountNotPositive": "amount",
  "Payments.AmountTooLarge": "amount",
  "Payments.AmountTooManyDecimals": "amount",
  "Payments.MethodInvalid": "method",
  "Payments.ReferenceNumberTooLong": "referenceNumber",
  "Wallet.ChargeTooSmall": "amount",
  "Wallet.ChargeTooLarge": "amount",
  "Wallet.BalanceTooLarge": "amount",
} as const;

interface ChargeWalletFormProps {
  memberId: string;
  balance: string;
  /** What the member owes that this charge pays at once (§18 *By itself*). */
  payableDebt: string;
  settings: WalletSettings;
  /** What happened, in one sentence for the desk: charged, or already charged by the first try. */
  onDone: (text: string) => void;
  onCancel: () => void;
}

/**
 * «شارژ کیف پول» (BUSINESS_RULES.md §18 *Charging it*): money the member hands over now, to spend
 * later. The fields and the question are a payment's. The limits are written under the amount, and
 * checked before the desk is asked about the money.
 *
 * Sending again after a lost answer sends the same key (`useWalletRequest`), so the money is written
 * once whatever the network did.
 */
export function ChargeWalletForm({
  memberId,
  balance,
  payableDebt,
  settings,
  onDone,
  onCancel,
}: ChargeWalletFormProps) {
  const charge = useChargeWallet();
  const { unanswered, send: sendOnce, startNew } = useWalletRequest("charge", memberId);
  // The checked values waiting for "was the money received?"; nothing is sent before the answer.
  const [toConfirm, setToConfirm] = useState<RegisterPaymentValues | null>(null);

  const form = useForm<RegisterPaymentValues>({
    resolver: zodResolver(registerPaymentSchema),
    defaultValues: emptyRegisterPaymentValues,
  });

  const onSubmit = form.handleSubmit((values) => {
    // After a lost answer the balance may already hold this very charge, so the API alone can say.
    const problem =
      unanswered === null ? chargeProblem(values.amount, { balance, payableDebt }, settings) : null;
    if (problem !== null) {
      form.setError("amount", { type: "manual", message: problem });
      return;
    }
    setToConfirm(values);
  });

  async function send(values: RegisterPaymentValues) {
    try {
      const amount = normalizeMoney(values.amount);
      const change = await sendOnce({ amount }, (requestId) =>
        charge.mutateAsync({
          memberId,
          amount,
          method: values.method,
          referenceNumber:
            values.referenceNumber.trim() === "" ? null : values.referenceNumber.trim(),
          requestId,
        }),
      );
      onDone(
        isPositiveMoney(change.settledDebt)
          ? `کیف پول ${formatMoney(change.amount)} شارژ شد. ${formatMoney(change.settledDebt)} بدهی از آن تسویه شد و موجودی ${formatMoney(change.balance)} است.`
          : `کیف پول ${formatMoney(change.amount)} شارژ شد.`,
      );
    } catch (problem) {
      if (isAlreadyEntered(problem)) {
        onDone("این شارژ بار اول ثبت شده بود و دوباره ثبت نشد؛ موجودی را ببینید.");
        return;
      }
      if (isAlreadyEnteredDifferently(problem)) {
        onDone(
          "شارژ قبلی با مبلغ یا روش دیگری ثبت شده بود و این بار چیزی ثبت نشد؛ موجودی را ببینید.",
        );
        return;
      }
      setToConfirm(null);
      applyServerErrors(problem, form.setError, codeFields);
    }
  }

  const amountText = useWatch({ control: form.control, name: "amount" });
  const { errors } = form.formState;
  const limits = chargeLimitsText(settings);

  return (
    <>
      <form
        aria-label="شارژ کیف پول"
        className="space-y-3 rounded-lg border p-3 text-sm"
        onSubmit={onSubmit}
        noValidate
      >
        <p className="font-medium">شارژ کیف پول</p>

        {errors.root?.server !== undefined && (
          <Alert variant="destructive">{errors.root.server.message}</Alert>
        )}
        {unanswered !== null && (
          <UnansweredNotice what="شارژ" request={unanswered} onStartNew={startNew} />
        )}

        <div className="flex flex-wrap items-start gap-3">
          <div className="w-44">
            <Controller
              control={form.control}
              name="amount"
              render={({ field }) => (
                <MoneyField
                  label="مبلغ شارژ (تومان)"
                  error={errors.amount?.message}
                  name={field.name}
                  value={field.value}
                  onChange={field.onChange}
                  onBlur={field.onBlur}
                />
              )}
            />
          </div>
          <div className="w-36">
            <PaymentMethodField error={errors.method?.message} {...form.register("method")} />
          </div>
          <div className="min-w-40 flex-1">
            <FormField
              label="شماره پیگیری (اختیاری)"
              dir="ltr"
              autoComplete="off"
              error={errors.referenceNumber?.message}
              {...form.register("referenceNumber")}
            />
          </div>
        </div>
        {limits !== null && <p className="text-xs text-muted-foreground">{limits}</p>}
        {isPositiveMoney(payableDebt) && unanswered === null && (
          <DebtNote
            debt={payableDebt}
            balance={balance}
            amount={isPositiveMoney(normalizeMoney(amountText)) ? normalizeMoney(amountText) : null}
          />
        )}

        <div className="flex flex-wrap gap-2">
          <Button type="submit" size="sm" disabled={charge.isPending}>
            {charge.isPending ? "در حال ثبت…" : "تأیید شارژ"}
          </Button>
          <Button
            type="button"
            size="sm"
            variant="ghost"
            disabled={charge.isPending}
            onClick={onCancel}
          >
            انصراف
          </Button>
        </div>
      </form>

      <ConfirmPaymentDialog
        payment={
          toConfirm === null
            ? null
            : { amount: normalizeMoney(toConfirm.amount), method: toConfirm.method }
        }
        pending={charge.isPending}
        onConfirm={() => {
          if (toConfirm !== null) {
            void send(toConfirm);
          }
        }}
        onCancel={() => setToConfirm(null)}
      />
    </>
  );
}

/** What this charge pays of the debt, before the money is taken: the member hears it from the desk. */
function DebtNote({
  debt,
  balance,
  amount,
}: {
  debt: string;
  balance: string;
  /** Null until an amount is typed. */
  amount: string | null;
}) {
  const share = amount === null ? null : walletShare(debt, addMoney(balance, amount));

  return (
    <p aria-live="polite">
      این عضو {formatMoney(debt)} بدهی دارد که از همین شارژ تسویه می‌شود
      {share !== null &&
        (isPositiveMoney(share.owed)
          ? `؛ ${formatMoney(share.taken)} آن الان و ${formatMoney(share.owed)} هنوز می‌ماند`
          : `؛ ${formatMoney(share.left)} در کیف پول می‌ماند`)}
      .
    </p>
  );
}
