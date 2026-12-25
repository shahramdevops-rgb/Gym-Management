import { Button } from "@/components/ui/button";
import { toPersianDigits } from "@/lib/format";

import type { TimetableImpact } from "./api";
import { formatDayLabel, formatSessionTimes } from "./labels";

/** A change checked and held until the trainer answers the warning. */
export interface HeldChange {
  impact: TimetableImpact;
  save: () => void;
}

/** The sessions named one by one; a pattern's change may touch many more dates than fit a phone. */
const shownSessions = 8;

/** «۲ شاگرد»، «۱ نفر در انتظار تأیید» or both: who a change reaches, those with a pick waiting apart (15.6g). */
function people({
  students,
  waiting,
}: {
  students: number | string;
  waiting: number | string;
}): string {
  const parts = [];
  if (Number(students) > 0) {
    parts.push(`${toPersianDigits(students)} شاگرد`);
  }
  if (Number(waiting) > 0) {
    parts.push(`${toPersianDigits(waiting)} نفر در انتظار تأیید`);
  }
  return parts.join(" و ");
}

/**
 * The warning before a change of the timetable that touches students (BUSINESS_RULES.md §15
 * *Students in sessions*, roadmap 15.6b): how many students, and each session it removes, moves
 * or leaves with too little room, the students whose pick holds a place in one counted apart
 * (15.6g). The trainer saves anyway or not; it stands where the change's own buttons were.
 */
export function ImpactWarning({
  impact,
  pending,
  onSave,
  onCancel,
}: {
  impact: TimetableImpact;
  pending: boolean;
  onSave: () => void;
  onCancel: () => void;
}) {
  const hidden = impact.sessions.length - shownSessions;

  return (
    <div
      role="alert"
      className="space-y-3 rounded-xl border border-destructive/30 bg-destructive/8 p-3 text-sm"
    >
      <p className="font-semibold text-destructive">این تغییر به {people(impact)} می‌رسد:</p>
      <ul aria-label="سانس‌های درگیر" className="space-y-1">
        {impact.sessions.slice(0, shownSessions).map((session) => (
          <li key={session.date + session.start + session.end}>
            {formatDayLabel(session.date)}، {formatSessionTimes(session)}: {people(session)}،{" "}
            {session.removed
              ? "سانس لغو می‌شود"
              : Number(session.waiting) > 0
                ? "برای همه جا نمی‌ماند"
                : "ظرفیت از شاگردانش کمتر می‌شود"}
          </li>
        ))}
        {hidden > 0 && <li>و {toPersianDigits(hidden)} سانس دیگر</li>}
      </ul>
      {Number(impact.students) > 0 && (
        <p className="text-muted-foreground">شاگردان سانسی که لغو شود، آن را «لغو شد» می‌بینند.</p>
      )}
      {Number(impact.waiting) > 0 && (
        <p className="text-muted-foreground">
          کسی که در انتظار تأیید است پیامی نمی‌گیرد؛ درخواستش می‌ماند تا به آن پاسخ دهید.
        </p>
      )}
      <div className="flex flex-wrap gap-2">
        <Button variant="destructive" disabled={pending} onClick={onSave}>
          {pending ? "در حال ثبت…" : "ذخیره با این حال"}
        </Button>
        <Button variant="outline" disabled={pending} onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </div>
  );
}
