import { ArrowRight, Users } from "lucide-react";
import { Link, Navigate } from "react-router";

import { EmptyState, LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { errorMessage } from "@/lib/errors";

import { useSiteMe } from "../auth/api";
import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { useMyTrainer, useRequestTrainer, useTrainerChoices } from "./api";
import { PickTrainer } from "./PickTrainer";
import { TrainerPhoto } from "./TrainerPhoto";

/**
 * The trainers a member can pick (BUSINESS_RULES.md §15 *A member and their trainer*, roadmap
 * 15.4b), each with their photo and title (14.1); a tap on either opens the trainer's own page.
 * Picking works from here too (`PickTrainer`). A trainer who is also a member is sent home: a
 * trainer picks no trainer (15.7r).
 */
export function TrainersPage() {
  const me = useSiteMe();
  const trainers = useTrainerChoices();
  const myTrainer = useMyTrainer();
  const request = useRequestTrainer();

  // Only an active member picks a trainer, and never a trainer (15.7r); anyone else reached this
  // address by typing it.
  if (me.data !== undefined && (me.data.member?.isActive !== true || me.data.trainer !== null)) {
    return <Navigate to={sitePaths.home} replace />;
  }

  const current = myTrainer.data?.trainer ?? null;
  const failure = trainers.error ?? myTrainer.error;

  return (
    <SiteFrame>
      <div className="flex items-center gap-2">
        <Button asChild variant="ghost" size="sm">
          <Link to={sitePaths.home} aria-label="بازگشت">
            <ArrowRight aria-hidden />
          </Link>
        </Button>
        <h1 className="text-xl font-bold">انتخاب مربی</h1>
      </div>

      {current !== null && (
        <p className="text-sm text-muted-foreground">
          تا پذیرفتن مربی تازه، {current.fullName} مربی شما می‌ماند.
        </p>
      )}

      {request.isError && <Alert variant="destructive">{errorMessage(request.error)}</Alert>}

      {trainers.data === undefined || myTrainer.data === undefined ? (
        failure !== null ? (
          <Alert variant="destructive">{errorMessage(failure)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : trainers.data.length === 0 ? (
        <EmptyState icon={Users}>فعلاً مربی‌ای برای انتخاب نیست.</EmptyState>
      ) : (
        <ul aria-label="مربیان" className="space-y-3">
          {trainers.data.map((trainer) => (
            <li
              key={trainer.trainerId}
              className="flex gap-3 rounded-xl border bg-card p-3 shadow-raised"
            >
              <Link
                to={sitePaths.trainer(trainer.trainerId)}
                aria-hidden
                tabIndex={-1}
                className="shrink-0"
              >
                <TrainerPhoto photoId={trainer.photoId} />
              </Link>
              <div className="flex min-w-0 flex-1 flex-col gap-1">
                <Link
                  to={sitePaths.trainer(trainer.trainerId)}
                  className="font-semibold underline decoration-muted-foreground/40 underline-offset-4 hover:decoration-current"
                >
                  {trainer.fullName}
                </Link>
                {trainer.title !== null && (
                  <p className="text-sm text-muted-foreground">{trainer.title}</p>
                )}
                <div className="mt-auto flex justify-end pt-1">
                  <PickTrainer
                    trainerId={trainer.trainerId}
                    myTrainer={myTrainer.data}
                    request={request}
                  />
                </div>
              </div>
            </li>
          ))}
        </ul>
      )}
    </SiteFrame>
  );
}
