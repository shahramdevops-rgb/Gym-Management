import { useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { toPersianDigits } from "@/lib/format";

import { periodState } from "../coaching/period";
import { ConfirmDialog } from "../components/ConfirmDialog";
import { useSetSelfPick, type StudentSchedule } from "./api";
import { ScheduleRequestAnswer } from "./ScheduleRequestAnswer";

/** The sessions a week a student may pick, as the API takes them (BUSINESS_RULES.md §15). */
const perWeekChoices = [1, 2, 3, 4, 5, 6, 7];
const perWeekDefault = 3;

/**
 * «برنامه‌چینی شاگرد» on the student's «برنامهٔ ثابت» (BUSINESS_RULES.md §15 *The student picks their
 * sessions*, roadmap 15.6d): the trainer lets this student pick up to n of their weekly sessions a
 * week, one a day, changes n, or takes it back (which closes a pick still waiting). It needs a
 * coaching period, since the program a pick makes ends on its last day. The pick waiting comes
 * under it, with «تأیید» / «رد».
 */
export function StudentSelfPickCard({ student }: { student: StudentSchedule }) {
  const set = useSetSelfPick(student.memberId);
  const [choosing, setChoosing] = useState(false);
  const allowed = student.selfPickPerWeek === null ? null : Number(student.selfPickPerWeek);
  const [perWeek, setPerWeek] = useState(allowed ?? perWeekDefault);
  const state = periodState(student.periodEndsOn, student.today);
  const request = student.scheduleRequest;

  const open = () => {
    set.reset();
    setPerWeek(allowed ?? perWeekDefault);
    setChoosing(true);
  };

  return (
    <Card accent={false} className="gap-3 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          برنامه‌چینی شاگرد
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        {state.kind === "unset" ? (
          <p className="text-sm text-muted-foreground">
            برای این کار اول دورهٔ مربی‌گری را مشخص کنید.
          </p>
        ) : (
          <>
            <p className="text-sm text-muted-foreground">
              {allowed === null
                ? `اگر بخواهید، ${student.fullName} سانس‌هایش را خودش از سانس‌های شما می‌چیند و برای تأیید شما می‌فرستد.`
                : `${student.fullName} می‌تواند تا ${toPersianDigits(allowed)} سانس در هفته، روزی یکی، را خودش بچیند؛ برنامه‌اش پس از تأیید شما ذخیره می‌شود.`}
            </p>
            {set.isError && <Alert variant="destructive">{errorMessage(set.error)}</Alert>}

            {choosing ? (
              <div className="space-y-3">
                <div className="space-y-1">
                  <p className="text-sm font-semibold">حداکثر سانس در هفته</p>
                  <div role="group" aria-label="حداکثر سانس در هفته" className="flex gap-1">
                    {perWeekChoices.map((count) => (
                      <Button
                        key={count}
                        size="sm"
                        variant={perWeek === count ? "default" : "outline"}
                        aria-pressed={perWeek === count}
                        disabled={set.isPending}
                        className="min-w-9 flex-1"
                        onClick={() => setPerWeek(count)}
                      >
                        {toPersianDigits(count)}
                      </Button>
                    ))}
                  </div>
                </div>
                <div className="flex gap-2">
                  <Button
                    className="flex-1"
                    disabled={set.isPending}
                    onClick={() => set.mutate(perWeek, { onSuccess: () => setChoosing(false) })}
                  >
                    {set.isPending ? "در حال ثبت…" : "ذخیره"}
                  </Button>
                  <Button
                    variant="outline"
                    disabled={set.isPending}
                    onClick={() => setChoosing(false)}
                  >
                    انصراف
                  </Button>
                </div>
              </div>
            ) : allowed === null ? (
              <Button variant="secondary" className="w-full" onClick={open}>
                اجازه دادن
              </Button>
            ) : (
              <div className="flex gap-2">
                <Button variant="secondary" className="flex-1" onClick={open}>
                  تغییر تعداد
                </Button>
                {request !== null ? (
                  <ConfirmDialog
                    label="برداشتن اجازه"
                    question={`${student.fullName} دیگر برنامه‌اش را خودش نمی‌چیند و برنامه‌ای که فرستاده و منتظر تأیید است بسته می‌شود. ادامه می‌دهید؟`}
                    pending={set.isPending}
                    onConfirm={(close) => set.mutate(null, { onSettled: close })}
                  />
                ) : (
                  <Button
                    variant="outline"
                    disabled={set.isPending}
                    onClick={() => {
                      set.reset();
                      set.mutate(null);
                    }}
                  >
                    برداشتن اجازه
                  </Button>
                )}
              </div>
            )}
          </>
        )}

        {request !== null && (
          <div className="space-y-2 border-t pt-3">
            <p className="text-sm font-semibold">برنامهٔ چیده‌شده، در انتظار تأیید شما</p>
            {state.kind === "over" && (
              <p className="text-sm text-muted-foreground">
                دورهٔ مربی‌گری تمام شده است؛ برای تأیید، اول دوره را تمدید کنید.
              </p>
            )}
            <ScheduleRequestAnswer request={request} canAccept={state.kind !== "over"} />
          </div>
        )}
      </CardContent>
    </Card>
  );
}
