import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { gymToday } from "@/lib/format";
import { json, mockApi } from "@/test/mockApi";

import { monthOf, shiftMonth } from "../attendance/labels";
import { emptyHome, renderSite, siteAccess, trainer } from "../test/renderSite";
import { addDays } from "../timetable/labels";

/*
 * «برترهای ماه» (BUSINESS_RULES.md §15 *The month's top students*, roadmap 15.7t): the filter in
 * «شاگردان من» showing the trainer's top three of a Jalali month, and the member's card «شاگرد برتر
 * ماه» on the home until «دیدم».
 */

const trainerOnly = { member: null, trainer };
const topPath = "/api/site/coaching/top-students";
const aliId = "0199a000-0000-7000-8000-000000000701";
const saraId = "0199a000-0000-7000-8000-000000000702";
const minaId = "0199a000-0000-7000-8000-000000000703";

const studentsResponse = {
  requests: [],
  renewalRequests: [],
  scheduleRequests: [],
  periodSoonDays: 7,
  students: [
    {
      memberId: aliId,
      fullName: "علی کریمی",
      phoneNumber: "+989121234561",
      since: "2026-10-01",
      isActive: true,
      periodEndsOn: addDays(gymToday(), 20),
      movedToPastOn: null,
    },
  ],
};

function top(overrides: object = {}) {
  const month = monthOf(gymToday());
  return {
    year: month.year,
    month: month.month,
    isOver: false,
    announced: false,
    students: [
      {
        memberId: aliId,
        fullName: "علی کریمی",
        place: 1,
        sessions: 13,
        onTime: 12,
        percent: 92,
        isStudent: true,
      },
      {
        memberId: saraId,
        fullName: "سارا احمدی",
        place: 2,
        sessions: 12,
        onTime: 10,
        percent: 83,
        isStudent: true,
      },
      {
        memberId: minaId,
        fullName: "مینا رضایی",
        place: 3,
        sessions: 10,
        onTime: 8,
        percent: 80,
        isStudent: false,
      },
    ],
    ...overrides,
  };
}

function trainerMocks(answer: (year: number, month: number) => object) {
  return mockApi({
    "GET /api/site/me": () => json(200, trainerOnly),
    "GET /api/site/coaching/students": () => json(200, studentsResponse),
    [`GET ${topPath}`]: (request) => {
      const query = new URL(request.url).searchParams;
      return json(200, answer(Number(query.get("year")), Number(query.get("month"))));
    },
  });
}

async function openFilter() {
  renderSite("/students", { access: siteAccess(trainerOnly) });
  fireEvent.click(await screen.findByRole("button", { name: "برترهای ماه" }));
}

