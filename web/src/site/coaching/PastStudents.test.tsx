import { fireEvent, screen, within } from "@testing-library/react";

import { gymToday } from "@/lib/format";
import { json, mockApi, problem } from "@/test/mockApi";

import { renderSite, siteAccess, trainer } from "../test/renderSite";
import { addDays } from "../timetable/labels";

/*
 * «شاگردان قبلی» (BUSINESS_RULES.md §15 *Past students*, roadmap 15.7s): «به قبلی‌ها» under an
 * inactive student's name moves them there, «بازگرداندن» takes them back, a card of their own on
 * the trainer's home under «شاگردان غیرفعال», and their profile marked «شاگرد قبلی».
 */

const trainerOnly = { member: null, trainer };
const minaId = "0199a000-0000-7000-8000-000000000111";
const rezaId = "0199a000-0000-7000-8000-000000000112";
const hamidId = "0199a000-0000-7000-8000-000000000113";
const pastPath = (memberId: string) => `/api/site/coaching/students/${memberId}/past`;

function studentRow(overrides: object) {
  return {
    memberId: crypto.randomUUID(),
    fullName: "علی محمدی",
    phoneNumber: "+989121234567",
    since: "2026-10-01",
    isActive: true,
    periodEndsOn: null,
    movedToPastOn: null,
    ...overrides,
  };
}

function studentsResponse(students: object[]) {
  return { requests: [], renewalRequests: [], scheduleRequests: [], periodSoonDays: 7, students };
}

/** One active student, two inactive ones (Mina and Reza), and one in «شاگردان قبلی» (Hamid). */
function students(movedMina = false, movedHamid = true) {
  const now = gymToday();
  return [
    studentRow({ fullName: "سارا فعال", periodEndsOn: addDays(now, 20) }),
    studentRow({
      memberId: minaId,
      fullName: "مینا تمام",
      periodEndsOn: addDays(now, -3),
      movedToPastOn: movedMina ? now : null,
    }),
    studentRow({ memberId: rezaId, fullName: "رضا تمام", periodEndsOn: addDays(now, -40) }),
    studentRow({
      memberId: hamidId,
      fullName: "حمید قبلی",
      periodEndsOn: addDays(now, -50),
      movedToPastOn: movedHamid ? addDays(now, -5) : null,
    }),
  ];
}

