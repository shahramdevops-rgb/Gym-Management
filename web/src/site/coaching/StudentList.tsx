import { ArchiveRestore, ArchiveX, ArrowRight, Trophy } from "lucide-react";
import { useState, type ReactNode } from "react";
import { Link, Navigate } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { errorMessage } from "@/lib/errors";
import { formatDate, gymToday, toPersianDigits } from "@/lib/format";

import { useSiteMe } from "../auth/api";
import { Person } from "../components/Person";
import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { useBringStudentBack, useMoveStudentToPast, useStudents, type Students } from "./api";
import { periodMark, periodState, soonDaysOf, studentsOf, type StudentPart } from "./period";
import { matchesStudent } from "./studentSearch";
import { TopStudentsPanel } from "./TopStudentsPanel";

type Student = Students["students"][number];

const titles: Record<StudentPart, string> = {
  active: "شاگردان من",
  inactive: "شاگردان غیرفعال",
  past: "شاگردان قبلی",
};

const emptyTexts: Record<Exclude<StudentPart, "active">, string> = {
  inactive: "شاگرد غیرفعالی ندارید.",
  past: "شاگرد قبلی ندارید.",
};

/**
 * A page of the trainer's students: «شاگردان من», the active ones, or «شاگردان غیرفعال», those
 * whose coaching period is over and was not renewed (BUSINESS_RULES.md §15 *The student's profile
 * and every visit in the month*, 15.7p, in place of 15.7l's closed part). The title counts them, as
 * the home's cards do. Each member's name opens their profile (15.7p) and the phone the dialler;
 * «حضور» the student's attendance (15.7) and «برنامه» their «برنامهٔ ثابت», the fixed weekly
 * sessions (15.6b; the button's short name, the developer's, 1405/08/20). A search box finds a
 * student of this page by name or phone (15.7d). «پایان مربی‌گری» is at the foot of «برنامهٔ ثابت»
 * (15.7g). A student whose coaching period needs the trainer is marked: ending within
 * the SMS settings' days for the period's last days (15.7n), or over (15.7h). Since 15.7s a third
 * page, «شاگردان قبلی»: «به قبلی‌ها» under an inactive student's name moves them there, the ones the
 * trainer feels will not renew, and «بازگرداندن» takes one back (§15 *Past students*); neither asks
 * first, since each undoes the other. Since 15.7t «شاگردان من» has the filter «برترهای ماه» beside
 * the search box: pressed, the month's top three take the list's place (`TopStudentsPanel`, §15 *The
 * month's top students*); pressed again, the list comes back. Since 15.7u an active student with no
 * «برنامهٔ ثابت» is marked «بدون سانس».
 */
