import { fireEvent, screen, within } from "@testing-library/react";

import { json, mockApi, problem } from "@/test/mockApi";

import { activeMember, emptyHome, renderSite, siteAccess, trainer } from "../test/renderSite";

/** Without a title or a photo, as a trainer whose card the Owner has not filled in yet. */
const noCard = { title: null, experienceYears: null, photoId: null };
const reza = {
  trainerId: "0199a000-0000-7000-8000-000000000201",
  fullName: "رضا کریمی",
  ...noCard,
};
const sara = {
  trainerId: "0199a000-0000-7000-8000-000000000202",
  fullName: "سارا احمدی",
  ...noCard,
};
const mina = {
  trainerId: "0199a000-0000-7000-8000-000000000203",
  fullName: "مینا رضایی",
  ...noCard,
};

const changing = {
  trainer: { ...reza, since: "2026-10-20" },
  request: {
    requestId: "0199a000-0000-7000-8000-000000000301",
    ...sara,
    requestedOn: "2026-10-29",
  },
};

function row(name: string) {
  const item = screen.getByText(name).closest("li");
  if (item === null) {
    throw new Error(`${name} is not on the list`);
  }
  return within(item);
}

describe("TrainersPage", () => {
  it("Trainers_TrainerWhoIsAlsoAMember_GoesHome", async () => {
    // 15.7r: a trainer picks no trainer, even by typing the address.
    const both = { member: activeMember, trainer };
    const api = mockApi({ ...emptyHome, "GET /api/site/me": () => json(200, both) });

    renderSite("/trainers", { access: siteAccess(both) });

    expect(await screen.findByRole("heading", { name: "شاگردان من" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "انتخاب مربی" })).not.toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/site/coaching/my-trainer/request")).toHaveLength(0);
  });

  it("Trainers_ChangingTrainer_MarksTheTrainerAndTheOneAsked", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/coaching/trainers": () => json(200, [reza, sara, mina]),
      "GET /api/site/coaching/my-trainer": () => json(200, changing),
    });

    renderSite("/trainers", { access: siteAccess() });

    await screen.findByRole("list", { name: "مربیان" });
    expect(row("رضا کریمی").getByText("مربی شما")).toBeInTheDocument();
    expect(row("سارا احمدی").getByText("در انتظار پاسخ")).toBeInTheDocument();
    expect(row("مینا رضایی").getByRole("button", { name: "انتخاب این مربی" })).toBeEnabled();
    expect(
      screen.getByText("تا پذیرفتن مربی تازه، رضا کریمی مربی شما می‌ماند."),
    ).toBeInTheDocument();
  });

  it("Trainers_Pick_SendsTheRequestAndReturnsHome", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/coaching/trainers": () => json(200, [reza, mina]),
      "GET /api/site/coaching/my-trainer": () => json(200, { trainer: null, request: null }),
      "POST /api/site/coaching/my-trainer/request": () =>
        json(200, {
          trainer: null,
          request: {
            requestId: "0199a000-0000-7000-8000-000000000302",
            ...mina,
            requestedOn: "2026-10-29",
          },
        }),
    });
    renderSite("/trainers", { access: siteAccess() });
    await screen.findByRole("list", { name: "مربیان" });

    fireEvent.click(row("مینا رضایی").getByRole("button", { name: "انتخاب این مربی" }));

    expect(await screen.findByRole("heading", { name: "مربی من" })).toBeInTheDocument();
    expect(await screen.findByText(/در انتظار پاسخ است/)).toHaveTextContent("مینا رضایی");
    const [sent] = api.requestsTo("POST", "/api/site/coaching/my-trainer/request");
    expect(await sent!.json()).toEqual({ trainerId: mina.trainerId });
  });

  it("Trainers_FiveRequestsToday_SaysToTryTomorrow", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/coaching/trainers": () => json(200, [reza]),
      "GET /api/site/coaching/my-trainer": () => json(200, { trainer: null, request: null }),
      "POST /api/site/coaching/my-trainer/request": () =>
        problem(422, "Coaching.TooManyRequestsToday"),
    });
    renderSite("/trainers", { access: siteAccess() });
    await screen.findByRole("list", { name: "مربیان" });

    fireEvent.click(row("رضا کریمی").getByRole("button", { name: "انتخاب این مربی" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("فردا دوباره امتحان کنید");
    expect(screen.getByRole("heading", { name: "انتخاب مربی" })).toBeInTheDocument();
  });

  it("Trainers_DeactivatedMember_IsSentHome", async () => {
    const inactive = { member: { ...activeMember, isActive: false }, trainer: null };
    mockApi({
      "GET /api/site/me": () => json(200, inactive),
      "GET /api/site/coaching/trainers": () => problem(403, "Coaching.MemberInactive"),
      "GET /api/site/coaching/my-trainer": () => problem(403, "Coaching.MemberInactive"),
    });

    renderSite("/trainers", { access: siteAccess(inactive) });

    expect(await screen.findByRole("alert")).toHaveTextContent("عضویت شما در باشگاه غیرفعال است");
    expect(screen.queryByRole("heading", { name: "انتخاب مربی" })).not.toBeInTheDocument();
  });

  it("Trainers_WithACard_ShowsTheTitleAndThePhotoAndLinksToTheirPage", async () => {
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/coaching/trainers": () =>
        json(200, [{ ...reza, title: "مربی کلیستنیکس", photoId: "ph1" }, sara]),
      "GET /api/site/coaching/my-trainer": () => json(200, { trainer: null, request: null }),
    });

    renderSite("/trainers", { access: siteAccess() });

    await screen.findByRole("list", { name: "مربیان" });
    expect(row("رضا کریمی").getByText("مربی کلیستنیکس")).toBeInTheDocument();
    expect(row("رضا کریمی").getByRole("link", { name: "رضا کریمی" })).toHaveAttribute(
      "href",
      `/trainers/${reza.trainerId}`,
    );
    const photos = screen.getByRole("list", { name: "مربیان" }).querySelectorAll("img");
    expect([...photos].map((photo) => photo.getAttribute("src"))).toEqual([
      "/api/site/coaching/trainers/photos/ph1/small",
    ]);
  });
});
