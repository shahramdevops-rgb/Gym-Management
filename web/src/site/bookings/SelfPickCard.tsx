import { Check } from "lucide-react";
import { useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatDate, toPersianDigits } from "@/lib/format";
import { cn } from "@/lib/utils";

import { dayNames, formatSlot, toMinutes, weekDays } from "../timetable/labels";
import {
  useCancelMyScheduleRequest,
  useRequestMySchedule,
  type MySessions,
  type SelfPick,
  type SelfPickChoice,
  type WeeklySlot,
} from "./api";

type DayOfWeek = WeeklySlot["day"];

/** A session's times, the same on every day: one row of the grid. */
const timesKey = (slot: { start: string; end: string }) => `${slot.start}-${slot.end}`;
const slotKey = (slot: WeeklySlot) => `${slot.day}-${timesKey(slot)}`;

/**
 * «برنامه‌تان را بچینید» on «سانس‌های من» (BUSINESS_RULES.md §15 *The student picks their sessions*,
 * roadmap 15.6d): shown only once the trainer has allowed it. A grid of the trainer's weekly sessions,
 * rows the times and columns only the days that have one; up to `perWeek` picked, one a day, a full
 * one («پر») never. «ارسال برای مربی» sends them to the trainer, who confirms or declines; until then
 * the pick holds its places (15.6g), and «لغو درخواست» takes it back.
 */
export function SelfPickCard({ mine, selfPick }: { mine: MySessions; selfPick: SelfPick }) {
  const cancel = useCancelMyScheduleRequest();
  const [changing, setChanging] = useState(false);
  const waiting = selfPick.waiting;

  return (
    <Card accent={false} className="gap-3 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          برنامه‌تان را بچینید
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        {selfPick.periodOver ? (
          <p className="text-sm text-muted-foreground">
            دورهٔ مربی‌گری‌تان تمام شده است؛ پس از تمدید دوره می‌توانید برنامه‌تان را بچینید.
          </p>
        ) : (
          <p className="text-sm text-muted-foreground">
            مربی‌تان اجازه داده سانس‌هایتان را خودتان بچینید: تا {toPersianDigits(selfPick.perWeek)}{" "}
            سانس در هفته، روزی یکی.
            {selfPick.endsOn !== null &&
              ` پس از تأیید مربی، این برنامه تا ${formatDate(selfPick.endsOn)} هر هفته تکرار می‌شود.`}
          </p>
        )}

        {cancel.isError && <Alert variant="destructive">{errorMessage(cancel.error)}</Alert>}

        {waiting !== null && !changing ? (
          <div className="space-y-2">
            <Badge variant="warning" className="max-w-full whitespace-normal">
              در انتظار تأیید مربی
            </Badge>
            <ul aria-label="سانس‌های فرستاده" className="flex flex-wrap gap-1">
              {waiting.slots.map((slot) => (
                <li key={slotKey(slot)} className="rounded-md bg-muted px-2 py-1 text-sm">
                  {formatSlot(slot)}
                </li>
              ))}
            </ul>
            {!selfPick.periodOver && (
              <p className="text-sm text-muted-foreground">
                جایتان در این سانس‌ها تا پاسخ مربی نگه داشته می‌شود.
              </p>
            )}
            <div className="flex flex-wrap gap-2">
              {!selfPick.periodOver && selfPick.choices.length > 0 && (
                <Button
                  variant="secondary"
                  size="sm"
                  disabled={cancel.isPending}
                  onClick={() => {
                    cancel.reset();
                    setChanging(true);
                  }}
                >
                  تغییر انتخاب
                </Button>
              )}
              <Button
                variant="outline"
                size="sm"
                disabled={cancel.isPending}
                onClick={() => cancel.mutate()}
              >
                لغو درخواست
              </Button>
            </div>
          </div>
        ) : (
          !selfPick.periodOver && (
            <>
              {waiting === null && selfPick.declined && (
                <Alert variant="destructive">
                  مربی برنامه‌تان را تأیید نکرد؛ می‌توانید دوباره بچینید.
                </Alert>
              )}
              {selfPick.choices.length === 0 ? (
                // No session at all, only VIP ones, or none left before the period ends.
                <p className="text-sm text-muted-foreground">
                  فعلاً سانسی از مربی‌تان برای انتخاب نیست.
                </p>
              ) : (
                <PickGrid
                  // A new answer from the server starts the grid again from it.
                  key={waiting?.id ?? "none"}
                  selfPick={selfPick}
                  start={startingPicks(selfPick, mine)}
                  nothingNew={nothingNewIn(selfPick, mine)}
                  onSent={() => setChanging(false)}
                  onCancel={waiting !== null ? () => setChanging(false) : undefined}
                />
              )}
            </>
          )
        )}
      </CardContent>
    </Card>
  );
}

/**
 * What the grid starts with: the pick still waiting, or else the program the member has, as far as
 * the grid still offers it (a session the trainer took away, or one gone full, is left out).
 */
function startingPicks(selfPick: SelfPick, mine: MySessions): WeeklySlot[] {
  const from = selfPick.waiting?.slots ?? mine.schedule?.slots ?? [];
  const open = new Set(
    selfPick.choices.filter((choice) => !choice.full).map((choice) => slotKey(choice)),
  );
  const picks: WeeklySlot[] = [];
  for (const slot of from) {
    if (
      open.has(slotKey(slot)) &&
      picks.length < Number(selfPick.perWeek) &&
      !picks.some((pick) => pick.day === slot.day)
    ) {
      picks.push({ day: slot.day, start: slot.start, end: slot.end });
    }
  }
  return picks;
}

