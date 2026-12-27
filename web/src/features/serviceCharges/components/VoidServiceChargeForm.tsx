import { useForm } from "react-hook-form";

import { FormField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { dialogActionsClassName } from "@/components/ui/dialogActions";
import { OnlineReturnNote } from "@/features/payments/components/OnlineReturnNote";
import { WalletReturnNote } from "@/features/wallets/components/WalletReturnNote";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { cn } from "@/lib/utils";

import { useVoidServiceCharge } from "../api";
import { emptyVoidServiceChargeValues, voidServiceChargeSchema } from "../schemas";

const codeFields = {
  "ServiceCharges.VoidReasonRequired": "reason",
  "ServiceCharges.VoidReasonTooLong": "reason",
} as const;

interface VoidServiceChargeFormProps {
  serviceChargeId: string;
  /** True when money has been taken against this charge, so the void will give it back. */
  refundWarning: boolean;
  /** What of it its member paid at the gateway, which the desk does not hand back (§17). */
  paidOnline: number | string;
  /** Whose wallet may have paid for it; null for a guest's, and for what no wallet pays for (§18). */
  walletMemberId: string | null;
  onDone: () => void;
  onCancel: () => void;
}

/**
 * Undoes a charge without erasing it (BUSINESS_RULES.md §7, §5: financial records are never
 * deleted). The reason is the whole record of what happened, so it is required; the API refuses a
 * blank one too.
 */
export function VoidServiceChargeForm({
  serviceChargeId,
  refundWarning,
  paidOnline,
  walletMemberId,
  onDone,
  onCancel,
}: VoidServiceChargeFormProps) {
  const voidCharge = useVoidServiceCharge();

  const form = useForm({
    resolver: zodResolver(voidServiceChargeSchema),
    defaultValues: emptyVoidServiceChargeValues,
  });

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      await voidCharge.mutateAsync({ id: serviceChargeId, reason: values.reason });
      onDone();
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;

  return (
    <form className="space-y-3" onSubmit={onSubmit} noValidate>
      {errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}

      {refundWarning && (
        <Alert>
          مبلغی که برای این مورد پرداخت شده است، با همین دلیل به عضو بازگردانده می‌شود.
          <WalletReturnNote memberId={walletMemberId} />
          <OnlineReturnNote paidOnline={paidOnline} />
        </Alert>
      )}

      <FormField label="دلیل ابطال" error={errors.reason?.message} {...form.register("reason")} />

      <div className={cn("flex gap-2", dialogActionsClassName)}>
        <Button type="submit" size="sm" variant="destructive" disabled={isSubmitting}>
          تأیید ابطال
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </form>
  );
}
