import type { ReactNode } from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";

interface ConfirmMoneyDialogProps {
  open: boolean;
  title: string;
  /** What is about to be written, and what is left after it. */
  children: ReactNode;
  confirmLabel: string;
  pending: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

/**
 * The box of the last question before money is written (BUSINESS_RULES.md §5 *Confirming money at the
 * desk*); what it asks is the caller's: `ConfirmPaymentDialog` for a payment, the wallet's forms for
 * money given back (§18). "No" closes it and leaves the form under it as it was.
 */
export function ConfirmMoneyDialog({
  open,
  title,
  children,
  confirmLabel,
  pending,
  onConfirm,
  onCancel,
}: ConfirmMoneyDialogProps) {
  return (
    <Dialog
      open={open}
      onOpenChange={(next) => {
        if (!next && !pending) {
          onCancel();
        }
      }}
    >
      <DialogContent>
        {open && (
          <>
            <DialogHeader>
              <DialogTitle>{title}</DialogTitle>
              <DialogDescription>{children}</DialogDescription>
            </DialogHeader>
            <div className="flex flex-wrap gap-2">
              <Button type="button" disabled={pending} onClick={onConfirm}>
                {pending ? "در حال ثبت…" : confirmLabel}
              </Button>
              <Button type="button" variant="outline" disabled={pending} onClick={onCancel}>
                خیر، برگرد
              </Button>
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}
