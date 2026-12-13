import { ChartColumn, Search } from "lucide-react";
import { useState, type ReactNode } from "react";

import { PageHero } from "@/components/PageHero";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { useEveryoneInside, type CurrentlyInside } from "@/features/attendance/api";
import { useDeskDialog } from "@/features/attendance/components/useDeskDialog";
import { holderName } from "@/features/attendance/holder";
import { useLastEntry } from "@/features/settings/api";
import { entryClosedSince } from "@/features/settings/lastEntry";
import { errorMessage } from "@/lib/errors";
import { gymToday, isJalaliBirthday, toPersianDigits } from "@/lib/format";
import { useIsPhone } from "@/lib/useIsPhone";
import { useNow } from "@/lib/useNow";
import { cn } from "@/lib/utils";

import { useAllLockers, useLockerUsage, useSetLockerOutOfService, type Locker } from "../api";
import { DeskPanel } from "../components/DeskPanel";
import { EntryClosedAlert } from "../components/EntryClosedAlert";
import { LockerCheckInDialog, type CheckInPlace } from "../components/LockerCheckInDialog";
import { LockerMap } from "../components/LockerMap";
import { LockerStats } from "../components/LockerStats";
import { LockerVisitDialog } from "../components/LockerVisitDialog";
import { ReservePlaces } from "../components/ReservePlaces";
import { TodayByHourChart } from "../components/TodayByHourChart";
import { UsageLegend } from "../components/UsageLegend";
import { isHeld, lockerHolderName, lockerState } from "../lockerState";
import { stayProgress } from "../longStay";
import { nameMatches, nameSearchTerm } from "../nameSearch";
import { defaultUsagePeriod, type UsagePeriod } from "../usage";

/** Which box is open. Each open gets a new id, so the next box starts fresh even for the same locker. */
type OpenBox =
  | { kind: "checkIn"; place: CheckInPlace }
  | { kind: "visit"; attendanceId: string }
  | { kind: "visitOnLocker"; lockerId: string }
  | { kind: "outOfService"; locker: Locker };

/**
 * "ورود با کمد": the desk's first screen, the same for Staff and the Owner (BUSINESS_RULES.md §6).
 * The lockers are drawn as they stand; the desk clicks the free one it gives the member and checks
 * them in from there — the only place check-in happens (§7). An occupied locker opens its visit,
 * an out-of-service one offers to bring it back.
 *
 * Two lists feed it, both refreshing every 15 seconds: the lockers (who holds each one, derived by
 * the API) and everyone inside (the visit behind each held locker or reserve place). They are
 * joined here by locker, and one page of each always holds everything — 72 lockers, and at most
 * 72 + 15 open visits.
 *
 * A third clock ticks every minute with no request at all, moving on the bar that shows how long
 * each visit has gone on (§6 *Long stay*) and the hour marked on the chart under the map (§6
 * *Today by hour*), which fetches its own counts once a minute.
 *
 * The screen has a name search that finds who is inside on the map (§6 *Finding a member on the
 * map*).
 *
 * A switch on the legend turns the map into a picture of how often each locker was used over the
 * last 7, 30 or 90 days (§6 *Locker usage map*). While it is on, nothing about who is inside now is
 * drawn and nothing can be clicked: the desk panel, the name search and the reserve places go, and
 * the doors show counts. Switching it off brings the desk's map back as it was.
 */
