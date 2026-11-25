import type { LockerState } from "../lockerState";

/**
 * The look every locker door shares, and every reserve place with it, so the two can never drift
 * apart (BUSINESS_RULES.md §6 *The desk screen's look*): a tile in the page's own colour with no
 * frame (13.2h, asked by the developer), only a thick edge down its right side (`border-e`, the
 * right inside the map's `dir="ltr"`) that the state colours.
 */
export const doorFace =
  "relative overflow-hidden rounded-lg border-e-[3px] border-door-border bg-door";

/**
 * The door rises a little under the mouse and sinks back when pressed; a disabled one does
 * neither. Nothing moves for anyone who has asked for less motion.
 */
export const doorMotion = [
  "transition-[translate,scale,box-shadow,opacity] duration-200 ease-out",
  "enabled:hover:-translate-y-1 enabled:hover:shadow-lg enabled:hover:shadow-black/40",
  "enabled:active:translate-y-0 enabled:active:scale-[0.97]",
  "motion-reduce:transition-none motion-reduce:enabled:hover:translate-y-0",
  "focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none",
  "disabled:cursor-not-allowed disabled:opacity-40",
].join(" ");

/**
 * Each state's edge, face and text colour. The tint starts at the left, away from the coloured edge, and
 * fades out toward it, softer than before (asked by the developer, 1405/08/12: it came
 * from the top corner): tinted green with a green edge when
 * free, the number a soft grey, lighter than an out-of-service door's (both changed by the
 * developer, 1405/07/20: the number was green, the face plain); tinted red with a red edge when held by a member, the same in blue when held
 * by a guest, in yellow on a cardio-only visit, in violet on a single visit and in orange on a free
 * plan (asked by the developer, 1405/09/06); hatched when out of
 * service. The tints mix in oklab, not oklch: oklch walks the hue wheel between the two colours, and
 * from the red (hue 20) to the dark ground (hue 268) that walk passes through magenta, so a held
 * door looked violet (fixed 1405/08/13).
 */
export const doorStateClass: Record<LockerState, string> = {
  free: "border-e-success text-foreground/75 bg-[linear-gradient(to_right,var(--door-free),var(--door)_60%)]",
  occupied:
    "border-e-destructive text-foreground bg-[linear-gradient(to_right,color-mix(in_oklab,var(--door-held)_60%,var(--door)),var(--door)_60%)]",
  guest:
    "border-e-guest text-foreground bg-[linear-gradient(to_right,color-mix(in_oklab,var(--door-guest)_60%,var(--door)),var(--door)_60%)]",
  cardio:
    "border-e-cardio text-foreground bg-[linear-gradient(to_right,color-mix(in_oklab,var(--door-cardio)_60%,var(--door)),var(--door)_60%)]",
  singleVisit:
    "border-e-single-visit text-foreground bg-[linear-gradient(to_right,color-mix(in_oklab,var(--door-single-visit)_60%,var(--door)),var(--door)_60%)]",
  freePlan:
    "border-e-free-plan text-foreground bg-[linear-gradient(to_right,color-mix(in_oklab,var(--door-free-plan)_60%,var(--door)),var(--door)_60%)]",
  outOfService:
    "text-muted-foreground bg-[repeating-linear-gradient(135deg,var(--door-hatch)_0_6px,var(--door)_6px_12px)]",
};

/**
 * A door's face in the usage view (BUSINESS_RULES.md §6 *Locker usage map*), by its shade from
 * `usageLevel`: a dashed amber frame and number for a locker nobody used in the period, otherwise
 * the usage colour mixed into the door, stronger the more it was used, with the number turning
 * white once the colour is deep enough to need it.
 */
export const usageDoorClass: readonly string[] = [
  "border border-dashed border-door-unused text-door-unused",
  "border-e-door-use text-foreground bg-[color-mix(in_oklch,var(--door-use)_14%,var(--door))]",
  "border-e-door-use text-foreground bg-[color-mix(in_oklch,var(--door-use)_30%,var(--door))]",
  "border-e-door-use text-foreground bg-[color-mix(in_oklch,var(--door-use)_46%,var(--door))]",
  "border-e-door-use text-white bg-[color-mix(in_oklch,var(--door-use)_64%,var(--door))]",
  "border-e-door-use text-white bg-[color-mix(in_oklch,var(--door-use)_84%,var(--door))]",
];
