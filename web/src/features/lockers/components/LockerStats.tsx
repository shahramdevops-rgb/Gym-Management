import { Star } from "lucide-react";
import type { ReactNode } from "react";

import { NewBadge } from "@/components/NewBadge";
import { freePlanNewUntil } from "@/features/subscriptions/freePlan";
import { toPersianDigits } from "@/lib/format";
import { cn } from "@/lib/utils";

import type { Locker } from "../api";
import { lockerState, lockerStateLabel, type LockerState } from "../lockerState";

const states = [
  "free",
  "occupied",
  "singleVisit",
  "freePlan",
  "guest",
  "cardio",
  "outOfService",
] as const;

/** A small door, drawn the way the map draws that state, for the legend. */
const swatchClass: Record<LockerState, string> = {
  free: "border-e-success bg-door-free",
  occupied: "border-e-destructive bg-door-held",
  guest: "border-e-guest bg-door-guest",
  cardio: "border-e-cardio bg-door-cardio",
  singleVisit: "border-e-single-visit bg-door-single-visit",
  freePlan: "border-e-free-plan bg-door-free-plan",
  outOfService:
    "bg-[repeating-linear-gradient(135deg,var(--door-hatch)_0_2px,var(--door)_2px_4px)]",
};

/**
 * The legend's sizes on the computer, which follow its own width so it never wraps to a second line
 * (asked by the developer, 1405/09/06). Each is its full size from 1000px of room (where everything
 * takes about 970px) and shrinks in step with the room below it: `1cqw` is a hundredth of the
 * legend's width, so a size of `n` px becomes `min(n px, n/10 cqw)`. Text, small doors, the star,
 * the bar and the gaps all shrink together, so the line always fits. On a phone none applies.
 */
const fit = {
  gap: "lg:gap-x-[min(0.75rem,1.2cqw)]",
  itemGap: "lg:gap-[min(0.375rem,0.6cqw)]",
  wideItemGap: "lg:gap-[min(0.5rem,0.8cqw)]",
  swatch: "lg:size-[min(0.875rem,1.4cqw)] lg:shrink-0",
  count: "lg:text-[length:min(1.25rem,2cqw)]",
  label: "lg:text-[length:min(0.75rem,1.2cqw)]",
  small: "lg:text-[length:min(0.625rem,1cqw)]",
  star: "lg:size-[min(0.75rem,1.2cqw)]",
  bar: "lg:w-[min(2.5rem,4cqw)] lg:shrink-0",
} as const;

/**
 * The strip above the map (BUSINESS_RULES.md §6 *The desk screen's look*): how many lockers are
 * free, occupied, held on a single visit, held on a free plan, held by a guest, held on a
 * cardio-only visit and out of service, each beside a small door drawn like the map draws it, and
 * what the «بدهکار» tag and the long-stay bar mean. The free plan's count carries its star.
 *
 * It is the map's legend too, and sits in the page's banner (13.2h; the title leaves the banner on
 * the computer, 1405/09/06), on no colour of its own, so its door colours read as they do on the
 * map. `tools` sits at its other end: the page puts the name search there, and the usage view's
 * switch beside it (moved back from the banner's title row, asked by the developer on the canvas).
 * While the map shows how often each locker was used (§6 *Locker usage map*), `legend` takes the
 * place of the counts.
 */
