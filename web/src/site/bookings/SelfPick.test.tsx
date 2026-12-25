import { fireEvent, screen, within } from "@testing-library/react";

import { json, mockApi } from "@/test/mockApi";

import { emptyHome, renderSite, siteAccess, trainer } from "../test/renderSite";

// A Saturday: 1405/08/09.
const today = "2026-10-31";
const memberId = "0199a000-0000-7000-8000-000000000301";
const requestId = "0199a000-0000-7000-8000-000000000501";
const trainerOnly = { member: null, trainer };

const saturday13 = { day: "Saturday", start: "13:00:00", end: "14:00:00" };
const saturday14 = { day: "Saturday", start: "14:00:00", end: "15:00:00" };
const monday13 = { day: "Monday", start: "13:00:00", end: "14:00:00" };
const wednesday13 = { day: "Wednesday", start: "13:00:00", end: "14:00:00" };

const choices = [
  { ...saturday13, full: false },
  { ...saturday14, full: false },
  { ...monday13, full: true },
  { ...wednesday13, full: false },
];

const waiting = { id: requestId, requestedOn: today, slots: [saturday13] };

function mine(selfPick: Record<string, unknown> = {}, schedule: unknown = null) {
  return {
    today,
    trainerName: trainer.fullName,
    schedule,
    sessions: [],
    openings: [],
    selfPick: {
      perWeek: 2,
      periodOver: false,
      endsOn: "2026-12-20",
      choices,
      waiting: null,
      declined: false,
      ...selfPick,
    },
  };
}

async function bodyOf(request: Request) {
  return (await request.json()) as unknown;
}

function card(heading: string) {
  return screen.findByRole("heading", { name: heading }).then((found) => {
    const element = found.closest<HTMLElement>("[data-slot='card']");
    if (element === null) {
      throw new Error(`«${heading}» is not inside a card`);
    }
    return within(element);
  });
}

const cell = (name: string) => screen.getByRole("button", { name });

