import { gymTimeZone, toPersianDigits } from "@/lib/format";

import type { LastEntry } from "./api";

/** «جدید» on the settings menu item and the card, one week after the release (`NewBadge`). */
export const lastEntryNewUntil = "2026-12-22";

/** The days in the order the form lists them: the Persian week, Saturday first. */
export const weekdays = [
  "saturday",
  "sunday",
  "monday",
  "tuesday",
  "wednesday",
  "thursday",
  "friday",
] as const;

export type Weekday = (typeof weekdays)[number];

export const weekdayLabels: Record<Weekday, string> = {
  saturday: "شنبه",
  sunday: "یکشنبه",
  monday: "دوشنبه",
  tuesday: "سه‌شنبه",
  wednesday: "چهارشنبه",
  thursday: "پنجشنبه",
  friday: "جمعه",
};

/** The hour boxes offer 12 to 22 (decided by the developer, 1405/09/23), as `LastEntrySchedule`. */
export const lastEntryHours: readonly string[] = Array.from({ length: 11 }, (_, index) =>
  String(12 + index).padStart(2, "0"),
);

/** Minutes in steps of five: 00, 05 … 55. */
export const lastEntryMinutes: readonly string[] = Array.from({ length: 12 }, (_, index) =>
  String(index * 5).padStart(2, "0"),
);

const gymClockParts = new Intl.DateTimeFormat("en-US", {
  timeZone: gymTimeZone,
  weekday: "long",
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
});

/**
 * The gym's wall clock at `moment`: the day of the week and «HH:mm», in the gym's time zone, the
 * same reading the API's `IGymCalendar.Now()` makes, whatever zone the desk's computer is set to.
 */
export function gymClock(moment: Date): { weekday: Weekday; time: string } {
  const parts = gymClockParts.formatToParts(moment);
  const part = (type: string) => parts.find((piece) => piece.type === type)?.value ?? "";

  return {
    weekday: part("weekday").toLowerCase() as Weekday,
    time: `${part("hour")}:${part("minute")}`,
  };
}

/** «21:00» from the API's «21:00:00»: the form and the screen show hours and minutes only. */
export function hourAndMinute(time: string): string {
  return time.slice(0, 5);
}

/**
 * Today's last entry once it has passed, or `null` while people may still come in (BUSINESS_RULES.md
 * §7 *Last entry*). The minute itself is still open: with «21:00», 21:00 lets people in and 21:01
 * does not, exactly as the API decides. The API refuses either way; this only tells the desk first.
 */
export function entryClosedSince(
  lastEntry: LastEntry,
  moment: Date,
): { weekday: Weekday; time: string } | null {
  const now = gymClock(moment);
  const today = lastEntry[now.weekday];
  if (today === null) {
    return null;
  }

  const last = hourAndMinute(today);
  // «HH:mm» on a 24-hour clock compares correctly as text.
  return now.time > last ? { weekday: now.weekday, time: last } : null;
}

/** «۲۱:۰۰»: a time as the screen shows it. */
export function formatLastEntry(time: string): string {
  return toPersianDigits(hourAndMinute(time));
}
