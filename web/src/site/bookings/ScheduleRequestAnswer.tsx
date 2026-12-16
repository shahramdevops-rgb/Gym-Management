import { useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { errorMessage } from "@/lib/errors";
import { formatDate } from "@/lib/format";

import { formatDayLabel, formatSessionTimes, formatSlot } from "../timetable/labels";
import {
  useAcceptScheduleRequest,
  useDeclineScheduleRequest,
  type ScheduleRequest,
  type SessionDate,
} from "./api";

/**
 * A student's pick waiting for the trainer (BUSINESS_RULES.md §15 *The student picks their
 * sessions*, roadmap 15.6d): the weekly sessions sent, and «تأیید» / «رد». «تأیید» saves them as the
 * trainer's own «ذخیره برنامه» would, from now to the period's last day; when a date has filled since,
 * nothing is saved and the full dates are named. «رد» asks nothing, since the student may pick
 * again. Shown on «درخواست‌ها» and on the student's «برنامهٔ ثابت».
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
  const [full, setFull] = useState<SessionDate[]>([]);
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

      {full.length > 0 && (
        <Alert variant="destructive">
          <div className="space-y-1">
            <p>این سانس‌ها جای خالی ندارند و برنامه ذخیره نشد:</p>
            <ul aria-label="سانس‌های پر">
              {full.map((session) => (
                <li key={session.date + session.start + session.end}>
                  {formatDayLabel(session.date)}، {formatSessionTimes(session)}
                </li>
              ))}
            </ul>
            <p>ظرفیت آن سانس‌ها را بیشتر کنید یا درخواست را رد کنید.</p>
          </div>
        </Alert>
      )}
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
