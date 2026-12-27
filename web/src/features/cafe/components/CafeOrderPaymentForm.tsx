import { useState } from "react";
import { Controller, useForm } from "react-hook-form";

import { FormField, MoneyField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { ConfirmPaymentDialog } from "@/features/payments/components/ConfirmPaymentDialog";
import { PaymentMethodField } from "@/features/payments/components/PaymentMethodField";
import {
  paymentMethodWidth,
  walletCodeFields,
  walletProblem,
} from "@/features/payments/fromWallet";
import {
  emptyRegisterPaymentValues,
  registerPaymentSchema,
  type RegisterPaymentValues,
} from "@/features/payments/schemas";
import { usePaymentWallet } from "@/features/wallets/api";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { normalizeMoney } from "@/lib/money";

import { useRegisterCafeOrderPayment } from "../api";

const codeFields = {
  "Payments.AmountNotPositive": "amount",
  "Payments.AmountTooLarge": "amount",
  "Payments.AmountTooManyDecimals": "amount",
  "Payments.MethodInvalid": "method",
  "Payments.ReferenceNumberTooLong": "referenceNumber",
  "Payments.Overpayment": "amount",
  "CafeOrders.PaidMoreThanTheOrder": "amount",
  ...walletCodeFields,
} as const;

interface CafeOrderPaymentFormProps {
  orderId: string;
  /** Whose order it is: a member may pay it from their wallet (§18). Null for a guest's. */
  memberId: string | null;
  /** What is still owed, offered as the amount: settling in full is the usual case. */
  outstanding: number | string;
  onDone: () => void;
  onCancel: () => void;
}

/**
 * Money against an order left on a member's account (BUSINESS_RULES.md §8: settled later with
 * ordinary payments). The same schema, fields and error codes as a subscription payment or a
 * هوازی charge; only the endpoint differs.
 */
export function CafeOrderPaymentForm({
  orderId,
  memberId,
  outstanding,
  onDone,
  onCancel,
}: CafeOrderPaymentFormProps) {
  const registerPayment = useRegisterCafeOrderPayment();
  const wallet = usePaymentWallet(memberId);
  // The checked values waiting for "was the money received?"; nothing is sent before the answer.
  const [toConfirm, setToConfirm] = useState<RegisterPaymentValues | null>(null);

  const form = useForm<RegisterPaymentValues>({
    resolver: zodResolver(registerPaymentSchema),
    defaultValues: {
      ...emptyRegisterPaymentValues,
      amount: String(outstanding).replace(/\.00$/, ""),
    },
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
        orderId,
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
        <Button type="submit" size="sm" disabled={registerPayment.isPending}>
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