/**
 * The sessions that sending again would ask nothing new for: the pick that waits, or a program that
 * already runs to the period's end. A program that ends sooner (a «تمدید» never lengthens it, and the
 * trainer may save a shorter one) can be sent as it is, so it runs to the new end; `null` then.
 */
function nothingNewIn(selfPick: SelfPick, mine: MySessions): WeeklySlot[] | null {
  if (selfPick.waiting !== null) {
    return selfPick.waiting.slots;
  }
  const program = mine.schedule;
  return program !== null && selfPick.endsOn !== null && program.endsOn >= selfPick.endsOn
    ? program.slots
    : null;
}

function PickGrid({
  selfPick,
  start,
  nothingNew,
  onSent,
  onCancel,
}: {
  selfPick: SelfPick;
  start: WeeklySlot[];
  /** Picks the same as these are not sent (see {@link nothingNewIn}). */
  nothingNew: WeeklySlot[] | null;
  onSent: () => void;
  /** «انصراف» while changing a pick that waits; none on a first pick. */
  onCancel?: () => void;
}) {
  const send = useRequestMySchedule();
  const [picks, setPicks] = useState<WeeklySlot[]>(start);
  const perWeek = Number(selfPick.perWeek);

  const days = weekDays.filter((day) => selfPick.choices.some((choice) => choice.day === day));
  const rows = [
    ...new Map(
      [...selfPick.choices]
        .sort((a, b) => a.start.localeCompare(b.start) || a.end.localeCompare(b.end))
        .map((choice) => [timesKey(choice), { start: choice.start, end: choice.end }]),
    ).values(),
  ];
  const choiceAt = (day: DayOfWeek, times: string) =>
    selfPick.choices.find((choice) => choice.day === day && timesKey(choice) === times);

  const unchanged =
    nothingNew !== null &&
    picks.length === nothingNew.length &&
    picks.every((pick) => nothingNew.some((slot) => slotKey(slot) === slotKey(pick)));

  /** A tap picks, takes back, or moves that day's pick to this time; the cap stops a new day. */
  const toggle = (choice: SelfPickChoice) => {
    send.reset();
    const key = slotKey(choice);
    setPicks((current) => {
      if (current.some((pick) => slotKey(pick) === key)) {
        return current.filter((pick) => slotKey(pick) !== key);
      }
      const slot = { day: choice.day, start: choice.start, end: choice.end };
      if (current.some((pick) => pick.day === choice.day)) {
        return current.map((pick) => (pick.day === choice.day ? slot : pick));
      }
      return current.length < perWeek ? [...current, slot] : current;
    });
  };

  return (
    <div className="space-y-3">
      <div className="overflow-x-auto">
        <table className="w-full border-separate border-spacing-1 text-center">
          <thead>
            <tr>
              <th scope="col" className="text-xs font-normal text-muted-foreground">
                ساعت
              </th>
              {days.map((day) => (
                <th key={day} scope="col" className="text-xs font-semibold">
                  {dayNames[day]}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((times) => {
              const rowKey = timesKey(times);
              return (
                <tr key={rowKey}>
                  <th scope="row" className="text-xs leading-tight font-normal whitespace-nowrap">
                    {toPersianDigits(toMinutes(times.start))}
                    <br />
                    {toPersianDigits(toMinutes(times.end))}
                  </th>
                  {days.map((day) => {
                    const choice = choiceAt(day, rowKey);
                    if (choice === undefined) {
                      return <td key={day} />;
                    }
                    const on = picks.some((pick) => slotKey(pick) === slotKey(choice));
                    const dayTaken = picks.some((pick) => pick.day === day);
                    const blocked = choice.full || (!on && !dayTaken && picks.length >= perWeek);
                    return (
                      <td key={day}>
                        <button
                          type="button"
                          aria-pressed={on}
                          aria-label={`${formatSlot(choice)}${choice.full ? "، پر" : ""}`}
                          disabled={blocked || send.isPending}
                          onClick={() => toggle(choice)}
                          className={cn(
                            "flex h-9 w-full min-w-10 items-center justify-center rounded-md border text-xs transition-colors",
                            on
                              ? "border-primary bg-primary text-primary-foreground"
                              : "bg-background hover:bg-muted",
                            choice.full && "border-dashed text-muted-foreground",
                            blocked && !choice.full && "opacity-40",
                            "disabled:cursor-not-allowed",
                          )}
                        >
                          {on ? <Check className="size-4" aria-hidden /> : choice.full ? "پر" : ""}
                        </button>
                      </td>
                    );
                  })}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      <p className="text-sm" aria-live="polite">
        {toPersianDigits(picks.length)} از {toPersianDigits(perWeek)} سانس در هفته
      </p>

      {send.isError && <Alert variant="destructive">{errorMessage(send.error)}</Alert>}

      <div className="flex flex-wrap gap-2">
        <Button
          disabled={picks.length === 0 || unchanged || send.isPending}
          onClick={() => send.mutate(sortedByDay(picks), { onSuccess: onSent })}
        >
          {send.isPending ? "در حال ارسال…" : "ارسال برای مربی"}
        </Button>
        {onCancel !== undefined && (
          <Button variant="outline" disabled={send.isPending} onClick={onCancel}>
            انصراف
          </Button>
        )}
      </div>
    </div>
  );
}

/** The picks in the week's order, as the trainer reads them. */
function sortedByDay(picks: WeeklySlot[]): WeeklySlot[] {
  return [...picks].sort((a, b) => weekDays.indexOf(a.day) - weekDays.indexOf(b.day));
}
