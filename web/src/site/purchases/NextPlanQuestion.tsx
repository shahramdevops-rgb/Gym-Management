import { useState, type ReactNode } from "react";
import { Link } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatDate, toPersianDigits } from "@/lib/format";

import { sitePaths } from "../paths";
import { useMyPlan, type MyPlan, type SitePlan } from "../records/api";
import { planLabel } from "../records/labels";

/**
 * Before a member with a plan waiting to start buys another (BUSINESS_RULES.md §17 *In the app*): what
 * they have, that a plan in the line starts only after the one before it, and whether they want the
 * next one too. Everyone else goes straight to the buying page behind it.
 */
export function AskAboutTheNextPlan({
  isAnswered,
  children,
}: {
  /** They said yes a moment ago, and are back on the same purchase. */
  isAnswered: boolean;
  children: ReactNode;
}) {
  const plan = useMyPlan();

  if (isAnswered) {
    return children;
  }

  // Never from the copy the home page left behind: a plan bought a moment ago is not in it, and the
  // question is asked only once.
  if (plan.data === undefined || !plan.isFetchedAfterMount) {
    return plan.isError ? (
      <Alert variant="destructive">{errorMessage(plan.error)}</Alert>
    ) : (
      <LoadingState />
    );
  }

  return <Question plan={plan.data}>{children}</Question>;
}

/**
 * Asked once, as the page opens: the plans are read again whenever the page is seen again, as after the
 * bank, and a question then would take away the page that is waiting for the bank's answer.
 */
function Question({ plan, children }: { plan: MyPlan; children: ReactNode }) {
  const [isAsking, setIsAsking] = useState(() => plansInLine(plan).length > 0);

  if (!isAsking) {
    return children;
  }

  const open = openPlan(plan);
  const line = plansInLine(plan);

  return (
    <>
      <Card accent={false} className="gap-4 shadow-raised">
        <CardHeader>
          <CardTitle role="heading" aria-level={2}>
            {line.length === 1 ? "یک پلن" : `${toPersianDigits(line.length)} پلن`} در صف دارید
          </CardTitle>
        </CardHeader>
        <CardContent className="space-y-4">
          <ul aria-label="پلن‌های شما" className="divide-y rounded-lg border">
            {open !== null && (
              <PlanRow term="پلن باز" plan={open}>
                {`${toPersianDigits(open.remainingSessions)} جلسه مانده، ${open.status === "Frozen" ? "فریز است" : `تا ${formatDate(open.endDate)}`}`}
              </PlanRow>
            )}
            {line.map((waiting) => (
              <PlanRow key={waiting.id} term="در صف" plan={waiting}>
                {open === null && waiting === line[0]
                  ? `از ${formatDate(waiting.startDate)} شروع می‌شود`
                  : "بعد از تمام شدن پلن قبلی شروع می‌شود"}
              </PlanRow>
            ))}
          </ul>
          <p className="text-sm leading-7 text-muted-foreground">
            پلنی که در صف است تا قبلی تمام نشود شروع نمی‌شود و تا آن روز مهلتی از آن کم نمی‌شود.
          </p>
          <p className="font-medium">می‌خواهید پلن بعدی را هم بخرید؟</p>
        </CardContent>
      </Card>

      <Button className="h-12 w-full text-base max-lg:h-12" onClick={() => setIsAsking(false)}>
        ادامه
      </Button>
      <Button asChild variant="ghost" className="w-full">
        <Link to={sitePaths.home}>نه، صفحهٔ اول</Link>
      </Button>
    </>
  );
}

function PlanRow({ term, plan, children }: { term: string; plan: SitePlan; children: string }) {
  return (
    <li className="flex items-start justify-between gap-3 p-3">
      <span className="shrink-0 text-sm text-muted-foreground">{term}</span>
      <span className="min-w-0 space-y-0.5 text-end">
        <span className="block font-medium">{planLabel(plan)}</span>
        <span className="block text-sm text-muted-foreground">{children}</span>
      </span>
    </li>
  );
}

/** The plan they are coming to the gym with, if any. */
function openPlan({ current }: MyPlan): SitePlan | null {
  return current !== null &&
    !current.isSingleSession &&
    (current.status === "Active" || current.status === "Frozen")
    ? current
    : null;
}

/** Bought and not started, the soonest first: with no plan running, the first of them is `current`. */
function plansInLine({ current, waiting }: MyPlan): SitePlan[] {
  return current?.status === "Upcoming" ? [current, ...waiting] : waiting;
}
