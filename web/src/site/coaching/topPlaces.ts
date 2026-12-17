import { toPersianDigits } from "@/lib/format";

import { formatMonth } from "../attendance/labels";
import type { MyTopPlace } from "./api";

/**
 * The fewest sessions in a month for a student to be ranked in «برترهای ماه» (BUSINESS_RULES.md §15
 * *The month's top students*, decided by the developer, 1405/09/25): the server's
 * `TopStudents.MinSessions`, repeated here only to say it on the page.
 */
export const minSessions = 8;

const placeNames: Record<number, string> = { 1: "اول", 2: "دوم", 3: "سوم" };

/**
 * «نفر اول», «نفر دوم», «نفر سوم». The API's whole numbers may come typed as text too (its JSON
 * reads numbers from strings), so each is taken through `Number`.
 */
export function placeLabel(place: number | string): string {
  const value = Number(place);

  return `نفر ${placeNames[value] ?? toPersianDigits(value)}`;
}

/** «۹۲٪»: whole percents, as the server rounds them (down). */
export function formatPercent(percent: number | string): string {
  return `${toPersianDigits(Number(percent))}٪`;
}

/** «تبریک! در آذر ۱۴۰۵ نفر اول شاگردان رضا محمدی بودید؛ ۹۲٪ سانس‌ها را به‌موقع آمدید.» */
export function topPlaceSentence(item: MyTopPlace): string {
  const month = formatMonth({ year: Number(item.year), month: Number(item.month) });

  return `تبریک! در ${month} ${placeLabel(item.place)} شاگردان ${item.trainerName} بودید؛ ${formatPercent(item.percent)} سانس‌ها را به‌موقع آمدید.`;
}
