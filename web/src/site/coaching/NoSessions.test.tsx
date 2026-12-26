import { fireEvent, screen, within } from "@testing-library/react";

import { gymToday } from "@/lib/format";
import { json, mockApi } from "@/test/mockApi";

import { emptyTimetable, renderSite, siteAccess, trainer } from "../test/renderSite";
import { addDays } from "../timetable/labels";

/*
 * «بدون سانس» in «شاگردان من» (BUSINESS_RULES.md §15 *«بدون سانس»*, roadmap 15.7u): the active
 * students with no «برنامهٔ ثابت», the rule their own page's «هنوز برنامهٔ ثابتی ندارد» uses.
 */

const trainerOnly = { member: null, trainer };
const memberId = "0199a000-0000-7000-8000-000000000101";
const studentsPath = "/api/site/coaching/students";
const schedulePath = `${studentsPath}/${memberId}/schedule`;

function studentRow(overrides: object) {
  return {
    memberId: crypto.randomUUID(),
    fullName: "علی محمدی",
    phoneNumber: "+989121234567",
    since: "2026-10-01",
    isActive: true,
    periodEndsOn: addDays(gymToday(), 20),
    movedToPastOn: null,
    scheduleEndsOn: null,
    ...overrides,
  };
}

function studentsResponse(students: object[]) {
  return { requests: [], renewalRequests: [], scheduleRequests: [], periodSoonDays: 7, students };
}

async function rowsOf(list: string) {
  return within(await screen.findByRole("list", { name: list })).getAllByRole("listitem");
}

describe("a student in no session", () => {
  it("Students_NoProgramOrOneThatIsOver_MarkedWithoutSessions", async () => {
    const now = gymToday();
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${studentsPath}`]: () =>
        json(
          200,
          studentsResponse([
            studentRow({ fullName: "الف هرگز" }),
            studentRow({ fullName: "ب دیروز", scheduleEndsOn: addDays(now, -1) }),
            studentRow({ fullName: "پ امروز", scheduleEndsOn: now }),
            studentRow({ fullName: "ت دارد", scheduleEndsOn: addDays(now, 20) }),
          ]),
        ),
    });
    renderSite("/students", { access: siteAccess(trainerOnly) });

    const rows = await rowsOf("شاگردان من");
    expect(rows).toHaveLength(4);
    expect(rows[0]).toHaveTextContent("بدون سانس");
    expect(rows[1]).toHaveTextContent("بدون سانس");
    // Its last date still counts, as on «برنامهٔ ثابت».
    expect(rows[2]).not.toHaveTextContent("بدون سانس");
    expect(rows[3]).not.toHaveTextContent("بدون سانس");
  });

  it("Students_PeriodEndingToo_BothMarks", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${studentsPath}`]: () =>
        json(200, studentsResponse([studentRow({ periodEndsOn: addDays(gymToday(), 4) })])),
    });
    renderSite("/students", { access: siteAccess(trainerOnly) });

    const [row] = await rowsOf("شاگردان من");
    expect(row).toHaveTextContent("۵ روز");
    expect(row).toHaveTextContent("بدون سانس");
  });

  it("Students_PeriodNotGivenYet_NoMarkForThePeriod", async () => {
    // «بدون سانس» took the place of «دوره را مشخص کنید» in the list (the developer, 1405/10/06).
    const now = gymToday();
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${studentsPath}`]: () =>
        json(
          200,
          studentsResponse([
            studentRow({ fullName: "الف قدیمی", periodEndsOn: null }),
            studentRow({
              fullName: "ب قدیمی",
              periodEndsOn: null,
              scheduleEndsOn: addDays(now, 20),
            }),
          ]),
        ),
    });
    renderSite("/students", { access: siteAccess(trainerOnly) });

    const rows = await rowsOf("شاگردان من");
    expect(rows[0]).toHaveTextContent("بدون سانس");
    expect(rows[1]).not.toHaveTextContent("بدون سانس");
    rows.forEach((row) => expect(row).not.toHaveTextContent("دوره را مشخص کنید"));
  });

  it.each([
    ["/students/inactive", "شاگردان غیرفعال", null],
    ["/students/past", "شاگردان قبلی", -5],
  ])("%s_PeriodOver_NotMarked", async (url, list, movedDaysAgo) => {
    // A period that is over takes no program until «تمدید»: the mark would be on every row.
    const now = gymToday();
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${studentsPath}`]: () =>
        json(
          200,
          studentsResponse([
            studentRow({
              periodEndsOn: addDays(now, -10),
              movedToPastOn: movedDaysAgo === null ? null : addDays(now, movedDaysAgo),
            }),
          ]),
        ),
    });
    renderSite(url, { access: siteAccess(trainerOnly) });

    const [row] = await rowsOf(list);
    expect(row).toHaveTextContent("دوره تمام شد");
    expect(row).not.toHaveTextContent("بدون سانس");
  });

  it("EndProgram_BackToTheList_TheStudentIsMarked", async () => {
    const now = gymToday();
    let ended = false;
    const api = mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/timetable": () => json(200, emptyTimetable(now)),
      [`GET ${studentsPath}`]: () =>
        json(
          200,
          studentsResponse([
            studentRow({ memberId, scheduleEndsOn: ended ? null : addDays(now, 20) }),
          ]),
        ),
      [`GET ${schedulePath}`]: () => json(200, studentSchedule(now, !ended)),
      [`DELETE ${schedulePath}`]: () => {
        ended = true;
        return json(200, studentSchedule(now, false));
      },
    });
    renderSite("/students", { access: siteAccess(trainerOnly) });
    expect((await rowsOf("شاگردان من"))[0]).not.toHaveTextContent("بدون سانس");

    fireEvent.click(screen.getByRole("link", { name: "برنامهٔ ثابت علی محمدی" }));
    fireEvent.click(await screen.findByRole("button", { name: "پایان برنامه" }));
    const confirm = await screen.findByRole("dialog", { name: "پایان برنامه" });
    fireEvent.click(within(confirm).getByRole("button", { name: "پایان برنامه" }));
    expect(await screen.findByText(/هنوز برنامهٔ ثابتی ندارد/)).toBeInTheDocument();
    expect(api.requestsTo("DELETE", schedulePath)).toHaveLength(1);

    fireEvent.click(screen.getByRole("link", { name: "بازگشت" }));

    expect(await screen.findByText("بدون سانس")).toBeInTheDocument();
  });
});

/** The student's «برنامهٔ ثابت» page, with a program of Saturdays or none. */
function studentSchedule(today: string, hasProgram: boolean) {
  return {
    today,
    lastDay: addDays(today, 83),
    memberId,
    fullName: "علی محمدی",
    periodEndsOn: addDays(today, 20),
    schedule: hasProgram
      ? {
          startsOn: today,
          endsOn: addDays(today, 20),
          slots: [{ day: "Saturday", start: "13:00:00", end: "14:00:00" }],
        }
      : null,
    sessions: [],
    selfPickPerWeek: null,
    scheduleRequest: null,
  };
}
