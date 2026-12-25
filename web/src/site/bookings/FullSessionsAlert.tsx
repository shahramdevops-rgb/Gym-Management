import { Alert } from "@/components/ui/alert";
import { toPersianDigits } from "@/lib/format";

import { formatDayLabel, formatSessionTimes } from "../timetable/labels";
import type { FullSession } from "./api";

/**
 * Why a program was not saved: its dates with no room (BUSINESS_RULES.md §15 *Students in sessions*).
 * A place another student's pick holds while it waits (roadmap 15.6g) counts as taken, so it is
 * named: the trainer frees or fills it by answering that pick. `instead` is what else they can do.
 */
export function FullSessionsAlert({ full, instead }: { full: FullSession[]; instead: string }) {
  if (full.length === 0) {
    return null;
  }

  const someWait = full.some((session) => Number(session.waiting) > 0);

  return (
    <Alert variant="destructive">
      <div className="space-y-1">
        <p>این سانس‌ها جای خالی ندارند و برنامه ذخیره نشد:</p>
        <ul aria-label="سانس‌های پر">
          {full.map((session) => (
            <li key={session.date + session.start + session.end}>
              {formatDayLabel(session.date)}، {formatSessionTimes(session)}
              {Number(session.waiting) > 0 &&
                ` (${toPersianDigits(session.waiting)} نفر در انتظار تأیید شما)`}
            </li>
          ))}
        </ul>
        <p>
          ظرفیت آن سانس‌ها را بیشتر کنید
          {someWait && "، به درخواست‌های در انتظار پاسخ دهید"} یا {instead}.
        </p>
      </div>
    </Alert>
  );
}