export function LockersPage() {
  const lockers = useAllLockers();
  const inside = useEveryoneInside();
  const lastEntry = useLastEntry();
  const desk = useDeskDialog();
  const now = useNow(60_000);
  const [box, setBox] = useState<{ id: number; open: OpenBox } | null>(null);
  // The locker an entry of the desk panel is pointing at, blinking on the map (§6 *The desk panel*).
  const [highlighted, setHighlighted] = useState<string | null>(null);
  const [nameQuery, setNameQuery] = useState("");
  const [usageView, setUsageView] = useState(false);
  const [usagePeriod, setUsagePeriod] = useState<UsagePeriod>(defaultUsagePeriod);
  const usage = useLockerUsage(usagePeriod, usageView);
  const isPhone = useIsPhone();

  function toggleUsageView() {
    // The search and the blink belong to the desk's map; the usage view starts without them.
    setNameQuery("");
    setHighlighted(null);
    if (!usageView) {
      setUsagePeriod(defaultUsagePeriod);
    }
    setUsageView(!usageView);
  }

  const open = (next: OpenBox) =>
    setBox((previous) => ({ id: (previous?.id ?? 0) + 1, open: next }));
  const close = () => setBox(null);

  if (lockers.isPending || inside.isPending) {
    return (
      <PageFrame>
        <LoadingState />
      </PageFrame>
    );
  }
  if (lockers.isError || inside.isError) {
    return (
      <PageFrame>
        <Alert variant="destructive">{errorMessage(lockers.error ?? inside.error)}</Alert>
      </PageFrame>
    );
  }

  // Today's last entry once it has passed (BUSINESS_RULES.md §7 *Last entry*), read again every
  // minute with `now`. Without the times (still loading, or not read) the map says nothing: the
  // API refuses a late check-in either way.
  const entryClosed = lastEntry.data === undefined ? null : entryClosedSince(lastEntry.data, now);

  const reserveVisits = inside.data.filter((visit) => visit.usesReservePlace);
  const anyLockerFree = lockers.data.some((locker) => lockerState(locker) === "free");
  const stays = new Map(
    inside.data.flatMap((visit) =>
      visit.lockerId === null ? [] : [[visit.lockerId, stayProgress(visit.checkedInAt, now)]],
    ),
  );

  // Who the name search finds: holders of occupied lockers, and members on a reserve place.
  // `null` while the field is too short to search, so the map is drawn as usual.
  const term = nameSearchTerm(nameQuery);
  const foundLockerIds =
    term === null
      ? null
      : new Set(
          lockers.data
            .filter((locker) => {
              const holder = lockerHolderName(locker);
              return holder !== null && nameMatches(holder, term);
            })
            .map((locker) => locker.id),
        );
  const foundAttendanceIds =
    term === null
      ? null
      : new Set(
          reserveVisits
            .filter((visit) => nameMatches(holderName(visit), term))
            .map((visit) => visit.attendanceId),
        );
  const foundCount = (foundLockerIds?.size ?? 0) + (foundAttendanceIds?.size ?? 0);

  // Whose birthday it is (the same Jalali match as the desk panel): their door or place celebrates.
  const today = gymToday();
  const birthdayVisits = inside.data.filter((visit) =>
    isJalaliBirthday(visit.memberBirthDate, today),
  );
  const birthdayLockerIds = new Set(
    birthdayVisits.flatMap((visit) => (visit.lockerId === null ? [] : [visit.lockerId])),
  );
  const birthdayAttendanceIds = new Set(birthdayVisits.map((visit) => visit.attendanceId));

  // The usage view's counts by locker id, or `null` until the first period has arrived.
  const usesByLocker =
    usage.data === undefined
      ? null
      : new Map(usage.data.lockers.map((row) => [row.lockerId, Number(row.uses)]));

  function select(locker: Locker) {
    const state = lockerState(locker);
    if (state === "free") {
      open({ kind: "checkIn", place: { kind: "locker", locker } });
    } else if (isHeld(state)) {
      // By the visit when it is already known, so the box keeps it after a move to another locker.
      const visit = inside.data?.find((row) => row.lockerId === locker.id);
      open(
        visit === undefined
          ? { kind: "visitOnLocker", lockerId: locker.id }
          : { kind: "visit", attendanceId: visit.attendanceId },
      );
    } else {
      open({ kind: "outOfService", locker });
    }
  }

  // The visit is read from the latest list on every render, so هوازی or a cafe order added in its
  // box shows up there too, and a visit closed elsewhere closes its box.
  function visitFor(current: OpenBox): CurrentlyInside | undefined {
    if (current.kind === "visit") {
      return inside.data?.find((visit) => visit.attendanceId === current.attendanceId);
    }
    if (current.kind === "visitOnLocker") {
      return inside.data?.find((visit) => visit.lockerId === current.lockerId);
    }
    return undefined;
  }

  const showsAVisit =
    box !== null && (box.open.kind === "visit" || box.open.kind === "visitOnLocker");
  const openVisit = box === null ? undefined : visitFor(box.open);

  return (
    <PageFrame
      stats={
        <LockerStats
          lockers={lockers.data}
          tools={
            // On a phone the search stands beside the title, taking the rest of its row (13.1a).
            <div className="flex flex-wrap items-center gap-3 max-lg:min-w-0 max-lg:flex-1 min-[1840px]:shrink-0">
              {!usageView && (
                <NameSearch
                  value={nameQuery}
                  onChange={setNameQuery}
                  result={term === null ? null : foundCount}
                />
              )}
              <Button
                variant={usageView ? "default" : "outline"}
                size="sm"
                aria-pressed={usageView}
                onClick={toggleUsageView}
                // Edged like the banner around it while off; pressed, the brand fill says it is on.
                // Not on a phone (BUSINESS_RULES.md §6 *Locker usage map*, 13.1a).
                className={cn(
                  "h-9 rounded-lg max-lg:hidden",
                  !usageView && "border-s-[3px] tone-edge",
                )}
              >
                <ChartColumn aria-hidden />
                نقشهٔ استفاده
              </Button>
            </div>
          }
          legend={
            usageView ? (
              <UsageLegend
                period={usagePeriod}
                onPeriodChange={setUsagePeriod}
                mostUses={usesByLocker === null ? null : Math.max(0, ...usesByLocker.values())}
              />
            ) : undefined
          }
        />
      }
    >
      {usageView ? (
        usage.isError ? (
          <Alert variant="destructive">{errorMessage(usage.error)}</Alert>
        ) : usesByLocker === null ? (
          <LoadingState />
        ) : (
          <LockerMap lockers={lockers.data} onSelect={select} usage={usesByLocker} />
        )
      ) : (
        <>
          {entryClosed !== null && <EntryClosedAlert closed={entryClosed} short />}
          <LockerMap
            lockers={lockers.data}
            onSelect={select}
            highlightedLockerId={highlighted}
            stays={stays}
            foundLockerIds={foundLockerIds}
            birthdayLockerIds={birthdayLockerIds}
            aside={
              <DeskPanel
                visits={inside.data}
                onHighlight={setHighlighted}
                onOpen={(visit) => {
                  setHighlighted(null);
                  open({ kind: "visit", attendanceId: visit.attendanceId });
                }}
              />
            }
          />
          <ReservePlaces
            visits={reserveVisits}
            anyLockerFree={anyLockerFree}
            now={now}
            foundAttendanceIds={foundAttendanceIds}
            birthdayAttendanceIds={birthdayAttendanceIds}
            onOpenVisit={(visit) => open({ kind: "visit", attendanceId: visit.attendanceId })}
            onCheckIn={() => open({ kind: "checkIn", place: { kind: "reserve" } })}
          />
        </>
      )}
      {/* Not on a phone (BUSINESS_RULES.md §6 *Today by hour*, 13.1a): not asked for, so not drawn. */}
      {!isPhone && <TodayByHourChart now={now} />}

      {box !== null && box.open.kind === "checkIn" && (
        <LockerCheckInDialog
          key={box.id}
          place={box.open.place}
          onClose={close}
          entryClosed={entryClosed}
        />
      )}

      {box !== null && openVisit !== undefined && (
        <LockerVisitDialog
          key={box.id}
          visit={openVisit}
          lockers={lockers.data}
          onClose={close}
          onDeskAction={(action) => {
            close();
            desk.open(action);
          }}
        />
      )}

      {box !== null && showsAVisit && openVisit === undefined && (
        // The locker list already shows it held, but the visit list has not caught up yet (or the
        // visit was just closed elsewhere). Both refresh on their own.
        <UpdatingDialog key={box.id} onClose={close} />
      )}

      {box !== null && box.open.kind === "outOfService" && (
        <OutOfServiceDialog key={box.id} locker={box.open.locker} onClose={close} />
      )}

      {desk.dialog}
    </PageFrame>
  );
}

