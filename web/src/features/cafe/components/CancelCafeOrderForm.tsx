import { useState } from "react";
import { useForm } from "react-hook-form";

import { FormField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  amountToUndo,
  cancelledMoneyText,
  useCancelPreview,
} from "@/features/payments/cancelledMoney";
import { CancelledMoneyNote } from "@/features/payments/components/CancelledMoneyNote";
import { useMoneyRefresh } from "@/features/wallets/api";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { isPositiveMoney } from "@/lib/money";

import { useCancelCafeOrder } from "../api";
import { cancelOrderSchema } from "../schemas";

const codeFields = {
  "CafeOrders.CancelReasonRequired": "reason",
  "CafeOrders.CancelReasonTooLong": "reason",
} as const;

interface CancelCafeOrderFormProps {
  orderId: string;
  /** What was paid on the order, net of refunds; zero when nothing was. */
  netPaid: number | string;
  /** With what became of the money, empty when none was paid. */
  onDone: (money: string) => void;
  onCancel: () => void;
}

/**
 * Takes a sale back without erasing it (BUSINESS_RULES.md §8: an order is never edited, it is
 * cancelled with a reason and rung up again). Where the money goes is a rule and not a question
 * (§18): on the member's wallet, or back the way a walk-in and a guest paid it. The form only says so.
 */
export function CancelCafeOrderForm({
  orderId,
  netPaid,
  onDone,
  onCancel,
}: CancelCafeOrderFormProps) {
  const cancelOrder = useCancelCafeOrder();
  const refresh = useMoneyRefresh();
  const paid = isPositiveMoney(netPaid);
  const preview = useCancelPreview("CafeOrder", orderId, { enabled: paid });
  const [neverReceived, setNeverReceived] = useState(false);

  const form = useForm({
    resolver: zodResolver(cancelOrderSchema),
    defaultValues: { reason: "" },
  });

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await cancelOrder.mutateAsync({
        id: orderId,
        reason: values.reason,
        neverReceivedAmount: amountToUndo(preview.data, neverReceived),
      });
      if (paid) {
        await refresh();
      }
      onDone(cancelledMoneyText(preview.data, neverReceived));
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
      // The money may be what changed: the form shows it as it is now.
      if (paid) {
        void preview.refetch();
      }
    }
  });

  const { errors, isSubmitting } = form.formState;

  return (
    <form className="space-y-3" onSubmit={onSubmit} noValidate>
      {errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}

      {paid && (
        <CancelledMoneyNote
          preview={preview}
          neverReceived={neverReceived}
          onNeverReceivedChange={setNeverReceived}
        />
      )}

      <FormField label="دلیل لغو" error={errors.reason?.message} {...form.register("reason")} />

      <div className="flex gap-2">
        <Button
          type="submit"
          size="sm"
          variant="destructive"
          disabled={isSubmitting || (paid && !preview.isSuccess)}
        >
          تأیید لغو
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </form>
  );
}
