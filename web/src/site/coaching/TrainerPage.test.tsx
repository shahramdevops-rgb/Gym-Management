import { fireEvent, screen } from "@testing-library/react";

import type { components } from "@/lib/api/schema";
import { json, mockApi, problem } from "@/test/mockApi";

import { activeMember, emptyHome, renderSite, siteAccess, trainer } from "../test/renderSite";

type TrainerCard = components["schemas"]["TrainerCardResponse"];

const id = "0199a000-0000-7000-8000-000000000201";

const kiavash: TrainerCard = {
  trainerId: id,
  fullName: "کیاوش رادور",
  title: "مربی کلیستنیکس",
  specialty: "بارفیکس و تعادل",
  experienceYears: 8,
  certificates: "مربیگری درجه ۲",
  photo: { id: "ph1", width: 1086, height: 1448 },
  hours: [
    { day: "Tuesday", stretches: [{ start: "16:00:00", end: "22:00:00" }] },
    {
      day: "Wednesday",
      stretches: [
        { start: "12:00:00", end: "15:00:00" },
        { start: "19:00:00", end: "22:00:00" },
      ],
    },
  ],
  activeStudents: 2,
};

const bare: TrainerCard = {
  ...kiavash,
  title: null,
  specialty: null,
  experienceYears: null,
  certificates: null,
  photo: null,
  hours: [],
  activeStudents: 0,
};

function open(card: TrainerCard, myTrainer: object = { trainer: null, request: null }) {
  const api = mockApi({
    ...emptyHome,
    "GET /api/site/me": () => json(200, siteAccess().me),
    [`GET /api/site/coaching/trainers/${id}`]: () => json(200, card),
    "GET /api/site/coaching/my-trainer": () => json(200, myTrainer),
    "POST /api/site/coaching/my-trainer/request": () => json(200, { trainer: null, request: null }),
  });
  renderSite(`/trainers/${id}`, { access: siteAccess() });
  return api;
}

describe("TrainerPage", () => {
  it("Trainer_AFullCard_ShowsThePhotoTheTextsTheHoursAndTheStudents", async () => {
    open(kiavash);

    expect(await screen.findByRole("heading", { name: "کیاوش رادور" })).toBeInTheDocument();
    expect(screen.getByAltText("عکس کیاوش رادور")).toHaveAttribute(
      "src",
      "/api/site/coaching/trainers/photos/ph1/large",
    );
    expect(screen.getByText("مربی کلیستنیکس")).toBeInTheDocument();
    expect(screen.getByText("بارفیکس و تعادل")).toBeInTheDocument();
    expect(screen.getByText("۸ سال")).toBeInTheDocument();
    expect(screen.getByText("مربیگری درجه ۲")).toBeInTheDocument();
    expect(screen.getByText("۱۶:۰۰ تا ۲۲:۰۰")).toBeInTheDocument();
    expect(screen.getByText("۱۲:۰۰ تا ۱۵:۰۰ و ۱۹:۰۰ تا ۲۲:۰۰")).toBeInTheDocument();
    expect(screen.getByText("۲ نفر")).toBeInTheDocument();
  });

  it("Trainer_AnEmptyCard_ShowsOnlyTheNameAndTheButton", async () => {
    open(bare);

    expect(await screen.findByRole("button", { name: "انتخاب این مربی" })).toBeEnabled();
    for (const label of ["تخصص", "سابقه", "مدرک‌ها", "حضور در باشگاه", "شاگرد فعال"]) {
      expect(screen.queryByText(label)).not.toBeInTheDocument();
    }
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
  });

  it("Trainer_Pick_SendsTheRequestAndReturnsHome", async () => {
    const api = open(kiavash);

    fireEvent.click(await screen.findByRole("button", { name: "انتخاب این مربی" }));

    expect(await screen.findByRole("heading", { name: "مربی من" })).toBeInTheDocument();
    const [request] = api.requestsTo("POST", "/api/site/coaching/my-trainer/request");
    expect(await request!.json()).toEqual({ trainerId: id });
  });

  it("Trainer_TheMembersOwn_IsMarkedInsteadOfPicked", async () => {
    open(kiavash, {
      trainer: {
        trainerId: id,
        fullName: "کیاوش رادور",
        phoneNumber: "+989351234567",
        since: "2026-10-20",
      },
      request: null,
    });

    expect(await screen.findByText("مربی شما")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "انتخاب این مربی" })).not.toBeInTheDocument();
  });

  it("Trainer_StoppedMeanwhile_SaysSo", async () => {
    const api = mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      [`GET /api/site/coaching/trainers/${id}`]: () => problem(404, "Trainers.NotFound"),
      "GET /api/site/coaching/my-trainer": () => json(200, { trainer: null, request: null }),
    });

    renderSite(`/trainers/${id}`, { access: siteAccess() });

    expect(await screen.findByRole("alert")).toHaveTextContent("مربی پیدا نشد.");
    // Said at once: the answer is not asked for a second time.
    expect(api.requestsTo("GET", `/api/site/coaching/trainers/${id}`)).toHaveLength(1);
  });

  it.each<[string, () => Response]>([
    [
      "DroppedRequest",
      () => {
        throw new TypeError("Failed to fetch");
      },
    ],
    ["ServerError", () => problem(500, "Unexpected")],
  ])("Trainer_A%s_IsAskedForOnceMore", async (_, firstAnswer) => {
    let asked = 0;
    mockApi({
      "GET /api/site/me": () => json(200, siteAccess().me),
      [`GET /api/site/coaching/trainers/${id}`]: () =>
        ++asked === 1 ? firstAnswer() : json(200, kiavash),
      "GET /api/site/coaching/my-trainer": () => json(200, { trainer: null, request: null }),
    });

    renderSite(`/trainers/${id}`, { access: siteAccess() });

    // The library waits a second before it asks again.
    expect(
      await screen.findByRole("heading", { name: "کیاوش رادور" }, { timeout: 3000 }),
    ).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(asked).toBe(2);
  });

  it("Trainer_AMemberWhoIsATrainer_GoesHome", async () => {
    const both = { member: activeMember, trainer };
    mockApi({
      ...emptyHome,
      "GET /api/site/me": () => json(200, both),
      [`GET /api/site/coaching/trainers/${id}`]: () => problem(422, "Coaching.TrainerCannotPick"),
    });

    renderSite(`/trainers/${id}`, { access: siteAccess(both) });

    expect(await screen.findByRole("heading", { name: "شاگردان من" })).toBeInTheDocument();
  });
});