/**
 * The screen's banner (13.2h): the title, and beside it in the same box the lockers' counts and
 * legend with the name search and the usage switch at their end. The clock is in the side menu.
 * On the computer the title leaves the banner, so the legend keeps to one line (asked by the
 * developer, 1405/09/05); the side menu names the page.
 */
function PageFrame({ stats, children }: { stats?: ReactNode; children: ReactNode }) {
  return (
    <div className="space-y-5">
      <PageHero title="ورود با کمد" spreadOnPhone titleOnPhoneOnly>
        {stats}
      </PageHero>
      {children}
    </div>
  );
}

/**
 * The search field on the legend's row above the map (BUSINESS_RULES.md §6 *Finding a member on
 * the map*), on the legend's card: a name only, among who is inside now. Escape clears it. Beside it, once there is
 * something to search for, how many were found or that nobody was; a screen reader hears it as it
 * changes. Kept to one line, so the row stays as tall as the legend.
 */
function NameSearch({
  value,
  onChange,
  result,
}: {
  value: string;
  onChange: (value: string) => void;
  /** How many the search found, or `null` while the field is too short to search. */
  result: number | null;
}) {
  return (
    // The whole row on a phone (13.1a): the field, and what it found under it (13.1c).
    <div className="flex items-center gap-3 max-lg:w-full max-lg:flex-wrap max-lg:gap-y-1">
      <p
        role="status"
        className={cn(
          "text-xs whitespace-nowrap",
          // Under the field on a phone, where beside it the words squeezed it to a sliver (13.1c).
          "max-lg:order-last max-lg:w-full max-lg:empty:hidden",
          result === 0 ? "text-warning-ink" : "text-muted-foreground",
        )}
      >
        {result === null
          ? ""
          : result === 0
            ? "کسی با این نام داخل نیست"
            : `${toPersianDigits(result)} نفر پیدا شد`}
      </p>
      {/* Narrower on the computer (asked by the developer, 1405/09/05: it was w-60). */}
      <div className="relative w-44 max-lg:w-auto max-lg:min-w-0 max-lg:flex-1">
        <Search
          aria-hidden
          className="pointer-events-none absolute start-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground"
        />
        <Input
          type="search"
          aria-label="جستجوی نام در نقشه"
          placeholder="جستجوی نام"
          autoComplete="off"
          value={value}
          onChange={(event) => onChange(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === "Escape") {
              onChange("");
            }
          }}
          // `!`: the field's own `border-input` comes later in the stylesheet and would win.
          className="h-9 rounded-lg border-s-[3px] tone-edge! bg-background ps-9"
        />
      </div>
    </div>
  );
}