export function LockerStats({
  lockers,
  tools,
  legend,
}: {
  lockers: Locker[];
  tools?: ReactNode;
  /** Drawn instead of the counts and their legend; absent for the map as usual. */
  legend?: ReactNode;
}) {
  const counts: Record<LockerState, number> = {
    free: 0,
    occupied: 0,
    guest: 0,
    cardio: 0,
    singleVisit: 0,
    freePlan: 0,
    outOfService: 0,
  };
  for (const locker of lockers) {
    counts[lockerState(locker)] += 1;
  }

  return (
    <section
      aria-label="وضعیت کمدها"
      // On a phone the box dissolves into the banner's row (`spreadOnPhone` there, 13.1a): the
      // search stands beside the title and the counts take the row under them (asked by the
      // developer).
      // From 1840px, where both fit on one row, the tools never drop under the legend (asked by the developer, 1405/08/12).
      // Narrower screens keep the legend on one line with the tools under it, as before.
      className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3 max-lg:contents min-[1840px]:flex-nowrap"
    >
      {legend ?? (
        // The legend's room on the computer, and the container its sizes are measured against
        // (`fit`); nothing of its own on a phone (`contents`), so the list keeps its place there.
        <div className="max-lg:contents lg:w-full lg:min-w-0 lg:[container-type:inline-size] min-[1840px]:flex-1">
          {/* On a phone only free, occupied, single visit, guest and cardio, smaller and on one line (BUSINESS_RULES.md
              §6, 13.1a, asked by the developer); the gaps are tight so the five fit side by side on a
              360px phone, never wrapping under each other (asked by the developer, 1405/08/12). On
              the computer one line too, whatever the width (1405/09/06). */}
          <ul
            aria-label="راهنمای کمدها"
            className={cn(
              "flex flex-wrap items-center gap-x-3 gap-y-2 max-lg:order-last max-lg:w-full max-lg:flex-nowrap max-lg:justify-between max-lg:gap-x-0.5",
              "lg:flex-nowrap lg:whitespace-nowrap",
              fit.gap,
            )}
          >
            {states.map((state) => (
              <li
                key={state}
                className={cn(
                  "flex items-center gap-1.5 max-lg:gap-0.5 max-lg:whitespace-nowrap",
                  fit.itemGap,
                  // The free plan's count is the computer's only, as out of service is (1405/09/06).
                  (state === "outOfService" || state === "freePlan") && "max-lg:hidden",
                )}
              >
                <span
                  aria-hidden
                  className={cn(
                    "inline-block size-3.5 rounded-[3px] border-e-[3px] border-door-border bg-door max-lg:size-2.5 max-lg:border-e-2",
                    fit.swatch,
                    swatchClass[state],
                  )}
                />
                <span
                  className={cn(
                    "text-xl leading-none font-extrabold tabular-nums max-lg:text-[0.9rem]",
                    fit.count,
                  )}
                >
                  {toPersianDigits(counts[state])}
                </span>{" "}
                <span
                  className={cn("text-xs text-muted-foreground max-lg:text-[0.65rem]", fit.label)}
                >
                  {lockerStateLabel[state]}
                </span>
                {/* The star the door wears too, a cardio door's included, in its orange (§4 *Free
                    plan*, §6, asked by the developer 1405/09/05 and 09/06). */}
                {state === "freePlan" && (
                  <>
                    <Star
                      aria-hidden
                      className={cn("size-3 fill-current text-free-plan lg:shrink-0", fit.star)}
                    />
                    <NewBadge until={freePlanNewUntil} className={fit.small} />
                  </>
                )}
              </li>
            ))}
            {/* What the tag and the bar mean: on the computer only (§6, 13.1a). */}
            <li
              className={cn(
                "flex items-center gap-2 text-xs text-muted-foreground max-lg:hidden",
                fit.wideItemGap,
                fit.label,
              )}
            >
              <span
                aria-hidden
                className={cn(
                  "rounded-es-sm px-1 text-[10px] leading-snug font-bold text-destructive",
                  fit.small,
                )}
              >
                بدهکار
              </span>
              بدهی دارد
            </li>
            <li
              className={cn(
                "flex items-center gap-2 text-xs text-muted-foreground max-lg:hidden",
                fit.wideItemGap,
                fit.label,
              )}
            >
              {/* Green on the right, red on the left: the bar fills from the right, as time passes. */}
              <span
                aria-hidden
                className={cn(
                  "inline-block h-1 w-10 rounded-full bg-[linear-gradient(to_left,var(--success),color-mix(in_oklch,var(--success),var(--destructive)),var(--destructive))]",
                  fit.bar,
                )}
              />
              زمان حضور تا ۳ ساعت
            </li>
          </ul>
        </div>
      )}
      {tools}
    </section>
  );
}
