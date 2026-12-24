import { ArrowRight } from "lucide-react";
import type { ReactNode } from "react";
import { Link, Navigate, useParams } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { toPersianDigits } from "@/lib/format";

import { useSiteMe } from "../auth/api";
import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { dayNames, formatSessionTimes } from "../timetable/labels";
import { useMyTrainer, useRequestTrainer, useTrainerCard } from "./api";
import { PickTrainer } from "./PickTrainer";
import { trainerPhotoUrl } from "./trainerCard";

/**
 * A trainer's own page (BUSINESS_RULES.md §15 *A trainer's card*, roadmap 14.1), opened from the list
 * and from «مربی من»: the photo whole, never cut, what the Owner wrote about them, the days and hours
 * of their weekly pattern, how many active students they have, and «انتخاب این مربی». What is empty
 * is not shown, nor a count of zero. As the list, not for a member who is a trainer (15.7r).
 */
export function TrainerPage() {
  const { trainerId = "" } = useParams();
  const me = useSiteMe();
  const card = useTrainerCard(trainerId);
  const myTrainer = useMyTrainer();
  const request = useRequestTrainer();

  if (me.data !== undefined && (me.data.member?.isActive !== true || me.data.trainer !== null)) {
    return <Navigate to={sitePaths.home} replace />;
  }

  const failure = card.error ?? myTrainer.error;
  const trainer = card.data;

  return (
    <SiteFrame>
      <div className="flex items-center gap-2">
        <Button asChild variant="ghost" size="sm">
          <Link to={sitePaths.trainers} aria-label="بازگشت">
            <ArrowRight aria-hidden />
          </Link>
        </Button>
        <h1 className="text-xl font-bold">{trainer?.fullName ?? "مربی"}</h1>
      </div>

      {request.isError && <Alert variant="destructive">{errorMessage(request.error)}</Alert>}

      {trainer === undefined || myTrainer.data === undefined ? (
        failure !== null ? (
          <Alert variant="destructive">{errorMessage(failure)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : (
        <Card accent={false} className="gap-4 overflow-hidden pt-0 shadow-raised">
          {trainer.photo !== null && (
            <img
              src={trainerPhotoUrl(trainer.photo.id, "large")}
              alt={`عکس ${trainer.fullName}`}
              width={Number(trainer.photo.width)}
              height={Number(trainer.photo.height)}
              className="h-auto max-h-[70vh] w-full bg-muted object-contain"
            />
          )}
          <CardContent className={trainer.photo === null ? "space-y-5 pt-6" : "space-y-5"}>
            {trainer.title !== null && <p className="text-lg font-semibold">{trainer.title}</p>}

            <dl className="space-y-4">
              {trainer.specialty !== null && (
                <Row label="تخصص">
                  <p className="whitespace-pre-line">{trainer.specialty}</p>
                </Row>
              )}
              {trainer.experienceYears !== null && (
                <Row label="سابقه">{toPersianDigits(trainer.experienceYears)} سال</Row>
              )}
              {trainer.certificates !== null && (
                <Row label="مدرک‌ها">
                  <p className="whitespace-pre-line">{trainer.certificates}</p>
                </Row>
              )}
              {trainer.hours.length > 0 && (
                <Row label="حضور در باشگاه">
                  <ul className="space-y-1">
                    {trainer.hours.map((day) => (
                      <li key={day.day} className="grid grid-cols-[5rem_1fr] gap-2">
                        <span>{dayNames[day.day]}</span>
                        <span>{day.stretches.map(formatSessionTimes).join(" و ")}</span>
                      </li>
                    ))}
                  </ul>
                </Row>
              )}
              {Number(trainer.activeStudents) > 0 && (
                <Row label="شاگرد فعال">{toPersianDigits(trainer.activeStudents)} نفر</Row>
              )}
            </dl>

            <PickTrainer
              trainerId={trainer.trainerId}
              myTrainer={myTrainer.data}
              request={request}
              className="h-11 w-full text-base"
            />
          </CardContent>
        </Card>
      )}
    </SiteFrame>
  );
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="space-y-1">
      <dt className="text-sm text-muted-foreground">{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}
