import { ArrowLeftRight, CheckCircle2, History } from "lucide-react";
import { useState } from "react";
import { Link } from "react-router";

import { paths } from "@/app/paths";
import { SessionsBar } from "@/components/SessionsBar";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { dialogActionsClassName } from "@/components/ui/dialogActions";
import { useMoveLocker, type CurrentlyInside } from "@/features/attendance/api";
import type { DeskAction } from "@/features/attendance/components/CheckInOutDialog";
import { lowSessionsThreshold } from "@/features/attendance/renewal";
import { CloseButton, ConfirmButtons, LockerBox } from "@/features/attendance/components/deskParts";
import { GuestSettleForm } from "@/features/attendance/components/GuestSettleForm";
import { VisitSummary } from "@/features/attendance/components/VisitSummary";
import {
  birthdayVisitLabel,
  cardioOnlyLabel,
  guestLabel,
  holderOf,
} from "@/features/attendance/holder";
import { VisitCafeBox } from "@/features/cafe/components/VisitCafeBox";
import { SaleBox } from "@/features/serviceCharges/components/SaleBox";
import { ServiceChargeBox } from "@/features/serviceCharges/components/ServiceChargeBox";
import { errorMessage } from "@/lib/errors";
import { formatDateTime, formatMoney, toPersianDigits } from "@/lib/format";
import { addMoney, isPositiveMoney, subtractMoney } from "@/lib/money";
import { cn } from "@/lib/utils";

import type { Locker } from "../api";
import { LockerMap } from "./LockerMap";
import { LockerTodayHistory } from "./LockerTodayHistory";

type Step =
  | { kind: "view" }
  /** Who had the locker today (BUSINESS_RULES.md §6); «بازگشت» goes back to the visit. */
  | { kind: "history"; lockerId: string }
  | { kind: "pick" }
  /** «تسویه یکجا» for a guest: everything the visit still owes (BUSINESS_RULES.md §7 *Guest visit*). */
  | { kind: "settle" }
  | { kind: "confirmMove"; target: Locker }
  | { kind: "moved"; number: Locker["number"] }
  | { kind: "failed"; reason: string };

interface LockerVisitDialogProps {
  /** The open visit on the locker (or reserve place) that was clicked. */
  visit: CurrentlyInside;
  /** Every locker, for choosing where to move the visit. */
  lockers: Locker[];
  /** Check-out and cancel: the page closes this box and opens the confirming one. */
  onDeskAction: (action: DeskAction) => void;
  onClose: () => void;
}

/**
 * One visit, opened from its locker (BUSINESS_RULES.md §7 *Confirming at the front desk*): who it
 * is (linked to their profile), when they came in, the sessions beside them, the plan and its
 * dates, the debt item by item, a coloured tile each for هوازی, بوفه, فروشگاه, آنالیز and متفرقه, and
 * check-out, cancel check-in, moving to another locker and who had the locker earlier today. A used reserve place opens the same box,
 * without the locker's history.
 *
 * A cardio-only visit (BUSINESS_RULES.md §7 *Cardio-only visit*) is marked «فقط هوازی», and its
 * check-out stays disabled, with the reason said, until a هوازی amount is recorded.
 *
 * Check-out and cancel go through the same confirming box as every other screen, so the key and the
 * debt are handled the same everywhere. Moving picks the target on the map itself, with only free
 * lockers clickable.
 */