export function StudentListPage({ part }: { part: StudentPart }) {
  const me = useSiteMe();
  const students = useStudents();
  const [query, setQuery] = useState("");
  const [showTop, setShowTop] = useState(false);

  if (me.data !== undefined && me.data.trainer === null) {
    return <Navigate to={sitePaths.home} replace />;
  }

  const list = students.data?.students;
  const soonDays = students.data === undefined ? 0 : soonDaysOf(students.data);
  const today = gymToday();
  const shown = list === undefined ? undefined : studentsOf(list, part, today);
  const found = shown?.filter((student) => matchesStudent(student, query)) ?? [];

  return (
    <SiteFrame>
      <div className="flex items-center gap-2">
        <Button asChild variant="ghost" size="sm">
          <Link to={sitePaths.home} aria-label="بازگشت">
            <ArrowRight aria-hidden />
          </Link>
        </Button>
        <h1 className="text-xl font-bold">
          {titles[part]}
          {shown === undefined ? "" : ` (${toPersianDigits(shown.length)})`}
        </h1>
      </div>

      {list === undefined || shown === undefined ? (
        students.isError ? (
          <Alert variant="destructive">{errorMessage(students.error)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : (
        <Card accent={false} className="shadow-raised">
          <CardContent className="space-y-3">
            {shown.length === 0 ? (
              <p className="text-sm text-muted-foreground">
                {part !== "active"
                  ? emptyTexts[part]
                  : list.length === 0
                    ? "هنوز شاگردی ندارید."
                    : "شاگرد فعالی ندارید."}
              </p>
            ) : (
              <>
                <div className="flex items-center gap-2">
                  {!showTop && (
                    <div className="min-w-0 flex-1">
                      <Input
                        type="search"
                        aria-label="جست‌وجوی شاگرد"
                        placeholder="نام یا شماره"
                        value={query}
                        onChange={(event) => setQuery(event.target.value)}
                      />
                    </div>
                  )}
                  {part === "active" && (
                    <Button
                      type="button"
                      variant={showTop ? "default" : "outline"}
                      size="sm"
                      aria-pressed={showTop}
                      className="ms-auto shrink-0"
                      onClick={() => setShowTop(!showTop)}
                    >
                      <Trophy aria-hidden />
                      برترهای ماه
                    </Button>
                  )}
                </div>
                {showTop ? (
                  <TopStudentsPanel />
                ) : found.length === 0 ? (
                  <p className="text-sm text-muted-foreground">
                    شاگردی با این نام یا شماره پیدا نشد.
                  </p>
                ) : (
                  <StudentRows
                    part={part}
                    label={titles[part]}
                    students={found}
                    today={today}
                    soonDays={soonDays}
                  />
                )}
              </>
            )}
          </CardContent>
        </Card>
      )}
    </SiteFrame>
  );
}

function StudentRows({
  part,
  label,
  students,
  today,
  soonDays,
}: {
  part: StudentPart;
  label: string;
  students: Student[];
  today: string;
  soonDays: number;
}) {
  return (
    <ul aria-label={label} className="divide-y">
      {students.map((student) => (
        // The buttons stay on the student's line whatever its length (the developer, 1405/08/20):
        // the name and its marks wrap in their own column instead.
        <li
          key={student.memberId}
          className="flex items-center justify-between gap-2 py-3 first:pt-0 last:pb-0"
        >
          <div className="min-w-0 flex-1">
            <Person
              fullName={student.fullName}
              phoneNumber={student.phoneNumber}
              detail={
                <StudentDetail part={part} student={student} today={today} soonDays={soonDays} />
              }
              inactive={!student.isActive}
              to={sitePaths.studentProfile(student.memberId)}
            />
            {part === "inactive" && <MoveToPast student={student} />}
            {part === "past" && <BringBack student={student} />}
          </div>
          <div className="flex shrink-0 gap-2">
            <Button asChild variant="secondary" size="sm">
              <Link
                to={sitePaths.studentAttendance(student.memberId)}
                aria-label={`حضور ${student.fullName}`}
              >
                حضور
              </Link>
            </Button>
            <Button asChild variant="secondary" size="sm">
              <Link
                to={sitePaths.student(student.memberId)}
                aria-label={`برنامهٔ ثابت ${student.fullName}`}
              >
                برنامه
              </Link>
            </Button>
          </div>
        </li>
      ))}
    </ul>
  );
}

/**
 * «به قبلی‌ها» (15.7s): under the name rather than beside «حضور» and «برنامه», so the row's buttons
 * keep their room on a phone. The student leaves this page at once; a refusal shows under the name.
 */
function MoveToPast({ student }: { student: Student }) {
  const move = useMoveStudentToPast();

  return (
    <PartAction
      label="به قبلی‌ها"
      ariaLabel={`انتقال ${student.fullName} به شاگردان قبلی`}
      icon={<ArchiveX aria-hidden />}
      pending={move.isPending}
      error={move.isError ? errorMessage(move.error) : null}
      onClick={() => move.mutate(student.memberId)}
    />
  );
}

/** «بازگرداندن» (15.7s): back among «شاگردان غیرفعال». */
function BringBack({ student }: { student: Student }) {
  const back = useBringStudentBack();

  return (
    <PartAction
      label="بازگرداندن"
      ariaLabel={`بازگرداندن ${student.fullName} به شاگردان غیرفعال`}
      icon={<ArchiveRestore aria-hidden />}
      pending={back.isPending}
      error={back.isError ? errorMessage(back.error) : null}
      onClick={() => back.mutate(student.memberId)}
    />
  );
}

function PartAction({
  label,
  ariaLabel,
  icon,
  pending,
  error,
  onClick,
}: {
  label: string;
  ariaLabel: string;
  icon: ReactNode;
  pending: boolean;
  error: string | null;
  onClick: () => void;
}) {
  return (
    <div className="mt-2 space-y-1">
      <Button
        type="button"
        variant="outline"
        size="sm"
        aria-label={ariaLabel}
        disabled={pending}
        onClick={onClick}
      >
        {icon}
        {label}
      </Button>
      {error !== null && <p className="text-sm text-destructive">{error}</p>}
    </div>
  );
}

/**
 * Whether the student has no «برنامهٔ ثابت» now, by the rule their own page uses: none was ever made,
 * or the last one is over (BUSINESS_RULES.md §15 *«بدون سانس»*, 15.7u).
 */
function hasNoSessions(student: Student, today: string): boolean {
  return student.scheduleEndsOn === null || student.scheduleEndsOn < today;
}

/**
 * «از ۱ آبان», the coaching period's mark when the trainer has something to do about it, and
 * «بدون سانس». Only the active students get the last one: the others' period is over, which takes
 * no program until «تمدید», so it would be on every row. A period not given yet has no mark here since
 * 15.7u (the developer, 1405/10/06, in place of «دوره را مشخص کنید»): the trainer's home names those
 * students, and their «برنامهٔ ثابت» asks for the days.
 */
function StudentDetail({
  part,
  student,
  today,
  soonDays,
}: {
  part: StudentPart;
  student: Student;
  today: string;
  soonDays: number;
}) {
  const period = periodState(student.periodEndsOn, today);
  const mark = period.kind === "unset" ? null : periodMark(period, soonDays);
  const noSessions = part === "active" && hasNoSessions(student, today);

  return (
    <span className="inline-flex flex-wrap items-center gap-2">
      از {formatDate(student.since)}
      {mark !== null && <Badge variant="warning">{mark}</Badge>}
      {noSessions && <Badge variant="destructive">بدون سانس</Badge>}
    </span>
  );
}
