import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import type { LastEntry } from "@/features/settings/api";
import { currentlyInsidePage, todayByHour } from "@/test/attendance";
import { allLockers, lockersPage } from "@/test/lockers";
import {
  json,
  mockApi,
  problem,
  session,
  signedInHandlers,
  staffUser,
  type Handler,
} from "@/test/mockApi";
import { membersPage, reza } from "@/test/members";
import { renderApp } from "@/test/renderApp";
import { activeSubscription, subscriptionsPage } from "@/test/subscriptions";

// The last entry of the day on the desk's map (BUSINESS_RULES.md §7 *Last entry*, roadmap 6.5.40),
// as Staff: once today's time has passed, a red box says entry is closed, on the map and in place
// of the search when a free locker is clicked. 2026-12-12 is a Saturday; Tehran is UTC+03:30.

const saturdayNinePm: LastEntry = {
  saturday: "21:00:00",
  sunday: null,
  monday: null,
  tuesday: null,
  wednesday: null,
  thursday: null,
  friday: null,
  version: 3,
};

function mapHandlers(extra: Record<string, Handler> = {}): Record<string, Handler> {
  return {
    ...signedInHandlers(staffUser),
    "GET /api/lockers": () => lockersPage(allLockers()),
    "GET /api/attendance/currently-inside": () => currentlyInsidePage([]),
    "GET /api/attendance/today-by-hour": () => todayByHour(),
    "GET /api/last-entry": () => json(200, saturdayNinePm),
    ...extra,
  };
}

async function openFreeLocker(number: string) {
  fireEvent.click(await screen.findByRole("button", { name: new RegExp(`^کمد ${number}،`) }));
  return screen.findByRole("dialog");
}

describe("LockersPage, last entry", () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  function at(utc: string) {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    vi.setSystemTime(new Date(utc));
  }

  it("Map_AfterTodaysLastEntry_SaysEntryIsClosedInRed", async () => {
    at("2026-12-12T17:31:00Z"); // 21:01 in Tehran
    mockApi(mapHandlers());
    renderApp("/", { session: session() });

    const closed = await screen.findByText(/آخرین ورود امروز ساعت ۲۱:۰۰ بود/);
    expect(closed.closest("[role='alert']")).toHaveTextContent("ورود بسته است:");
    expect(closed).toHaveTextContent("خروج و تسویه باز است.");
  });

  it("FreeLocker_AfterTodaysLastEntry_ShowsTheRedBoxInsteadOfTheSearch", async () => {
    at("2026-12-12T17:31:00Z");
    mockApi(mapHandlers());
    renderApp("/", { session: session() });

    const dialog = await openFreeLocker("۱");

    const box = within(dialog).getByRole("alert");
    expect(box).toHaveTextContent("ورود بسته است");
    expect(box).toHaveTextContent("آخرین ورود امروز (شنبه) ساعت ۲۱:۰۰ بود.");
    expect(box).toHaveTextContent("نه ورود عادی، نه فقط هوازی و نه مهمان");
    expect(box).toHaveTextContent("خروج، تسویه، بوفه، هوازی و بقیهٔ کارها مثل همیشه باز است.");
    expect(within(dialog).queryByRole("searchbox")).not.toBeInTheDocument();
    expect(within(dialog).queryByRole("button", { name: "ورود مهمان" })).not.toBeInTheDocument();
    // The locker itself can still be taken out of service: that is not an entry.
    expect(
      within(dialog).getByRole("button", { name: "خارج از سرویس کردن این کمد" }),
    ).toBeInTheDocument();
  });

  it("FreeLocker_DuringTheLastEntryMinute_StillOffersTheSearch", async () => {
    at("2026-12-12T17:30:30Z"); // 21:00:30 in Tehran
    mockApi(mapHandlers());
    renderApp("/", { session: session() });

    const dialog = await openFreeLocker("۱");

    expect(
      within(dialog).getByRole("searchbox", { name: "نام یا شماره موبایل" }),
    ).toBeInTheDocument();
    expect(screen.queryByText(/ورود بسته است/)).not.toBeInTheDocument();
  });

  it("FreeLocker_ADayWithNoLimit_NeverSaysClosed", async () => {
    at("2026-12-13T19:30:00Z"); // Sunday 23:00 in Tehran; Sunday is off
    mockApi(mapHandlers());
    renderApp("/", { session: session() });

    const dialog = await openFreeLocker("۱");

    expect(
      within(dialog).getByRole("searchbox", { name: "نام یا شماره موبایل" }),
    ).toBeInTheDocument();
  });

  it("CheckIn_RefusedByTheServerAfterTheLastEntry_SaysEntryIsClosed", async () => {
    // The desk's clock still said 21:00 when the box opened; the API is the one that decides.
    at("2026-12-12T17:30:30Z");
    mockApi(
      mapHandlers({
        "GET /api/members": () => membersPage([reza]),
        [`GET /api/members/${reza.id}/subscriptions`]: () =>
          subscriptionsPage([activeSubscription]),
        [`POST /api/members/${reza.id}/attendance/check-in`]: () =>
          problem(422, "Attendance.AfterLastEntry"),
      }),
    );
    renderApp("/", { session: session() });
    const dialog = await openFreeLocker("۱");

    fireEvent.change(within(dialog).getByRole("searchbox", { name: "نام یا شماره موبایل" }), {
      target: { value: "رضا" },
    });
    fireEvent.click(await within(dialog).findByRole("button", { name: new RegExp(reza.fullName) }));
    fireEvent.click(await within(dialog).findByRole("button", { name: "بله، ورود ثبت شود" }));

    await waitFor(() =>
      expect(within(dialog).getByRole("alert")).toHaveTextContent(
        /ورود بسته است: ساعت آخرین ورود امروز گذشته/,
      ),
    );
  });

  it("Map_WithoutTheTimes_SaysNothing", async () => {
    // The times could not be read: the map works as before, and the API still refuses a late entry.
    at("2026-12-12T17:31:00Z");
    mockApi(mapHandlers({ "GET /api/last-entry": () => problem(500, "Server.Unexpected") }));
    renderApp("/", { session: session() });

    const dialog = await openFreeLocker("۱");

    expect(
      within(dialog).getByRole("searchbox", { name: "نام یا شماره موبایل" }),
    ).toBeInTheDocument();
  });
});