/** An out-of-service locker, clicked: the one thing to do with it is bring it back (BUSINESS_RULES.md §6). */
function OutOfServiceDialog({ locker, onClose }: { locker: Locker; onClose: () => void }) {
  const setOutOfService = useSetLockerOutOfService();
  const [error, setError] = useState<string | null>(null);

  async function bringBack() {
    setError(null);
    try {
      await setOutOfService.mutateAsync({ id: locker.id, outOfService: false });
      onClose();
    } catch (problem) {
      setError(errorMessage(problem));
    }
  }

  return (
    <Dialog open onOpenChange={(isOpen) => !isOpen && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>کمد شماره {toPersianDigits(locker.number)}</DialogTitle>
          <DialogDescription>این کمد خارج از سرویس است.</DialogDescription>
        </DialogHeader>
        {error !== null && <Alert variant="destructive">{error}</Alert>}
        <div className="flex flex-wrap gap-2">
          <Button disabled={setOutOfService.isPending} onClick={() => void bringBack()}>
            {setOutOfService.isPending ? "در حال ثبت…" : "بازگرداندن به سرویس"}
          </Button>
          <Button variant="outline" onClick={onClose}>
            انصراف
          </Button>
        </div>
      </DialogContent>
    </Dialog>
  );
}

function UpdatingDialog({ onClose }: { onClose: () => void }) {
  return (
    <Dialog open onOpenChange={(isOpen) => !isOpen && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>در حال به‌روزرسانی</DialogTitle>
          <DialogDescription>
            اطلاعات این کمد هنوز تازه نشده است. چند لحظه بعد دوباره امتحان کنید.
          </DialogDescription>
        </DialogHeader>
      </DialogContent>
    </Dialog>
  );
}
