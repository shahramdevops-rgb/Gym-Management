import { useState } from "react";
import { useForm } from "react-hook-form";

import { FormField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { dialogActionsClassName } from "@/components/ui/dialogActions";
import {
  amountToUndo,
  cancelledMoneyText,
  useCancelPreview,
} from "@/features/payments/cancelledMoney";
import { CancelledMoneyNote } from "@/features/payments/components/CancelledMoneyNote";
import { useMoneyRefresh } from "@/features/wallets/api";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { isPositiveMoney } from "@/lib/money";
import { cn } from "@/lib/utils";

import { useVoidServiceCharge } from "../api";
import { emptyVoidServiceChargeValues, voidServiceChargeSchema } from "../schemas";

const codeFields = {
  "ServiceCharges.VoidReasonRequired": "reason",
  "ServiceCharges.VoidReasonTooLong": "reason",
} as const;

interface VoidServiceChargeFormProps {
  serviceChargeId: string;
  /** What has been paid against it: on the member's wallet, or back the way it came (§18). */
  netPaid: number | string;
  /** With what became of the money, empty when none was paid. */
  onDone: (money: string) => void;
  onCancel: () => void;
}

/**
 * Undoes a charge without erasing it (BUSINESS_RULES.md §7, §5: financial records are never
 * deleted). The reason is the whole record of what happened, so it is required; the API refuses a
 * blank one too.
 */
export function VoidServiceChargeForm({
  serviceChargeId,
  netPaid,
  onDone,
  onCancel,
}: VoidServiceChargeFormProps) {
  const voidCharge = useVoidServiceCharge();
  const refresh = useMoneyRefresh();
  const paid = isPositiveMoney(netPaid);
  const preview = useCancelPreview("ServiceCharge", serviceChargeId, { enabled: paid });
  const [neverReceived, setNeverReceived] = useState(false);

  const form = useForm({
    resolver: zodResolver(voidServiceChargeSchema),
    defaultValues: emptyVoidServiceChargeValues,
  });

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await voidCharge.mutateAsync({
        id: serviceChargeId,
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

      <FormField label="دلیل ابطال" error={errors.reason?.message} {...form.register("reason")} />

      <div className={cn("flex gap-2", dialogActionsClassName)}>
        <Button
          type="submit"
          size="sm"
          variant="destructive"
          disabled={isSubmitting || (paid && !preview.isSuccess)}
        >
          تأیید ابطال
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </form>
  );
}
