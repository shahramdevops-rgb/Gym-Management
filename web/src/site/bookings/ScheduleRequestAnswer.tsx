import { useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { errorMessage } from "@/lib/errors";
import { formatDate } from "@/lib/format";

import { formatSlot } from "../timetable/labels";
import {
  useAcceptScheduleRequest,
  useDeclineScheduleRequest,
  type FullSession,
  type ScheduleRequest,
} from "./api";
import { FullSessionsAlert } from "./FullSessionsAlert";

/**
 * A student's pick waiting for the trainer (BUSINESS_RULES.md §15 *The student picks their
 * sessions*, roadmap 15.6d): the weekly sessions sent, and «تأیید» / «رد». «تأیید» saves them as the
 * trainer's own «ذخیره برنامه» would, from now to the period's last day. The pick holds its places
 * while it waits (15.6g), so a date is full only when something changed after it was sent, such as a
 * capacity lowered: nothing is saved then and the full dates are named. «رد» asks nothing, since the
 * student may pick again. Shown on «درخواست‌ها» and on the student's «برنامهٔ ثابت».
 */
export function ScheduleRequestAnswer({
  request,
  canAccept = true,
}: {
  request: ScheduleRequest;
  /** `false` once the period is over: «تأیید» waits for «تمدید». */
  canAccept?: boolean;
}) {
  const accept = useAcceptScheduleRequest();
  const decline = useDeclineScheduleRequest();
  const [full, setFull] = useState<FullSession[]>([]);
  const pending = accept.isPending || decline.isPending;
  const failure = accept.error ?? decline.error;

  const reset = () => {
    accept.reset();
    decline.reset();
    setFull([]);
  };

  return (
    <div className="space-y-2">
      <p className="text-sm text-muted-foreground">
        فرستاده در {formatDate(request.requestedOn)}، هر هفته:
      </p>
      <ul aria-label="سانس‌های انتخاب‌شده" className="flex flex-wrap gap-1">
        {request.slots.map((slot) => (
          <li
            key={slot.day + slot.start + slot.end}
            className="rounded-md bg-muted px-2 py-1 text-sm"
          >
            {formatSlot(slot)}
          </li>
        ))}
      </ul>

      <FullSessionsAlert full={full} instead="این درخواست را رد کنید" />
      {failure !== null && <Alert variant="destructive">{errorMessage(failure)}</Alert>}

      <div className="flex gap-2">
        <Button
          size="sm"
          disabled={pending || !canAccept}
          onClick={() => {
            reset();
            accept.mutate(request.id, { onSuccess: (result) => setFull(result.full) });
          }}
        >
          تأیید
        </Button>
        <Button
          variant="outline"
          size="sm"
          disabled={pending}
          onClick={() => {
            reset();
            decline.mutate(request.id);
          }}
        >
          رد
        </Button>
      </div>
    </div>
  );
}
