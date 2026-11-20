import { Gift } from "lucide-react";
import { Link } from "react-router";

import { paths } from "@/app/paths";
import { SubscriptionStatusBadge } from "@/features/subscriptions/components/SubscriptionStatusBadge";
import { formatDate, formatNumber, formatPhone, formatSessionsUsed } from "@/lib/format";

import type { FreePlans } from "../api";
import { Initial } from "./Initial";
import { ListFrame } from "./ListFrame";

/**
 * «پلن‌های رایگان» under the range's summary (BUSINESS_RULES.md §12 *Free plans*, task 6.5.39): the
 * free plans the Owner gave in the range, newest first, each with whose it is, its sessions, its
 * last day and status, and why it was given. Every other figure of the page leaves them out, so
 * the list is there even when empty, for the Owner to know where to look.
 */
export function FreePlansList({ data }: { data: FreePlans }) {
  return (
    <ListFrame
      headingId="free-plans"
      title="پلن‌های رایگان"
      icon={Gift}
      tone="pink"
      count={`${formatNumber(data.plans.length)} پلن`}
      rule="پلن‌هایی که مالک در این بازه رایگان داده است؛ در هیچ آمار دیگری از این صفحه شمرده نمی‌شوند."
    >
      {data.plans.length === 0 ? (
        <p className="py-2 text-sm text-muted-foreground">در این بازه پلن رایگانی داده نشده است.</p>
      ) : (
        <ul className="max-h-72 divide-y overflow-y-auto">
          {data.plans.map((plan) => (
            <li
              key={plan.subscriptionId}
              className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 py-2 text-sm"
            >
              <div className="flex items-center gap-2.5">
                <Initial name={plan.fullName} tone="pink" />
                <div className="space-y-0.5">
                  <Link to={paths.member(plan.memberId)} className="font-medium hover:underline">
                    {plan.fullName}
                  </Link>
                  <p className="text-xs text-muted-foreground">
                    <span dir="ltr">{formatPhone(plan.phoneNumber)}</span>
                  </p>
                </div>
              </div>
              <div className="space-y-0.5 text-end text-xs">
                <div className="flex flex-wrap items-center justify-end gap-1.5">
                  <span>{formatSessionsUsed(plan.usedSessions, plan.totalSessions)} جلسه</span>
                  <SubscriptionStatusBadge status={plan.status} />
                </div>
                <p className="text-muted-foreground">
                  تا {formatDate(plan.endDate)} · {plan.reason}
                </p>
              </div>
            </li>
          ))}
        </ul>
      )}
    </ListFrame>
  );
}