describe("the student picks their sessions (15.6d)", () => {
  it("Pick_Grid_ShowsOnlyTheDaysWithSessionsAndAFullOneCannotBePicked", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine()),
    });
    renderSite("/sessions", { access: siteAccess() });

    const pick = await card("برنامه‌تان را بچینید");
    expect(
      screen.getByText("هنوز برنامهٔ ثابتی ندارید؛ آن را در کارت پایین خودتان بچینید."),
    ).toBeInTheDocument();
    expect(pick.getByText(/تا ۲ سانس در هفته، روزی یکی/)).toBeInTheDocument();
    expect(pick.getByText(/تا ۱۴۰۵\/۰۹\/۲۹ هر هفته تکرار می‌شود/)).toBeInTheDocument();
    expect(pick.getAllByRole("columnheader").map((header) => header.textContent)).toEqual([
      "ساعت",
      "شنبه",
      "دوشنبه",
      "چهارشنبه",
    ]);
    expect(pick.getAllByRole("rowheader")).toHaveLength(2);
    expect(cell("دوشنبه ۱۳:۰۰ تا ۱۴:۰۰، پر")).toBeDisabled();
    expect(cell("دوشنبه ۱۳:۰۰ تا ۱۴:۰۰، پر")).toHaveTextContent("پر");
    expect(pick.getByRole("button", { name: "ارسال برای مربی" })).toBeDisabled();
  });

  it("Pick_TwoDays_SendsThemInTheWeeksOrder", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine()),
      "POST /api/site/me/sessions/schedule-request": () => json(200, mine({ waiting })),
    });
    renderSite("/sessions", { access: siteAccess() });

    const pick = await card("برنامه‌تان را بچینید");
    fireEvent.click(cell("چهارشنبه ۱۳:۰۰ تا ۱۴:۰۰"));
    fireEvent.click(cell("شنبه ۱۳:۰۰ تا ۱۴:۰۰"));
    // Another time on a day already picked moves that day's pick.
    fireEvent.click(cell("شنبه ۱۴:۰۰ تا ۱۵:۰۰"));
    expect(cell("شنبه ۱۳:۰۰ تا ۱۴:۰۰")).toHaveAttribute("aria-pressed", "false");
    expect(cell("شنبه ۱۴:۰۰ تا ۱۵:۰۰")).toHaveAttribute("aria-pressed", "true");
    expect(pick.getByText("۲ از ۲ سانس در هفته")).toBeInTheDocument();
    fireEvent.click(pick.getByRole("button", { name: "ارسال برای مربی" }));

    expect(await pick.findByText("در انتظار تأیید مربی")).toBeInTheDocument();
    const [sent] = api.requestsTo("POST", "/api/site/me/sessions/schedule-request");
    expect(await bodyOf(sent!)).toEqual({ slots: [saturday14, wednesday13] });
  });

  it("Pick_CapReached_AnotherDayCannotBePickedButTheSameDayMoves", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine({ perWeek: 1 })),
    });
    renderSite("/sessions", { access: siteAccess() });

    await card("برنامه‌تان را بچینید");
    fireEvent.click(cell("شنبه ۱۳:۰۰ تا ۱۴:۰۰"));

    expect(cell("چهارشنبه ۱۳:۰۰ تا ۱۴:۰۰")).toBeDisabled();
    expect(cell("شنبه ۱۴:۰۰ تا ۱۵:۰۰")).toBeEnabled();
  });

  it("Pick_StartsFromTheProgramLeavingOutAFullSession", async () => {
    const program = { startsOn: "2026-10-24", endsOn: "2026-12-18", slots: [saturday13, monday13] };
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine({}, program)),
    });
    renderSite("/sessions", { access: siteAccess() });

    await card("برنامه‌تان را بچینید");
    expect(cell("شنبه ۱۳:۰۰ تا ۱۴:۰۰")).toHaveAttribute("aria-pressed", "true");
    expect(cell("دوشنبه ۱۳:۰۰ تا ۱۴:۰۰، پر")).toHaveAttribute("aria-pressed", "false");
  });

  it("Pick_ProgramEndsBeforeThePeriod_CanBeSentAsItIs", async () => {
    // After a «تمدید» the program still ends on the old last day: sending it again carries it on.
    const program = {
      startsOn: "2026-10-24",
      endsOn: "2026-12-18",
      slots: [saturday13, wednesday13],
    };
    const api = mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine({}, program)),
      "POST /api/site/me/sessions/schedule-request": () => json(200, mine({ waiting }, program)),
    });
    renderSite("/sessions", { access: siteAccess() });

    const pick = await card("برنامه‌تان را بچینید");
    const send = pick.getByRole("button", { name: "ارسال برای مربی" });
    expect(send).toBeEnabled();
    fireEvent.click(send);

    expect(await pick.findByText("در انتظار تأیید مربی")).toBeInTheDocument();
    const [sent] = api.requestsTo("POST", "/api/site/me/sessions/schedule-request");
    expect(await bodyOf(sent!)).toEqual({ slots: [saturday13, wednesday13] });
  });

  it("Pick_ProgramRunsToThePeriodsEnd_TheSameIsNotSentAgain", async () => {
    const program = { startsOn: "2026-10-24", endsOn: "2026-12-20", slots: [saturday13] };
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine({}, program)),
    });
    renderSite("/sessions", { access: siteAccess() });

    const pick = await card("برنامه‌تان را بچینید");
    expect(pick.getByRole("button", { name: "ارسال برای مربی" })).toBeDisabled();
    fireEvent.click(cell("چهارشنبه ۱۳:۰۰ تا ۱۴:۰۰"));
    expect(pick.getByRole("button", { name: "ارسال برای مربی" })).toBeEnabled();
  });

  it("Pick_Waiting_SaysSoCanBeChangedOrCancelled", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine({ waiting })),
      "POST /api/site/me/sessions/schedule-request/cancel": () => json(200, mine()),
    });
    renderSite("/sessions", { access: siteAccess() });

    const pick = await card("برنامه‌تان را بچینید");
    expect(pick.getByText("در انتظار تأیید مربی")).toBeInTheDocument();
    expect(
      pick.getByText("جایتان در این سانس‌ها تا پاسخ مربی نگه داشته می‌شود."),
    ).toBeInTheDocument();
    expect(pick.getByRole("list", { name: "سانس‌های فرستاده" })).toHaveTextContent(
      "شنبه ۱۳:۰۰ تا ۱۴:۰۰",
    );
    expect(pick.queryByRole("table")).not.toBeInTheDocument();

    fireEvent.click(pick.getByRole("button", { name: "تغییر انتخاب" }));
    expect(cell("شنبه ۱۳:۰۰ تا ۱۴:۰۰")).toHaveAttribute("aria-pressed", "true");
    expect(pick.getByRole("button", { name: "ارسال برای مربی" })).toBeDisabled();
    fireEvent.click(pick.getByRole("button", { name: "انصراف" }));

    fireEvent.click(pick.getByRole("button", { name: "لغو درخواست" }));
    expect(await pick.findByRole("table")).toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/site/me/sessions/schedule-request/cancel")).toHaveLength(1);
  });

  it("Pick_Declined_SaysSoAndCanBePickedAgain", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine({ declined: true })),
    });
    renderSite("/sessions", { access: siteAccess() });

    const pick = await card("برنامه‌تان را بچینید");
    expect(
      pick.getByText("مربی برنامه‌تان را تأیید نکرد؛ می‌توانید دوباره بچینید."),
    ).toBeInTheDocument();
    expect(pick.getByRole("table")).toBeInTheDocument();
  });

  it("Pick_PeriodOver_NoGridUntilRenewed", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine({ periodOver: true, endsOn: null })),
    });
    renderSite("/sessions", { access: siteAccess() });

    const pick = await card("برنامه‌تان را بچینید");
    expect(pick.getByText(/دورهٔ مربی‌گری‌تان تمام شده است/)).toBeInTheDocument();
    expect(pick.queryByRole("table")).not.toBeInTheDocument();
  });

  it("Pick_NotAllowed_NoCard", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, { ...mine(), selfPick: null }),
    });
    renderSite("/sessions", { access: siteAccess() });

    await screen.findByRole("heading", { name: "برنامهٔ ثابت" });
    expect(screen.queryByRole("heading", { name: "برنامه‌تان را بچینید" })).not.toBeInTheDocument();
  });

  it("Home_Allowed_SaysSoWithTheWayToTheGrid", async () => {
    mockApi({
      ...emptyHome,
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/sessions": () => json(200, mine()),
    });
    renderSite("/", { access: siteAccess() });

    expect(
      await screen.findByText("مربی‌تان اجازه داده سانس‌هایتان را خودتان بچینید."),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "چیدن برنامه" })).toHaveAttribute("href", "/sessions");
    expect(
      screen.queryByText("مربی‌تان هنوز برنامهٔ سانسی برایتان نچیده است."),
    ).not.toBeInTheDocument();
  });
});

