import { useState } from "react";
import { Link } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { errorMessage } from "@/lib/errors";
import { gymToday, toPersianDigits } from "@/lib/format";

import { MonthNavigator } from "../attendance/AttendanceMonth";
import { monthOf } from "../attendance/labels";
import { sitePaths } from "../paths";
import { useTopStudents, type TopStudent } from "./api";
import { formatPercent, minSessions, placeLabel } from "./topPlaces";

/**
 * «برترهای ماه» in «شاگردان من» (BUSINESS_RULES.md §15 *The month's top students*, roadmap 15.7t):
 * the trainer's top three of a Jalali month by the share of sessions they came to on time, opening on
 * this month, «تا امروز», and back month by month. A month over reads as its students were told it.
 * Two equal students share a place, so more than three may show. A name opens the profile only for
 * someone still the trainer's student.
 */
export function TopStudentsPanel() {
  const thisMonth = monthOf(gymToday());
  const [month, setMonth] = useState(thisMonth);
  const top = useTopStudents(month.year, month.month);

  return (
    <div className="space-y-3">
      <MonthNavigator month={month} thisMonth={thisMonth} onChange={setMonth} />

      {top.data === undefined ? (
        top.isError ? (
          <Alert variant="destructive">{errorMessage(top.error)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : (
        <>
          {!top.data.isOver && (
            <p className="text-sm text-muted-foreground">
              تا امروز؛ تا پایان ماه ممکن است عوض شود.
            </p>
          )}
          {top.data.isOver && top.data.announced && (
            <p className="text-sm text-muted-foreground">به شاگردان اعلام شد.</p>
          )}
          {top.data.students.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              {top.data.isOver
                ? `در این ماه شاگردی ${toPersianDigits(minSessions)} سانس یا بیشتر نداشت.`
                : `هنوز شاگردی در این ماه ${toPersianDigits(minSessions)} سانس نداشته است.`}
            </p>
          ) : (
            <ul aria-label="برترهای ماه" className="divide-y">
              {top.data.students.map((student) => (
                <TopRow key={student.memberId} student={student} />
              ))}
            </ul>
          )}
          <p className="text-xs text-muted-foreground">
            رتبه با درصد سانس‌هایی است که شاگرد به‌موقع یا زودتر آمده؛ با دست‌کم{" "}
            {toPersianDigits(minSessions)} سانس در ماه.
          </p>
        </>
      )}
    </div>
  );
}

function TopRow({ student }: { student: TopStudent }) {
  return (
    <li className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
      <div className="min-w-0 flex-1 space-y-1">
        <p className="flex flex-wrap items-center gap-2 font-semibold">
          <Badge variant={Number(student.place) === 1 ? "warning" : "secondary"}>
            {placeLabel(student.place)}
          </Badge>
          {student.isStudent ? (
            <Link
              to={sitePaths.studentProfile(student.memberId)}
              className="underline decoration-muted-foreground/40 underline-offset-4 transition-colors hover:decoration-current focus-visible:rounded-sm focus-visible:ring-[3px] focus-visible:ring-ring/30 focus-visible:outline-none"
            >
              {student.fullName}
            </Link>
          ) : (
            student.fullName
          )}
        </p>
        <p className="text-sm text-muted-foreground">
          {toPersianDigits(Number(student.onTime))} از {toPersianDigits(Number(student.sessions))}{" "}
          سانس به‌موقع
        </p>
      </div>
      <p
        className="shrink-0 text-xl font-bold"
        aria-label={`${formatPercent(student.percent)} به‌موقع`}
      >
        {formatPercent(student.percent)}
      </p>
    </li>
  );
}
