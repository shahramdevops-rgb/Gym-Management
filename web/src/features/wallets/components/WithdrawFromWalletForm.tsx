import { useState, type ChangeEvent } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";

import { FormField, MoneyField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { UnansweredNotice } from "@/components/UnansweredNotice";
import { Button } from "@/components/ui/button";
import { paymentMethodLabels } from "@/features/payments/api";
import { ConfirmMoneyDialog } from "@/features/payments/components/ConfirmMoneyDialog";
import { WalletLeft } from "@/features/payments/components/ConfirmPaymentDialog";
import { PaymentMethodField } from "@/features/payments/components/PaymentMethodField";
import { walletProblem } from "@/features/payments/fromWallet";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { formatMoney } from "@/lib/format";
import { normalizeMoney } from "@/lib/money";

import { useWithdrawFromWallet } from "../api";
import { isAlreadyEntered, isAlreadyEnteredDifferently, useWalletRequest } from "../requestId";
import { emptyWithdrawValues, withdrawSchema, type WithdrawValues } from "../schemas";

const codeFields = {
  "Payments.AmountNotPositive": "amount",
  "Payments.AmountTooLarge": "amount",
  "Payments.AmountTooManyDecimals": "amount",
  "Payments.MethodInvalid": "method",
  "Payments.ReferenceNumberTooLong": "referenceNumber",
  "Payments.RefundReasonRequired": "reason",
  "Payments.RefundReasonTooLong": "reason",
  "Wallet.NotEnoughBalance": "amount",
  "Wallet.TrackingNumberRequired": "referenceNumber",
} as const;

interface WithdrawFromWalletFormProps {
  memberId: string;
  balance: string;
  /** Money paid at the gateway ever came on this wallet, by a charge or by a cancel (§18 *Money back*). */
  wasChargedOnline: boolean;
  onDone: (text: string) => void;
  onCancel: () => void;
}

/**
 * «پس دادن موجودی», the Owner's alone (BUSINESS_RULES.md §18 *Money back*): money of the wallet handed
 * back to its member, all of it unless a smaller amount is typed, with how it was given and why. Also
 * how a charge entered by mistake is put right. Sent again after a lost answer, it is written once.
 *
 * A wallet with money of the gateway would turn a card into cash, so its money goes back by bank transfer
 * alone; the tick is for the one other thing that can be meant, a mistake of the desk's own.
 */
export function WithdrawFromWalletForm({
  memberId,
  balance,
  wasChargedOnline,
  onDone,
  onCancel,
}: WithdrawFromWalletFormProps) {
  const withdraw = useWithdrawFromWallet();
  const { unanswered, send: sendOnce, startNew } = useWalletRequest("withdrawal", memberId);
  const [toConfirm, setToConfirm] = useState<WithdrawValues | null>(null);

  const form = useForm<WithdrawValues>({
    resolver: zodResolver(withdrawSchema(wasChargedOnline)),
    defaultValues: emptyWithdrawValues(balance, wasChargedOnline),
  });
  const isDeskMistake = useWatch({ control: form.control, name: "isDeskMistake" });
  const isTransferOnly = wasChargedOnline && !isDeskMistake;
  const deskMistake = form.register("isDeskMistake", {
    onChange: (event: ChangeEvent<HTMLInputElement>) => {
      // Put right, the money goes the way it came: the Owner picks which, as everywhere else.
      const none = "" as WithdrawValues["method"];
      form.setValue("method", event.target.checked ? none : "BankTransfer");
      form.clearErrors();
    },
  });

  const onSubmit = form.handleSubmit((values) => {
    // After a lost answer this money may already be off the balance, so the API alone can say.
    const problem = unanswered === null ? walletProblem("Wallet", values.amount, balance) : null;
    if (problem !== null) {
      form.setError("amount", { type: "manual", message: problem });
      return;
    }
    setToConfirm(values);
  });

  async function send(values: WithdrawValues) {
    try {
      const amount = normalizeMoney(values.amount);
      const change = await sendOnce({ amount }, (requestId) =>
        withdraw.mutateAsync({
          memberId,
          amount,
          method: values.method,
          referenceNumber:
            values.referenceNumber.trim() === "" ? null : values.referenceNumber.trim(),
          reason: values.reason,
          isDeskMistake: values.isDeskMistake,
          requestId,
        }),
      );
      onDone(`${formatMoney(change.amount)} به عضو پس داده شد.`);
    } catch (problem) {
      if (isAlreadyEntered(problem)) {
        onDone("این پس دادن بار اول ثبت شده بود و دوباره ثبت نشد؛ موجودی را ببینید.");
        return;
      }
      if (isAlreadyEnteredDifferently(problem)) {
        onDone(
          "پس دادن قبلی با مبلغ یا روش دیگری ثبت شده بود و این بار چیزی ثبت نشد؛ موجودی را ببینید.",
        );
        return;
      }
      setToConfirm(null);
      applyServerErrors(problem, form.setError, codeFields);
    }
  }

  const { errors } = form.formState;

  return (
    <>
      <form
        aria-label="پس دادن موجودی"
        className="space-y-3 rounded-lg border p-3 text-sm"
        onSubmit={onSubmit}
        noValidate
      >
        <p className="font-medium">پس دادن موجودی</p>

        {errors.root?.server !== undefined && (
          <Alert variant="destructive">{errors.root.server.message}</Alert>
        )}
        {unanswered !== null && (
          <UnansweredNotice what="پس دادن" request={unanswered} onStartNew={startNew} />
        )}

        {wasChargedOnline && (
          <>
            <p className="text-muted-foreground">
              در این کیف پول پولی هست که آنلاین پرداخت شده؛ موجودی‌اش فقط با انتقال بانکی به حساب
              خود عضو و با شماره پیگیری پس داده می‌شود.
            </p>
            <label className="flex w-fit items-center gap-2">
              <input type="checkbox" className="size-4 accent-primary" {...deskMistake} />
              اصلاح پولی است که پذیرش اشتباه ثبت کرده
            </label>
          </>
        )}

        <div className="flex flex-wrap items-start gap-3">
          <div className="w-44">
            <Controller
              control={form.control}
              name="amount"
              render={({ field }) => (
                <MoneyField
                  label="مبلغ (تومان)"
                  error={errors.amount?.message}
                  name={field.name}
                  value={field.value}
                  onChange={field.onChange}
                  onBlur={field.onBlur}
                />
              )}
            />
          </div>
          {!isTransferOnly && (
            <div className="w-36">
              <PaymentMethodField error={errors.method?.message} {...form.register("method")} />
            </div>
          )}
          <div className="min-w-40 flex-1">
            <FormField
              label={isTransferOnly ? "شماره پیگیری انتقال" : "شماره پیگیری (اختیاری)"}
              dir="ltr"
              autoComplete="off"
              error={errors.referenceNumber?.message}
              {...form.register("referenceNumber")}
            />
          </div>
        </div>
        <FormField label="دلیل" error={errors.reason?.message} {...form.register("reason")} />

        <div className="flex flex-wrap gap-2">
          <Button type="submit" size="sm" variant="destructive" disabled={withdraw.isPending}>
            {withdraw.isPending ? "در حال ثبت…" : "تأیید پس دادن"}
          </Button>
          <Button
            type="button"
            size="sm"
            variant="ghost"
            disabled={withdraw.isPending}
            onClick={onCancel}
          >
            انصراف
          </Button>
        </div>
      </form>

      <ConfirmMoneyDialog
        open={toConfirm !== null}
        title="آیا پول به عضو پس داده شد؟"
        confirmLabel="بله، پس داده شد"
        pending={withdraw.isPending}
        onConfirm={() => {
          if (toConfirm !== null) {
            void send(toConfirm);
          }
        }}
        onCancel={() => setToConfirm(null)}
      >
        {toConfirm !== null && (
          <>
            مبلغ{" "}
            <strong className="text-foreground">
              {formatMoney(normalizeMoney(toConfirm.amount))}
            </strong>{" "}
            با روش{" "}
            <strong className="text-foreground">{paymentMethodLabels[toConfirm.method]}</strong> به
            عضو داده و از کیف پولش کم می‌شود و{" "}
            <WalletLeft balance={balance} amount={normalizeMoney(toConfirm.amount)} /> در آن
            می‌ماند. فقط اگر پول واقعاً پس داده شده، تأیید کنید.
          </>
        )}
      </ConfirmMoneyDialog>
    </>
  );
}