describe("the trainer's «برترهای ماه»", () => {
  it("Filter_Pressed_ThisMonthsTopThreeInPlaceOfTheList", async () => {
    const api = trainerMocks(() => top());
    await openFilter();

    const list = within(await screen.findByRole("list", { name: "برترهای ماه" }));
    const rows = list.getAllByRole("listitem");
    expect(rows).toHaveLength(3);
    expect(rows[0]).toHaveTextContent("نفر اول");
    expect(rows[0]).toHaveTextContent("علی کریمی");
    expect(rows[0]).toHaveTextContent("۱۲ از ۱۳ سانس به‌موقع");
    expect(rows[0]).toHaveTextContent("۹۲٪");
    expect(rows[1]).toHaveTextContent("نفر دوم");
    expect(rows[2]).toHaveTextContent("نفر سوم");
    expect(screen.getByText("تا امروز؛ تا پایان ماه ممکن است عوض شود.")).toBeInTheDocument();

    // The list and its search box give their place to the filter.
    expect(screen.queryByRole("searchbox", { name: "جست‌وجوی شاگرد" })).not.toBeInTheDocument();
    expect(screen.queryByRole("list", { name: "شاگردان من" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "برترهای ماه" })).toHaveAttribute(
      "aria-pressed",
      "true",
    );

    const month = monthOf(gymToday());
    const asked = new URL(api.requestsTo("GET", topPath)[0]!.url).searchParams;
    expect([Number(asked.get("year")), Number(asked.get("month"))]).toEqual([
      month.year,
      month.month,
    ]);
  });

  it("Filter_StudentNow_NameOpensTheProfile_FormerStudent_PlainName", async () => {
    trainerMocks(() => top());
    await openFilter();

    const list = within(await screen.findByRole("list", { name: "برترهای ماه" }));
    expect(list.getByRole("link", { name: "علی کریمی" })).toHaveAttribute(
      "href",
      `/students/${aliId}/profile`,
    );
    expect(list.getByText("مینا رضایی")).toBeInTheDocument();
    expect(list.queryByRole("link", { name: "مینا رضایی" })).not.toBeInTheDocument();
  });

  it("Filter_MonthBeforeAnnounced_SaysItWasTold", async () => {
    const before = shiftMonth(monthOf(gymToday()), -1);
    trainerMocks((year, month) =>
      year === before.year && month === before.month
        ? top({ year, month, isOver: true, announced: true })
        : top(),
    );
    await openFilter();
    await screen.findByRole("list", { name: "برترهای ماه" });

    fireEvent.click(screen.getByRole("button", { name: "ماه قبل" }));

    expect(await screen.findByText("به شاگردان اعلام شد.")).toBeInTheDocument();
    expect(screen.queryByText("تا امروز؛ تا پایان ماه ممکن است عوض شود.")).not.toBeInTheDocument();
  });

  it("Filter_NobodyWithEightSessions_SaysSo", async () => {
    trainerMocks(() => top({ students: [] }));
    await openFilter();

    expect(
      await screen.findByText("هنوز شاگردی در این ماه ۸ سانس نداشته است."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("list", { name: "برترهای ماه" })).not.toBeInTheDocument();
  });

  it("Filter_TwoEqualFirsts_BothFirst", async () => {
    trainerMocks(() =>
      top({
        students: [
          {
            memberId: aliId,
            fullName: "علی کریمی",
            place: 1,
            sessions: 12,
            onTime: 12,
            percent: 100,
            isStudent: true,
          },
          {
            memberId: saraId,
            fullName: "سارا احمدی",
            place: 1,
            sessions: 12,
            onTime: 12,
            percent: 100,
            isStudent: true,
          },
          {
            memberId: minaId,
            fullName: "مینا رضایی",
            place: 3,
            sessions: 12,
            onTime: 10,
            percent: 83,
            isStudent: true,
          },
        ],
      }),
    );
    await openFilter();

    const rows = within(await screen.findByRole("list", { name: "برترهای ماه" })).getAllByRole(
      "listitem",
    );
    expect(rows.map((row) => row.textContent?.includes("نفر اول"))).toEqual([true, true, false]);
    expect(rows[2]).toHaveTextContent("نفر سوم");
  });

  it("Filter_PressedAgain_TheListComesBack", async () => {
    trainerMocks(() => top());
    await openFilter();
    await screen.findByRole("list", { name: "برترهای ماه" });

    fireEvent.click(screen.getByRole("button", { name: "برترهای ماه" }));

    expect(await screen.findByRole("list", { name: "شاگردان من" })).toBeInTheDocument();
    expect(screen.getByRole("searchbox", { name: "جست‌وجوی شاگرد" })).toBeInTheDocument();
  });

  it("InactiveStudents_NoFilter", async () => {
    trainerMocks(() => top());
    renderSite("/students/inactive", { access: siteAccess(trainerOnly) });

    expect(await screen.findByRole("heading", { level: 1 })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "برترهای ماه" })).not.toBeInTheDocument();
  });
});

const topPlace = {
  id: "0199a000-0000-7000-8000-000000000801",
  year: 1405,
  month: 9,
  place: 1,
  percent: 92,
  trainerName: "رضا کریمی",
};

describe("the member's «شاگرد برتر ماه»", () => {
  it("Home_TopPlace_SaysTheMonthPlaceTrainerAndShare", async () => {
    mockApi({
      ...emptyHome,
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/coaching/my-top-places": () => json(200, { items: [topPlace] }),
    });
    renderSite("/", { access: siteAccess() });

    const list = within(await screen.findByRole("list", { name: "شاگرد برتر ماه" }));
    expect(list.getByRole("listitem")).toHaveTextContent(
      "تبریک! در آذر ۱۴۰۵ نفر اول شاگردان رضا کریمی بودید؛ ۹۲٪ سانس‌ها را به‌موقع آمدید.",
    );
  });

  it("Home_Seen_SendsTheIdsAndTheCardGoes", async () => {
    const api = mockApi({
      ...emptyHome,
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/coaching/my-top-places": () => json(200, { items: [topPlace] }),
      "POST /api/site/coaching/my-top-places/seen": () => json(200, { items: [] }),
    });
    renderSite("/", { access: siteAccess() });
    await screen.findByRole("list", { name: "شاگرد برتر ماه" });

    const card = screen
      .getByRole("heading", { name: "شاگرد برتر ماه" })
      .closest("[data-slot=card]");
    fireEvent.click(within(card as HTMLElement).getByRole("button", { name: "دیدم" }));

    await waitFor(() =>
      expect(screen.queryByRole("list", { name: "شاگرد برتر ماه" })).not.toBeInTheDocument(),
    );
    const sent = api.requestsTo("POST", "/api/site/coaching/my-top-places/seen");
    expect(sent).toHaveLength(1);
    expect(await sent[0]!.json()).toEqual({ ids: [topPlace.id] });
  });

  it("Home_NothingToTell_NoCard", async () => {
    mockApi({ ...emptyHome, "GET /api/site/me": () => json(200, siteAccess().me) });
    renderSite("/", { access: siteAccess() });

    await screen.findByRole("heading", { name: "اشتراک من" });
    expect(screen.queryByRole("heading", { name: "شاگرد برتر ماه" })).not.toBeInTheDocument();
  });
});
