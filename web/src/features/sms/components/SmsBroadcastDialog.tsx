import { Link } from "react-router";

import { paths } from "@/app/paths";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import type { DiscountCode } from "@/features/discounts/api";
import { errorMessage } from "@/lib/errors";

import { useSmsSettings, type Broadcast, type BroadcastGroup } from "../api";
import { BroadcastForm } from "./BroadcastForm";

interface SmsBroadcastDialogProps {
  title: string;
  description: string;
  /** The ready text, which the Owner may change. */
  text: string;
  code?: DiscountCode;
  group?: BroadcastGroup;
  onClose: () => void;
  onSent: (broadcast: Broadcast) => void;
}

/**
 * The broadcast's own form over another page, begun with a ready text (task 17.10): for a discount code,
 * and for an announcement just made. Its switches stay on «تنظیمات پیامک».
 */
export function SmsBroadcastDialog({
  title,
  description,
  text,
  code,
  group,
  onClose,
  onSent,
}: SmsBroadcastDialogProps) {
  const settings = useSmsSettings();

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent
        fullScreenOnPhone
        className="sm:max-w-xl"
        onOpenAutoFocus={(event) => event.preventDefault()}
      >
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>

        {settings.isPending && <LoadingState />}
        {settings.isError && <Alert variant="destructive">{errorMessage(settings.error)}</Alert>}
        {settings.isSuccess &&
          (settings.data.enabled && settings.data.broadcast.enabled ? (
            <BroadcastForm
              off={false}
              code={code}
              initialText={text}
              initialGroup={group}
              onSent={onSent}
            />
          ) : (
            <Alert role="status">
              <span>
                پیامک گروهی خاموش است؛ اول در{" "}
                <Link className="underline underline-offset-4" to={paths.smsBroadcast}>
                  تنظیمات پیامک
                </Link>{" "}
                روشنش کنید.
              </span>
            </Alert>
          ))}
      </DialogContent>
    </Dialog>
  );
}
