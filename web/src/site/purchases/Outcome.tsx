import { CircleCheck } from "lucide-react";
import type { ReactNode } from "react";
import { Link } from "react-router";

import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { formatDate } from "@/lib/format";

import { sitePaths } from "../paths";
import { planLabel } from "../records/labels";

/** What became of a purchase: a picture, one line and what to do about it. */
export function Outcome({
  icon,
  title,
  children,
}: {
  icon: ReactNode;
  title: string;
  children: ReactNode;
}) {
  return (
    <div role="status" className="space-y-3 text-center [&_svg]:mx-auto [&_svg]:size-14">
      {icon}
      <h2 className="text-lg font-bold">{title}</h2>
      <p className="leading-7 text-muted-foreground">{children}</p>
    </div>
  );
}

/**
 * «پلن شما ثبت شد», with the plan's days: at the end of a purchase at the bank (§17) and of one from the
 * wallet (§18), which differ only in the rows of the money, given as children.
 */
export function PlanBought({
  plan,
  children,
}: {
  plan: {
    sessionCount: number | string;
    durationDays: number | string;
    startDate: string | null;
    endDate: string | null;
  };
  children: ReactNode;
}) {
  return (
    <>
      <Outcome icon={<CircleCheck aria-hidden className="text-success" />} title="پلن شما ثبت شد">
        {planLabel({
          totalSessions: plan.sessionCount,
          durationDays: plan.durationDays,
          isSingleSession: false,
        })}
      </Outcome>
      <Card accent={false} className="shadow-raised">
        <CardContent>
          <dl className="divide-y text-sm">
            <OutcomeRow term="شروع">{formatDate(plan.startDate)}</OutcomeRow>
            <OutcomeRow term="پایان">{formatDate(plan.endDate)}</OutcomeRow>
            {children}
          </dl>
        </CardContent>
      </Card>
      <HomeButton />
    </>
  );
}

export function OutcomeRow({ term, children }: { term: string; children: ReactNode }) {
  return (
    <div className="flex items-baseline justify-between gap-3 py-2 first:pt-0 last:pb-0">
      <dt className="text-muted-foreground">{term}</dt>
      <dd className="font-medium">{children}</dd>
    </div>
  );
}

export function HomeButton({ quiet = false }: { quiet?: boolean }) {
  return (
    <Button asChild variant={quiet ? "ghost" : "default"} className="w-full">
      <Link to={sitePaths.home}>صفحهٔ اول</Link>
    </Button>
  );
}
