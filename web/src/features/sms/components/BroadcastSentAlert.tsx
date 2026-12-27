import { Link } from "react-router";

import { paths } from "@/app/paths";
import { Alert } from "@/components/ui/alert";

import type { Broadcast } from "../api";
import { broadcastStopReasonLabels } from "../labels";

interface BroadcastSentAlertProps {
  broadcast: Broadcast;
  /** On the broadcast's own card, which shows how far it got; elsewhere a link leads there. */
  onCard?: boolean;
}

/** What the page says after «بله، بفرست»: sending, or saved but stopped before its job began. */
export function BroadcastSentAlert({ broadcast, onCard = false }: BroadcastSentAlertProps) {
  // Saved, but the job runner could not take it: the API stops it at once.
  const stopped = broadcast.status === "Stopped" && broadcast.stopReason !== null;
  const where = onCard ? (
    "همین کارت"
  ) : (
    <Link className="underline underline-offset-4" to={paths.smsBroadcast}>
      پیامک گروهی
    </Link>
  );

  return (
    <Alert variant={stopped ? "destructive" : "success"} role="status">
      {stopped ? (
        <span>
          پیامک گروهی ثبت شد ولی ارسالش شروع نشد ({broadcastStopReasonLabels[broadcast.stopReason!]}
          )؛ «ادامه ارسال» را در {where} بزنید.
        </span>
      ) : (
        <span>پیامک گروهی در حال ارسال است؛ پیشرفتش در {where} دیده می‌شود.</span>
      )}
    </Alert>
  );
}
