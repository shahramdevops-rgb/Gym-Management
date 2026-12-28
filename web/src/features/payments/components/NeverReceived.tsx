import { useState } from "react";
import { useForm } from "react-hook-form";

import { FormField } from "@/components/FormField";
import { NewBadge } from "@/components/NewBadge";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { dialogActionsClassName } from "@/components/ui/dialogActions";
import { hasRole, useCurrentUser } from "@/features/auth/api";
import { errorMessage } from "@/lib/errors";
import { formatMoney } from "@/lib/format";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { cn } from "@/lib/utils";

import { neverReceivedNewUntil, useHandover, useUndoPayment } from "../cancelledMoney";
import { undoPaymentSchema } from "../schemas";
import { AlreadyOnWalletNote, HandoverItems } from "./HandoverItems";

const codeFields = {
  "Payments.RefundReasonRequired": "reason",
  "Payments.RefundReasonTooLong": "reason",
} as const;

/** On a payment that was undone and on the row that undid it, so each explains the other. */
export function NeverReceivedBadge() {
  return <Badge variant="warning">دریافت نشده بود</Badge>;
}

/**
 * «این پول دریافت نشده بود» on a row of the payments (BUSINESS_RULES.md §18), for the Owner alone and
 * only while the payment still stands. Small beside the row's note: it is for the rare mistake, on
 * every row of a list read all day.
 */
export function NeverReceivedButton({ paymentId }: { paymentId: string }) {
  const [open, setOpen] = useState(false);
  const isOwner = hasRole(useCurrentUser().data, "Owner");

  if (!isOwner) {
    return null;
  }

  return (
    <>
      <Button
        type="button"
        size="sm"
        variant="ghost"
        className="-mx-1 h-auto px-1 py-0.5 text-xs font-normal text-muted-foreground underline-offset-4 hover:underline"
        aria-label="این پول دریافت نشده بود"
        onClick={() => setOpen(true)}
      >
        دریافت نشده بود؟
      </Button>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent>
          {open && <NeverReceivedForm paymentId={paymentId} onClose={() => setOpen(false)} />}
        </DialogContent>
      </Dialog>
    </>
  );
}

function NeverReceivedForm({ paymentId, onClose }: { paymentId: string; onClose: () => void }) {
  const handover = useHandover(paymentId);
  const undo = useUndoPayment();
  const form = useForm({
    resolver: zodResolver(undoPaymentSchema),
    defaultValues: { reason: "" },
  });

  const onSubmit = form.handleSubmit(async ({ reason }) => {
    if (handover.data === undefined) {
      return;
    }
    try {
      await undo.mutateAsync({ id: paymentId, reason, amount: handover.data.amount });
      onClose();
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;

  return (
    <>
      <DialogHeader>
        <DialogTitle className="flex items-center gap-2">
          این پول دریافت نشده بود
          <NewBadge until={neverReceivedNewUntil} />
        </DialogTitle>
        <DialogDescription>
          برای وقتی است که پولی ثبت شده ولی به باشگاه نرسیده. خود خرید لغو نمی‌شود و چیزی به کیف پول
          عضو نمی‌رود.
        </DialogDescription>
      </DialogHeader>

      {handover.isPending && <LoadingState className="py-2" />}
      {handover.isError && <Alert variant="destructive">{errorMessage(handover.error)}</Alert>}
      {handover.isSuccess && (
        <form className="space-y-3 text-sm" onSubmit={onSubmit} noValidate>
          {errors.root?.server !== undefined && (
            <Alert variant="destructive">{errors.root.server.message}</Alert>
          )}
          <p>
            <strong>{formatMoney(handover.data.amount)}</strong> از «دریافتی» امروز کم می‌شود و{" "}
            {handover.data.items.length === 1
              ? "این مورد دوباره بدهی عضو می‌شود:"
              : "این موارد که با هم پرداخت شده بودند، دوباره بدهی عضو می‌شوند:"}
          </p>
          <HandoverItems items={handover.data.items} />
          <AlreadyOnWalletNote amount={handover.data.alreadyOnWallet} />
          <FormField label="دلیل" error={errors.reason?.message} {...form.register("reason")} />
          <div className={cn("flex gap-2", dialogActionsClassName)}>
            <Button type="submit" size="sm" variant="destructive" disabled={isSubmitting}>
              {isSubmitting ? "در حال ثبت…" : "بله، دریافت نشده بود"}
            </Button>
            <Button type="button" size="sm" variant="ghost" onClick={onClose}>
              انصراف
            </Button>
          </div>
        </form>
      )}
    </>
  );
}
