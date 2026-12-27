import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";

import type { Announcement } from "../api";

interface TakeBackDialogProps {
  /** Null keeps the box closed. */
  announcement: Announcement | null;
  pending: boolean;
  error: string | null;
  onConfirm: () => void;
  onCancel: () => void;
}

/**
 * The question before «برداشتن» (BUSINESS_RULES.md §19). Nothing brings one back, only another written
 * again, so a stray press is worth one more click.
 */
export function TakeBackDialog({
  announcement,
  pending,
  error,
  onConfirm,
  onCancel,
}: TakeBackDialogProps) {
  return (
    <Dialog
      open={announcement !== null}
      onOpenChange={(open) => {
        if (!open && !pending) {
          onCancel();
        }
      }}
    >
      <DialogContent>
        {announcement !== null && (
          <>
            <DialogHeader>
              <DialogTitle>برداشتن اعلان</DialogTitle>
              <DialogDescription>
                اعلان «<strong className="text-foreground">{announcement.title}</strong>» همین حالا
                از اپ باشگاه برداشته می‌شود و دیگر برنمی‌گردد. در همین فهرست می‌ماند. مطمئن هستید؟
              </DialogDescription>
            </DialogHeader>
            {error !== null && <Alert variant="destructive">{error}</Alert>}
            <div className="flex flex-wrap gap-2">
              <Button type="button" variant="destructive" disabled={pending} onClick={onConfirm}>
                {pending ? "در حال ثبت…" : "بله، برداشته شود"}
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
