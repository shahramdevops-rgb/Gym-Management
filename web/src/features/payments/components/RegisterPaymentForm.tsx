import { useState } from "react";
import { Controller, useForm } from "react-hook-form";

import { FormField, MoneyField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { usePaymentWallet } from "@/features/wallets/api";
import { stateEdge } from "@/lib/edges";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { normalizeMoney } from "@/lib/money";
import { cn } from "@/lib/utils";

import { useRegisterPayment } from "../api";
import { paymentMethodWidth, walletCodeFields, walletProblem } from "../fromWallet";
import {
  emptyRegisterPaymentValues,
  registerPaymentSchema,
  type RegisterPaymentValues,
} from "../schemas";
import { ConfirmPaymentDialog } from "./ConfirmPaymentDialog";
import { PaymentMethodField } from "./PaymentMethodField";

const codeFields = {
  "Payments.AmountNotPositive": "amount",
  "Payments.AmountTooLarge": "amount",
  "Payments.AmountTooManyDecimals": "amount",
  "Payments.MethodInvalid": "method",
  "Payments.ReferenceNumberTooLong": "referenceNumber",
  "Payments.Overpayment": "amount",
  ...walletCodeFields,
} as const;

interface RegisterPaymentFormProps {
  /** Whose plan it is: they may pay it from their wallet (BUSINESS_RULES.md §18). */
  memberId: string;
  subscriptionId: string;
  onDone: () => void;
  onCancel: () => void;
}

/** Opens under a subscription's row in the history table: partial or full payment (BUSINESS_RULES.md §5). */
export function RegisterPaymentForm({
  memberId,
  subscriptionId,
  onDone,
  onCancel,
}: RegisterPaymentFormProps) {
  const registerPayment = useRegisterPayment();
  const wallet = usePaymentWallet(memberId);
  // The checked values waiting for "was the money received?"; nothing is sent before the answer.
  const [toConfirm, setToConfirm] = useState<RegisterPaymentValues | null>(null);

  const form = useForm<RegisterPaymentValues>({
    resolver: zodResolver(registerPaymentSchema),
    defaultValues: emptyRegisterPaymentValues,
  });

  const onSubmit = form.handleSubmit((values) => {
    const problem = walletProblem(values.method, values.amount, wallet);
    if (problem !== null) {
      form.setError("amount", { type: "manual", message: problem });
      return;
    }
    setToConfirm(values);
  });

  async function send(values: RegisterPaymentValues) {
    try {
      await registerPayment.mutateAsync({
        subscriptionId,
        amount: normalizeMoney(values.amount),
        method: values.method,
        referenceNumber:
          values.referenceNumber.trim() === "" ? null : values.referenceNumber.trim(),
      });
      onDone();
    } catch (problem) {
      setToConfirm(null);
      applyServerErrors(problem, form.setError, codeFields);
    }
  }

  const { errors } = form.formState;

  return (
    <>
      <form className="flex flex-wrap items-end gap-3" onSubmit={onSubmit} noValidate>
        {errors.root?.server !== undefined && (
          <Alert variant="destructive">{errors.root.server.message}</Alert>
        )}

        <div className="w-40">
          <Controller
            control={form.control}
            name="amount"
            render={({ field }) => (
              <MoneyField
                label="مبلغ (تومان)"
                placeholder="۹۰۰٬۰۰۰"
                error={errors.amount?.message}
                name={field.name}
                value={field.value}
                onChange={field.onChange}
                onBlur={field.onBlur}
              />
            )}
          />
        </div>
        <div className={paymentMethodWidth(wallet)}>
          <PaymentMethodField
            walletBalance={wallet}
            error={errors.method?.message}
            {...form.register("method")}
          />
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
        {/* Green like «ثبت پرداخت» on the row that opened it (13.2j). */}
        <Button
          type="submit"
          size="sm"
          variant="ghost"
          className={cn(stateEdge.success, "hover:bg-success/10 hover:text-success-ink")}
          disabled={registerPayment.isPending}
        >
          تأیید پرداخت
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </form>

      <ConfirmPaymentDialog
        payment={
          toConfirm === null
            ? null
            : { amount: normalizeMoney(toConfirm.amount), method: toConfirm.method }
        }
        walletBalance={wallet}
        pending={registerPayment.isPending}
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