export function LockerVisitDialog({
  visit,
  lockers,
  onDeskAction,
  onClose,
}: LockerVisitDialogProps) {
  const [step, setStep] = useState<Step>({ kind: "view" });
  const moveLocker = useMoveLocker();
  const member = holderOf(visit);
  // Null for a guest (BUSINESS_RULES.md §7 *Guest visit*), whose box has no profile or sessions.
  const memberId = visit.memberId;
  // Null on a reserve place, which has no history of its own.
  const lockerId = visit.lockerId;
  // The visit's standing هوازی (voided charges are never listed). A cardio-only visit cannot be
  // checked out without one (BUSINESS_RULES.md §7 *Cardio-only visit*); the API refuses it too.
  const cardioCharge = visit.serviceCharges.find((charge) => charge.kind === "Cardio");
  const cardioMissing = visit.isCardioOnly && cardioCharge === undefined;

  const title =
    visit.lockerNumber === null
      ? "ورود بدون کمد"
      : `کمد شماره ${toPersianDigits(visit.lockerNumber)}`;

  async function confirmMove(target: Locker) {
    try {
      await moveLocker.mutateAsync({ attendanceId: visit.attendanceId, lockerId: target.id });
      setStep({ kind: "moved", number: target.number });
    } catch (problem) {
      setStep({ kind: "failed", reason: errorMessage(problem) });
    }
  }

  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open && !moveLocker.isPending) {
          onClose();
        }
      }}
    >
      <DialogContent
        fullScreenOnPhone
        className={step.kind === "pick" ? "max-w-5xl" : "max-w-2xl"}
        onOpenAutoFocus={(event) => event.preventDefault()}
      >
        {step.kind === "view" && memberId === null && (
          <GuestView
            visit={visit}
            title={title}
            onSettle={() => setStep({ kind: "settle" })}
            onCheckOut={() =>
              onDeskAction({
                kind: "checkOut",
                member,
                visit: {
                  attendanceId: visit.attendanceId,
                  lockerNumber: visit.lockerNumber,
                  subscriptionId: visit.subscriptionId ?? null,
                },
              })
            }
            onMove={() => setStep({ kind: "pick" })}
            onCancelCheckIn={() =>
              onDeskAction({ kind: "cancelCheckIn", member, attendanceId: visit.attendanceId })
            }
            onHistory={lockerId === null ? null : () => setStep({ kind: "history", lockerId })}
          />
        )}

        {step.kind === "settle" && (
          <>
            <DialogHeader>
              <DialogTitle>تسویه یکجا — {member.fullName}</DialogTitle>
              <DialogDescription>
                همهٔ خریدهای پرداخت‌نشدهٔ این مهمان (بوفه، هوازی، فروشگاه، آنالیز و متفرقه) یکجا
                پرداخت می‌شود.
              </DialogDescription>
            </DialogHeader>
            <GuestSettleForm
              attendanceId={visit.attendanceId}
              outstanding={guestOutstanding(visit)}
              onDone={() => setStep({ kind: "view" })}
              onCancel={() => setStep({ kind: "view" })}
            />
          </>
        )}

        {step.kind === "view" && memberId !== null && (
          <>
            {/* The sessions sit beside the name, where the header had room to spare; pe-6 keeps them
                clear of the ✕. From sm up the row never wraps: the header takes what is left and
                wraps a long name inside itself, so the sessions stay beside it. */}
            <div className="flex flex-col gap-4 pe-6 sm:flex-row sm:items-start sm:justify-between">
              <DialogHeader className="min-w-0 flex-1">
                <DialogTitle>{title}</DialogTitle>
                <DialogDescription>
                  <Link
                    to={paths.member(memberId)}
                    className="font-medium text-foreground underline-offset-4 hover:underline max-lg:text-base max-lg:font-bold"
                  >
                    {member.fullName}
                  </Link>
                  {visit.isCardioOnly && (
                    <>
                      {" · "}
                      <span className="rounded bg-cardio/25 px-1.5 py-0.5 text-xs font-medium text-foreground">
                        {cardioOnlyLabel}
                      </span>
                    </>
                  )}
                  {/* Free on the birthday: no session came from the plan (§7 *Birthday visit*). */}
                  {visit.isBirthdayVisit && (
                    <>
                      {" · "}
                      <span className="rounded bg-party-pink/20 px-1.5 py-0.5 text-xs font-medium text-foreground">
                        {birthdayVisitLabel}
                      </span>
                    </>
                  )}
                  {" · "}
                  <span className="max-lg:whitespace-nowrap">
                    ورود: {formatDateTime(visit.checkedInAt)}
                  </span>
                </DialogDescription>
              </DialogHeader>
              <VisitSessions visit={visit} />
            </div>

            {/* The purchase tiles (task 6.5.29): each names itself with its icon and colour, so
                there is no heading above them. */}
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
              <ServiceChargeBox
                attendanceId={visit.attendanceId}
                kind="Cardio"
                charge={cardioCharge}
                memberId={member.id}
                visitIsOpen
                tile
              />
              <VisitCafeBox
                attendanceId={visit.attendanceId}
                member={member}
                orders={visit.cafeOrders ?? []}
              />
              <SaleBox
                attendanceId={visit.attendanceId}
                kind="Miscellaneous"
                memberName={member.fullName}
                sales={visit.serviceCharges.filter((charge) => charge.kind === "Miscellaneous")}
              />
              <SaleBox
                attendanceId={visit.attendanceId}
                kind="Analysis"
                memberName={member.fullName}
                sales={visit.serviceCharges.filter((charge) => charge.kind === "Analysis")}
              />
              <SaleBox
                attendanceId={visit.attendanceId}
                kind="Other"
                memberName={member.fullName}
                sales={visit.serviceCharges.filter((charge) => charge.kind === "Other")}
              />
            </div>

            {/* Without its own sessions line: the header already shows them. */}
            <VisitSummary
              memberId={memberId}
              attendanceId={visit.attendanceId}
              visitSubscriptionId={visit.subscriptionId ?? null}
              withSessions={false}
            />

            {cardioMissing && (
              <Alert role="status">
                ورود فقط هوازی است: خروج پس از ثبت مبلغ هوازی ممکن است (پرداخت‌نشده هم بدهی عضو
                می‌شود).
              </Alert>
            )}
            <div className={cn("flex flex-wrap gap-2 border-t pt-3", dialogActionsClassName)}>
              <Button
                disabled={cardioMissing}
                onClick={() =>
                  onDeskAction({
                    kind: "checkOut",
                    member,
                    visit: {
                      attendanceId: visit.attendanceId,
                      lockerNumber: visit.lockerNumber,
                      subscriptionId: visit.subscriptionId ?? null,
                    },
                  })
                }
              >
                ثبت خروج
              </Button>
              <Button
                variant="outline"
                className="max-lg:hidden"
                onClick={() => setStep({ kind: "pick" })}
              >
                <ArrowLeftRight aria-hidden />
                جابه‌جایی کمد
              </Button>
              <Button
                variant="outline"
                onClick={() =>
                  onDeskAction({ kind: "cancelCheckIn", member, attendanceId: visit.attendanceId })
                }
              >
                لغو ورود
              </Button>
              {lockerId !== null && (
                <Button
                  variant="outline"
                  className="max-lg:hidden"
                  onClick={() => setStep({ kind: "history", lockerId })}
                >
                  <History aria-hidden />
                  تاریخچه امروز این کمد
                </Button>
              )}
            </div>
          </>
        )}

        {step.kind === "history" && (
          <>
            <DialogHeader>
              <DialogTitle>{title} — تاریخچه امروز</DialogTitle>
              <DialogDescription>
                کسانی که امروز این کمد را داشته‌اند، از اولین نفر.
              </DialogDescription>
            </DialogHeader>
            <LockerTodayHistory lockerId={step.lockerId} />
            <div className={cn("flex", dialogActionsClassName)}>
              <Button variant="outline" onClick={() => setStep({ kind: "view" })}>
                بازگشت
              </Button>
            </div>
          </>
        )}

        {step.kind === "pick" && (
          <>
            <DialogHeader>
              <DialogTitle>جابه‌جایی کمد</DialogTitle>
              <DialogDescription>
                {member.fullName}: کمد آزاد تازه را انتخاب کنید.
              </DialogDescription>
            </DialogHeader>
            <LockerMap
              lockers={lockers}
              mode="pick"
              onSelect={(target) => setStep({ kind: "confirmMove", target })}
            />
            <div className={cn("flex", dialogActionsClassName)}>
              <Button variant="outline" onClick={() => setStep({ kind: "view" })}>
                بازگشت
              </Button>
            </div>
          </>
        )}

        {step.kind === "confirmMove" && (
          <>
            <DialogHeader>
              <DialogTitle>جابه‌جایی کمد</DialogTitle>
              <DialogDescription>
                {member.fullName} از{" "}
                {visit.lockerNumber === null
                  ? "ورود بدون کمد"
                  : `کمد ${toPersianDigits(visit.lockerNumber)}`}{" "}
                به کمد {toPersianDigits(step.target.number)} منتقل شود؟
              </DialogDescription>
            </DialogHeader>
            <ConfirmButtons
              label="بله، منتقل شود"
              pending={moveLocker.isPending}
              onConfirm={() => void confirmMove(step.target)}
              onCancel={() => setStep({ kind: "pick" })}
            />
          </>
        )}

        {step.kind === "moved" && (
          <>
            <DialogHeader>
              <DialogTitle className="flex items-center gap-2 text-success-ink">
                <CheckCircle2 className="size-5" aria-hidden />
                کمد جابه‌جا شد
              </DialogTitle>
              <DialogDescription>{member.fullName}</DialogDescription>
            </DialogHeader>
            <LockerBox number={step.number} />
            <CloseButton onClose={onClose} />
          </>
        )}

        {step.kind === "failed" && (
          <>
            <DialogHeader>
              <DialogTitle>انجام نشد</DialogTitle>
              <DialogDescription>{member.fullName}</DialogDescription>
            </DialogHeader>
            <Alert variant="destructive">{step.reason}</Alert>
            <div className={cn("flex gap-2", dialogActionsClassName)}>
              <Button variant="outline" onClick={() => setStep({ kind: "pick" })}>
                انتخاب کمد دیگر
              </Button>
              <Button variant="outline" onClick={onClose}>
                بستن
              </Button>
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}

/**
 * What a guest's visit still owes, its cafe orders and its هوازی and sales: what «تسویه یکجا» pays
 * and what blocks check-out.
 */
function guestOutstanding(visit: CurrentlyInside): string {
  return addMoney(
    ...(visit.cafeOrders ?? []).map((order) => order.outstanding),
    ...visit.serviceCharges.map((charge) => subtractMoney(charge.amount, charge.netPaid)),
  );
}

interface GuestViewProps {
  visit: CurrentlyInside;
  title: string;
  onSettle: () => void;
  onCheckOut: () => void;
  onMove: () => void;
  onCancelCheckIn: () => void;
  /** `null` on a reserve place, which has no history of its own. */
  onHistory: (() => void) | null;
}

/**
 * A guest's box (BUSINESS_RULES.md §7 *Guest visit*): the name and «مهمان», with no profile link
 * and no sessions. The four tiles are a member's (task 6.5.31), under the guest's name, plus
 * «تسویه یکجا» while anything is unpaid, and check-out waits until it is paid: a guest has no
 * account to leave a debt on. Move and cancel work as for a member.
 */
function GuestView({
  visit,
  title,
  onSettle,
  onCheckOut,
  onMove,
  onCancelCheckIn,
  onHistory,
}: GuestViewProps) {
  const guest = holderOf(visit);
  const outstanding = guestOutstanding(visit);
  const owes = isPositiveMoney(outstanding);

  return (
    <>
      <DialogHeader className="pe-6">
        <DialogTitle>{title}</DialogTitle>
        <DialogDescription>
          <span className="font-medium text-foreground max-lg:text-base max-lg:font-bold">
            {guest.fullName}
          </span>
          {" · "}
          <span className="rounded bg-guest/15 px-1.5 py-0.5 text-xs font-medium text-foreground">
            {guestLabel}
          </span>
          {" · "}
          <span className="max-lg:whitespace-nowrap">
            ورود: {formatDateTime(visit.checkedInAt)}
          </span>
        </DialogDescription>
      </DialogHeader>

      <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
        <ServiceChargeBox
          attendanceId={visit.attendanceId}
          kind="Cardio"
          charge={visit.serviceCharges.find((charge) => charge.kind === "Cardio")}
          visitIsOpen
          tile
        />
        <VisitCafeBox
          attendanceId={visit.attendanceId}
          member={guest}
          orders={visit.cafeOrders ?? []}
        />
        <SaleBox
          attendanceId={visit.attendanceId}
          kind="Miscellaneous"
          memberName={guest.fullName}
          isGuest
          sales={visit.serviceCharges.filter((charge) => charge.kind === "Miscellaneous")}
        />
        <SaleBox
          attendanceId={visit.attendanceId}
          kind="Analysis"
          memberName={guest.fullName}
          isGuest
          sales={visit.serviceCharges.filter((charge) => charge.kind === "Analysis")}
        />
        <SaleBox
          attendanceId={visit.attendanceId}
          kind="Other"
          memberName={guest.fullName}
          isGuest
          sales={visit.serviceCharges.filter((charge) => charge.kind === "Other")}
        />
      </div>
      {owes && (
        <Button size="sm" className="justify-self-start" onClick={onSettle}>
          تسویه یکجا ({formatMoney(outstanding)})
        </Button>
      )}

      <div className={cn("space-y-2 border-t pt-3", dialogActionsClassName)}>
        {owes && (
          <Alert role="status">مهمان حسابی ندارد: خروج پس از پرداخت همهٔ خریدها ثبت می‌شود.</Alert>
        )}
        <div className="flex flex-wrap gap-2">
          <Button disabled={owes} onClick={onCheckOut}>
            ثبت خروج
          </Button>
          <Button variant="outline" className="max-lg:hidden" onClick={onMove}>
            <ArrowLeftRight aria-hidden />
            جابه‌جایی کمد
          </Button>
          <Button variant="outline" onClick={onCancelCheckIn}>
            لغو ورود
          </Button>
          {onHistory !== null && (
            <Button variant="outline" className="max-lg:hidden" onClick={onHistory}>
              <History aria-hidden />
              تاریخچه امروز این کمد
            </Button>
          )}
        </div>
      </div>
    </>
  );
}

/**
 * The visit's sessions, used of total over a bar: the one count the desk reads at the door. A single visit has nothing to count, and a cardio-only visit by a member with
 * no plan has nothing at all (BUSINESS_RULES.md §7 *Cardio-only visit*).
 */
function VisitSessions({ visit }: { visit: CurrentlyInside }) {
  return (
    <section aria-label="جلسات" className="w-full shrink-0 space-y-1 text-sm sm:w-48">
      <p className="text-muted-foreground">جلسات</p>
      {visit.subscriptionId === null ? (
        <p className="font-medium">بدون اشتراک</p>
      ) : visit.isSingleSession ? (
        <p className="font-medium">تک‌جلسه‌ای</p>
      ) : (
        <SessionsBar
          className="w-full"
          total={visit.totalSessions ?? 0}
          used={visit.usedSessions ?? 0}
          remaining={visit.remainingSessions ?? 0}
          lowThreshold={lowSessionsThreshold}
        />
      )}
    </section>
  );
}