describe("past students", () => {
  it("Home_OnePast_CardRightUnderTheInactiveOnesWhichNoLongerCountIt", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () => json(200, studentsResponse(students())),
    });
    renderSite("/", { access: siteAccess(trainerOnly) });

    const inactiveCard = await screen.findByRole("link", { name: "شاگردان غیرفعال (۲)" });
    const pastCard = screen.getByRole("link", { name: "شاگردان قبلی (۱)" });
    expect(inactiveCard.nextElementSibling).toBe(pastCard);
    expect(screen.getByRole("link", { name: "شاگردان من (۱)" })).toBeInTheDocument();

    fireEvent.click(pastCard);

    expect(
      await screen.findByRole("heading", { name: "شاگردان قبلی (۱)", level: 1 }),
    ).toBeInTheDocument();
    const past = within(screen.getByRole("list", { name: "شاگردان قبلی" }));
    expect(past.getAllByRole("listitem")).toHaveLength(1);
    expect(past.getByText("حمید قبلی")).toBeInTheDocument();
    // Still the trainer's student: attendance and program open as for the others.
    expect(past.getByRole("link", { name: "حضور حمید قبلی" })).toBeInTheDocument();
    expect(past.getByRole("link", { name: "برنامهٔ ثابت حمید قبلی" })).toBeInTheDocument();
  });

  it("Home_NonePast_NoCard", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () => json(200, studentsResponse(students(false, false))),
    });
    renderSite("/", { access: siteAccess(trainerOnly) });

    expect(await screen.findByRole("link", { name: "شاگردان غیرفعال (۳)" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^شاگردان قبلی/ })).not.toBeInTheDocument();
  });

  it("InactiveStudents_MoveToPast_SendsAtOnceAndTheStudentLeavesThePage", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () => json(200, studentsResponse(students())),
      [`POST ${pastPath(minaId)}`]: () => json(200, studentsResponse(students(true))),
    });
    renderSite("/students/inactive", { access: siteAccess(trainerOnly) });
    const list = within(await screen.findByRole("list", { name: "شاگردان غیرفعال" }));

    // No question first: «بازگرداندن» undoes it.
    fireEvent.click(list.getByRole("button", { name: "انتقال مینا تمام به شاگردان قبلی" }));

    expect(
      await screen.findByRole("heading", { name: "شاگردان غیرفعال (۱)", level: 1 }),
    ).toBeInTheDocument();
    expect(screen.queryByText("مینا تمام")).not.toBeInTheDocument();
    expect(api.requestsTo("POST", pastPath(minaId))).toHaveLength(1);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("InactiveStudents_MoveRefused_ShowsTheErrorUnderTheName", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () => json(200, studentsResponse(students())),
      [`POST ${pastPath(rezaId)}`]: () => problem(422, "Coaching.StudentNotInactive"),
    });
    renderSite("/students/inactive", { access: siteAccess(trainerOnly) });
    const list = within(await screen.findByRole("list", { name: "شاگردان غیرفعال" }));

    fireEvent.click(list.getByRole("button", { name: "انتقال رضا تمام به شاگردان قبلی" }));

    expect(
      await screen.findByText(
        "فقط شاگردی که دورهٔ مربی‌گری‌اش تمام شده و تمدید نشده به شاگردان قبلی می‌رود.",
      ),
    ).toBeInTheDocument();
  });

  it("PastStudents_BringBack_SendsAndTheStudentGoesBackAmongTheInactive", async () => {
    let hamidPast = true;
    const api = mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () =>
        json(200, studentsResponse(students(false, hamidPast))),
      [`DELETE ${pastPath(hamidId)}`]: () => {
        hamidPast = false;
        return json(200, studentsResponse(students(false, false)));
      },
    });
    renderSite("/students/past", { access: siteAccess(trainerOnly) });
    const list = within(await screen.findByRole("list", { name: "شاگردان قبلی" }));

    fireEvent.click(list.getByRole("button", { name: "بازگرداندن حمید قبلی به شاگردان غیرفعال" }));

    expect(await screen.findByText("شاگرد قبلی ندارید.")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "شاگردان قبلی (۰)", level: 1 })).toBeVisible();
    expect(api.requestsTo("DELETE", pastPath(hamidId))).toHaveLength(1);

    // Back on the home, Hamid counts among the inactive again and the past card is gone.
    fireEvent.click(screen.getByRole("link", { name: "بازگشت" }));
    expect(await screen.findByRole("link", { name: "شاگردان غیرفعال (۳)" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^شاگردان قبلی/ })).not.toBeInTheDocument();
  });

  it("Students_Active_NoMoveButton", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () => json(200, studentsResponse(students())),
    });
    renderSite("/students", { access: siteAccess(trainerOnly) });
    await screen.findByRole("list", { name: "شاگردان من" });

    expect(screen.queryByRole("button", { name: /به شاگردان قبلی$/ })).not.toBeInTheDocument();
  });

  it("Profile_Past_MarkedAndBackGoesToThePastStudents", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () =>
        json(
          200,
          studentsResponse([
            studentRow({
              memberId: hamidId,
              fullName: "حمید قبلی",
              periodEndsOn: addDays(gymToday(), -50),
              movedToPastOn: addDays(gymToday(), -5),
            }),
          ]),
        ),
    });
    renderSite(`/students/${hamidId}/profile`, { access: siteAccess(trainerOnly) });

    expect(await screen.findByText("شاگرد قبلی")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("link", { name: "بازگشت" }));

    expect(
      await screen.findByRole("heading", { name: "شاگردان قبلی (۱)", level: 1 }),
    ).toBeInTheDocument();
  });

  it("Students_RenewedAfterBeingMoved_AmongTheActiveOnes", async () => {
    // A «تمدید» clears the mark on the server; a period that runs is active whatever it says.
    mockApi({
      "GET /api/site/me": () => json(200, trainerOnly),
      "GET /api/site/coaching/students": () =>
        json(
          200,
          studentsResponse([
            studentRow({
              fullName: "نرگس تمدید",
              periodEndsOn: addDays(gymToday(), 10),
              movedToPastOn: addDays(gymToday(), -2),
            }),
          ]),
        ),
    });
    renderSite("/", { access: siteAccess(trainerOnly) });

    expect(await screen.findByRole("link", { name: "شاگردان من (۱)" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^شاگردان قبلی/ })).not.toBeInTheDocument();
  });
});
