import { useState } from "react";
import { useForm } from "react-hook-form";

import { TextareaField } from "@/components/FormField";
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
import { normalizePersianText } from "@/lib/normalize";

import { useCancelSubscription } from "../api";
import { cancelSubscriptionSchema } from "../schemas";

const codeFields = {
  "Subscriptions.CancelReasonRequired": "reason",
  "Subscriptions.CancelReasonTooLong": "reason",
} as const;

interface CancelSubscriptionFormProps {
  subscriptionId: string;
  /** What has been paid on it, all of which goes on the member's wallet. */
  netPaid: number | string;
  /** With what became of the money, empty when none was paid. */
  onDone: (money: string) => void;
  onCancel: () => void;
}

/**
 * Opens under a subscription's row in the history table (BUSINESS_RULES.md §4 Cancel). Owner only.
 * Everything paid on it goes on the member's wallet (§18, roadmap 18.11), so the box says how much
 * before the Owner confirms, as the cafe's cancel does.
 */
export function CancelSubscriptionForm({
  subscriptionId,
  netPaid,
  onDone,
  onCancel,
}: CancelSubscriptionFormProps) {
  const cancelSubscription = useCancelSubscription();
  const refresh = useMoneyRefresh();
  const paid = isPositiveMoney(netPaid);
  const preview = useCancelPreview("Subscription", subscriptionId, { enabled: paid });
  const [neverReceived, setNeverReceived] = useState(false);

  const form = useForm({
    resolver: zodResolver(cancelSubscriptionSchema),
    defaultValues: { reason: "" },
  });

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await cancelSubscription.mutateAsync({
        id: subscriptionId,
        reason: normalizePersianText(values.reason),
        neverReceivedAmount: amountToUndo(preview.data, neverReceived),
      });
      // Refreshed here, not in the hook, because the wallet's api already imports this feature's.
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
    <form className="flex flex-wrap items-end gap-3" onSubmit={onSubmit} noValidate>
      {errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}

      {paid && (
        <div className="basis-full">
          <CancelledMoneyNote
            preview={preview}
            neverReceived={neverReceived}
            onNeverReceivedChange={setNeverReceived}
          />
        </div>
      )}

      <div className="min-w-64 flex-1">
        <TextareaField
          label="دلیل لغو"
          error={errors.reason?.message}
          {...form.register("reason")}
        />
      </div>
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
    </form>
  );
}