const schedulePath = `/api/site/coaching/students/${memberId}/schedule`;
const selfPickPath = `${schedulePath}/self-pick`;
const acceptPath = `/api/site/coaching/schedule-requests/${requestId}/accept`;
const declinePath = `/api/site/coaching/schedule-requests/${requestId}/decline`;

function student(extra: Record<string, unknown> = {}) {
  return {
    today,
    lastDay: "2027-01-22",
    memberId,
    fullName: "سارا احمدی",
    periodEndsOn: "2026-12-20",
    schedule: null,
    sessions: [],
    selfPickPerWeek: null,
    scheduleRequest: null,
    ...extra,
  };
}

const noStudents = { requests: [], renewalRequests: [], students: [], scheduleRequests: [] };

describe("the trainer lets a student pick and answers (15.6d)", () => {
  it("Allow_StartsAtThreeAndSendsTheNumberPicked", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${schedulePath}`]: () => json(200, student()),
      [`PUT ${selfPickPath}`]: () => json(200, student({ selfPickPerWeek: 4 })),
    });
    renderSite(`/students/${memberId}`, { access: siteAccess(trainerOnly) });

    const self = await card("برنامه‌چینی شاگرد");
    fireEvent.click(self.getByRole("button", { name: "اجازه دادن" }));
    const counts = within(self.getByRole("group", { name: "حداکثر سانس در هفته" }));
    expect(counts.getByRole("button", { name: "۳" })).toHaveAttribute("aria-pressed", "true");
    fireEvent.click(counts.getByRole("button", { name: "۴" }));
    fireEvent.click(self.getByRole("button", { name: "ذخیره" }));

    expect(await self.findByText(/تا ۴ سانس در هفته/)).toBeInTheDocument();
    const [sent] = api.requestsTo("PUT", selfPickPath);
    expect(await bodyOf(sent!)).toEqual({ perWeek: 4 });
  });

  it("Allow_NoPeriod_AsksForThePeriodFirst", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${schedulePath}`]: () => json(200, student({ periodEndsOn: null })),
    });
    renderSite(`/students/${memberId}`, { access: siteAccess(trainerOnly) });

    const self = await card("برنامه‌چینی شاگرد");
    expect(self.getByText("برای این کار اول دورهٔ مربی‌گری را مشخص کنید.")).toBeInTheDocument();
    expect(self.queryByRole("button", { name: "اجازه دادن" })).not.toBeInTheDocument();
  });

  it("Stop_WithAPickWaiting_AsksFirstThenSendsNothingToKeep", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${schedulePath}`]: () =>
        json(200, student({ selfPickPerWeek: 2, scheduleRequest: waiting })),
      [`PUT ${selfPickPath}`]: () => json(200, student()),
    });
    renderSite(`/students/${memberId}`, { access: siteAccess(trainerOnly) });

    const self = await card("برنامه‌چینی شاگرد");
    fireEvent.click(self.getByRole("button", { name: "برداشتن اجازه" }));
    const dialog = within(await screen.findByRole("dialog", { name: "برداشتن اجازه" }));
    expect(dialog.getByText(/منتظر تأیید است بسته می‌شود/)).toBeInTheDocument();
    fireEvent.click(dialog.getByRole("button", { name: "برداشتن اجازه" }));

    expect(await self.findByRole("button", { name: "اجازه دادن" })).toBeInTheDocument();
    const [sent] = api.requestsTo("PUT", selfPickPath);
    expect(await bodyOf(sent!)).toEqual({ perWeek: null });
  });

  it("Accept_CapacityLoweredMeanwhile_NamesTheDateAndKeepsThePick", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${schedulePath}`]: () =>
        json(200, student({ selfPickPerWeek: 2, scheduleRequest: waiting })),
      [`POST ${acceptPath}`]: () =>
        json(200, {
          sessions: 0,
          full: [{ date: "2026-11-07", start: "13:00:00", end: "14:00:00", waiting: 0 }],
        }),
    });
    renderSite(`/students/${memberId}`, { access: siteAccess(trainerOnly) });

    const self = await card("برنامه‌چینی شاگرد");
    expect(self.getByRole("list", { name: "سانس‌های انتخاب‌شده" })).toHaveTextContent(
      "شنبه ۱۳:۰۰ تا ۱۴:۰۰",
    );
    fireEvent.click(self.getByRole("button", { name: "تأیید" }));

    const full = await self.findByRole("list", { name: "سانس‌های پر" });
    expect(full).toHaveTextContent("شنبه ۱۶ آبان، ۱۳:۰۰ تا ۱۴:۰۰");
    expect(
      self.getByText("ظرفیت آن سانس‌ها را بیشتر کنید یا این درخواست را رد کنید."),
    ).toBeInTheDocument();
    expect(api.requestsTo("POST", acceptPath)).toHaveLength(1);
  });

  it("Accept_PeriodOver_WaitsForRenewal", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      [`GET ${schedulePath}`]: () =>
        json(
          200,
          student({ periodEndsOn: "2026-10-30", selfPickPerWeek: 2, scheduleRequest: waiting }),
        ),
    });
    renderSite(`/students/${memberId}`, { access: siteAccess(trainerOnly) });

    const self = await card("برنامه‌چینی شاگرد");
    expect(self.getByText(/برای تأیید، اول دوره را تمدید کنید/)).toBeInTheDocument();
    expect(self.getByRole("button", { name: "تأیید" })).toBeDisabled();
    expect(self.getByRole("button", { name: "رد" })).toBeEnabled();
  });

  it("Requests_APickWaiting_IsCountedAndCanBeDeclined", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () =>
        json(200, {
          ...noStudents,
          scheduleRequests: [
            {
              memberId,
              fullName: "سارا احمدی",
              phoneNumber: "+989121112233",
              request: waiting,
            },
          ],
        }),
      [`POST ${declinePath}`]: () => json(200, noStudents),
    });
    renderSite("/", { access: siteAccess(trainerOnly) });

    const requests = await card("درخواست‌ها (۱)");
    expect(requests.getByText(/برنامهٔ سانس‌هایش را چیده است/)).toBeInTheDocument();
    expect(requests.getByRole("button", { name: "تأیید" })).toBeEnabled();
    fireEvent.click(requests.getByRole("button", { name: "رد" }));

    await vi.waitFor(() => expect(api.requestsTo("POST", declinePath)).toHaveLength(1));
  });
});
