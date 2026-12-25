import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import type { Trainer } from "@/features/trainers/api";
import { formatDate, formatDateTime } from "@/lib/format";
import {
  json,
  mockApi,
  owner,
  problem,
  session,
  signedInHandlers,
  staffUser,
  type Handler,
} from "@/test/mockApi";
import { renderApp } from "@/test/renderApp";

const hamid: Trainer = {
  id: "0199a000-0000-7000-8000-0000000000c1",
  fullName: "حمید رستمی",
  phoneNumber: "+989121234567",
  isActive: true,
  periods: [
    { startedOn: "2026-03-01", endedOn: "2026-06-30" },
    { startedOn: "2026-10-01", endedOn: null },
  ],
  lastSignedInAt: "2026-10-27T15:10:00Z",
  version: 3,
  title: "مربی بدنسازی",
  specialty: "حجم و تفکیک",
  experienceYears: 12,
  certificates: null,
  photo: { id: "ph1", width: 1086, height: 1448 },
  activeStudents: 28,
};

const nazanin: Trainer = {
  id: "0199a000-0000-7000-8000-0000000000c2",
  fullName: "نازنین کاظمی",
  phoneNumber: "+989351112233",
  isActive: false,
  periods: [{ startedOn: "2026-05-01", endedOn: "2026-09-15" }],
  lastSignedInAt: null,
  version: 7,
  title: null,
  specialty: null,
  experienceYears: null,
  certificates: null,
  photo: null,
  activeStudents: 0,
};

function ownerWith(extra: Record<string, Handler> = {}) {
  return mockApi({
    ...signedInHandlers(owner),
    "GET /api/trainers": () => json(200, [hamid, nazanin]),
    ...extra,
  });
}

function boxOf(name: string) {
  return screen.getByRole("article", { name });
}

async function openEditOfHamid() {
  renderApp("/trainers", { session: session() });
  await screen.findByText("حمید رستمی");
  fireEvent.click(within(boxOf("حمید رستمی")).getByRole("button", { name: "ویرایش" }));
  return screen.findByRole("dialog");
}

async function bodyOf(request: Request) {
  return (await request.json()) as Record<string, unknown>;
}

/**
 * A stand-in the test's Request accepts, as in ShopCatalog.test; the real multipart is covered by
 * the API's tests (TrainerCardTests) and the walk in the browser.
 */
function stubFormData() {
  vi.stubGlobal(
    "FormData",
    class extends URLSearchParams {
      override append(name: string, value: string | Blob) {
        super.append(name, value instanceof File ? value.name : String(value));
      }
    },
  );
}

function choosePhoto(dialog: HTMLElement, label: string) {
  fireEvent.change(within(dialog).getByLabelText(label), {
    target: { files: [new File(["fake"], "photo.jpg", { type: "image/jpeg" })] },
  });
}

/** An answer the test gives when it chooses to, for what the screen does while it waits. */
function heldAnswer() {
  let answer: (response: Response) => void = () => undefined;
  const response = new Promise<Response>((resolve) => {
    answer = resolve;
  });
  return { handler: () => response, answer: (value: Response) => answer(value) };
}

describe("TrainersPage", () => {
  it("TrainersPage_StaffUser_SeesNoAccessMessage", async () => {
    const api = mockApi(signedInHandlers(staffUser));

    renderApp("/trainers", { session: session() });

    expect(await screen.findByText("اجازهٔ دسترسی به این بخش را ندارید.")).toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/trainers")).toHaveLength(0);
  });

  it("TrainersPage_EachTrainer_SaysBesideTheNameHowManyActiveStudents", async () => {
    const newcomer: Trainer = { ...hamid, id: "c3", fullName: "کیاوش رادور", activeStudents: 0 };
    ownerWith({ "GET /api/trainers": () => json(200, [hamid, newcomer, nazanin]) });

    renderApp("/trainers", { session: session() });

    await screen.findByText("حمید رستمی");
    expect(within(boxOf("حمید رستمی")).getByText("۲۸ شاگرد فعال")).toBeInTheDocument();
    expect(within(boxOf("کیاوش رادور")).getByText("بدون شاگرد فعال")).toBeInTheDocument();
    // Someone who is no longer a trainer has no students to count.
    expect(within(boxOf("نازنین کاظمی")).queryByText(/شاگرد فعال/)).not.toBeInTheDocument();
  });

  it("TrainersPage_NoTrainers_SaysSo", async () => {
    ownerWith({ "GET /api/trainers": () => json(200, []) });

    renderApp("/trainers", { session: session() });

    expect(await screen.findByText("هنوز هیچ مربی‌ای ثبت نشده است.")).toBeInTheDocument();
  });

  it("TrainersPage_Trainers_ShowsEachAsABoxWithItsPeriodsAndLastSignIn", async () => {
    ownerWith();

    renderApp("/trainers", { session: session() });

    await screen.findByText("حمید رستمی");
    const active = boxOf("حمید رستمی");
    expect(within(active).getByText("مربی")).toBeInTheDocument();
    expect(within(active).getByText("۰۹۱۲ ۱۲۳ ۴۵۶۷")).toBeInTheDocument();
    expect(within(active).getByText(formatDate("2026-10-01"))).toBeInTheDocument();
    expect(within(active).getByText(formatDateTime(hamid.lastSignedInAt))).toBeInTheDocument();
    // The period before this one stays in the history with its dates (§15).
    expect(
      within(active).getByText(`${formatDate("2026-03-01")} تا ${formatDate("2026-06-30")}`),
    ).toBeInTheDocument();
    expect(within(active).getByRole("button", { name: "پایان مربی‌گری" })).toBeInTheDocument();

    const stopped = boxOf("نازنین کاظمی");
    expect(within(stopped).getByText("پایان‌یافته")).toBeInTheDocument();
    expect(within(stopped).getByText("هنوز وارد سایت نشده")).toBeInTheDocument();
    expect(within(stopped).getByRole("button", { name: "شروع دوباره" })).toBeInTheDocument();
  });

  it("CreateTrainer_ValidForm_SendsNormalizedValuesAndSaysSo", async () => {
    const api = ownerWith({
      "POST /api/trainers": () =>
        json(201, { ...hamid, id: "0199a000-0000-7000-8000-0000000000c3", fullName: "علی یوسفی" }),
    });
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");

    fireEvent.click(screen.getByRole("button", { name: "افزودن مربی" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByLabelText("نام و نام خانوادگی"), {
      target: { value: "  علی   يوسفی " },
    });
    fireEvent.change(within(dialog).getByLabelText("شماره موبایل"), {
      target: { value: "۰۹۱۲۷۷۷۸۸۹۹" },
    });
    fireEvent.click(within(dialog).getByRole("button", { name: "ثبت مربی" }));

    expect(await within(dialog).findByText("مربی ثبت شد")).toBeInTheDocument();
    const [request] = api.requestsTo("POST", "/api/trainers");
    expect(await bodyOf(request!)).toEqual({
      fullName: "علی یوسفی",
      phoneNumber: "09127778899",
      title: null,
      specialty: null,
      experienceYears: null,
      certificates: null,
    });
    // The list is asked again, so the new box shows.
    await waitFor(() => expect(api.requestsTo("GET", "/api/trainers")).toHaveLength(2));
  });

  it("CreateTrainer_EmptyForm_SaysWhatIsMissingAndSendsNothing", async () => {
    const api = ownerWith();
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");

    fireEvent.click(screen.getByRole("button", { name: "افزودن مربی" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "ثبت مربی" }));

    expect(await within(dialog).findByText("نام مربی را وارد کنید.")).toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/trainers")).toHaveLength(0);
  });

  it("CreateTrainer_PhoneOfAnotherTrainer_ShowsItUnderThePhone", async () => {
    ownerWith({ "POST /api/trainers": () => problem(409, "Trainers.PhoneAlreadyExists") });
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");

    fireEvent.click(screen.getByRole("button", { name: "افزودن مربی" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByLabelText("نام و نام خانوادگی"), {
      target: { value: "علی یوسفی" },
    });
    fireEvent.change(within(dialog).getByLabelText("شماره موبایل"), {
      target: { value: "09351112233" },
    });
    fireEvent.click(within(dialog).getByRole("button", { name: "ثبت مربی" }));

    expect(
      await within(dialog).findByText("این شماره موبایل قبلاً برای مربی دیگری ثبت شده است."),
    ).toBeInTheDocument();
  });

  it("EditTrainer_NewPhone_WarnsAndSendsTheVersion", async () => {
    const api = ownerWith({
      [`PUT /api/trainers/${hamid.id}`]: () =>
        json(200, { ...hamid, phoneNumber: "+989129998877", version: 4 }),
    });
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");

    fireEvent.click(within(boxOf("حمید رستمی")).getByRole("button", { name: "ویرایش" }));
    const dialog = await screen.findByRole("dialog");
    // Opened on the saved values; the same number is not a change.
    expect(within(dialog).getByLabelText("نام و نام خانوادگی")).toHaveValue("حمید رستمی");
    expect(within(dialog).queryByText(/با شمارهٔ تازه/)).not.toBeInTheDocument();

    fireEvent.change(within(dialog).getByLabelText("شماره موبایل"), {
      target: { value: "09129998877" },
    });
    expect(within(dialog).getByText(/مربی از سایت خارج می‌شود/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole("button", { name: "ذخیره" }));

    expect(await within(dialog).findByText("تغییرات مربی ذخیره شد")).toBeInTheDocument();
    const [request] = api.requestsTo("PUT", `/api/trainers/${hamid.id}`);
    expect(await bodyOf(request!)).toEqual({
      fullName: "حمید رستمی",
      phoneNumber: "09129998877",
      title: "مربی بدنسازی",
      specialty: "حجم و تفکیک",
      experienceYears: 12,
      certificates: null,
      version: 3,
    });
  });

  it("EditTrainer_ChangedByAnotherTab_SaysSo", async () => {
    ownerWith({
      [`PUT /api/trainers/${hamid.id}`]: () => problem(409, "Trainers.ChangedConcurrently"),
    });
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");

    fireEvent.click(within(boxOf("حمید رستمی")).getByRole("button", { name: "ویرایش" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "ذخیره" }));

    expect(await within(dialog).findByText(/این مربی هم‌زمان تغییر کرد/)).toBeInTheDocument();
  });

  it("StopTrainer_AsksFirstThenStopsAndSaysSo", async () => {
    const api = ownerWith({
      [`POST /api/trainers/${hamid.id}/stop`]: () => json(200, { ...hamid, isActive: false }),
    });
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");

    fireEvent.click(within(boxOf("حمید رستمی")).getByRole("button", { name: "پایان مربی‌گری" }));
    const dialog = await screen.findByRole("dialog");
    expect(dialog).toHaveTextContent(/تا ۱۵ دقیقهٔ دیگر/);
    expect(api.requestsTo("POST", `/api/trainers/${hamid.id}/stop`)).toHaveLength(0);

    fireEvent.click(within(dialog).getByRole("button", { name: "بله، مربی‌گری تمام شود" }));

    expect(await screen.findByRole("status")).toHaveTextContent("مربی‌گری «حمید رستمی» تمام شد.");
    expect(api.requestsTo("POST", `/api/trainers/${hamid.id}/stop`)).toHaveLength(1);
  });

  it("StopTrainer_No_SendsNothing", async () => {
    const api = ownerWith();
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");

    fireEvent.click(within(boxOf("حمید رستمی")).getByRole("button", { name: "پایان مربی‌گری" }));
    fireEvent.click(
      within(await screen.findByRole("dialog")).getByRole("button", { name: "خیر، برگرد" }),
    );

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(api.requestsTo("POST", `/api/trainers/${hamid.id}/stop`)).toHaveLength(0);
  });

  it("RestartTrainer_OneClick_StartsANewPeriod", async () => {
    const api = ownerWith({
      [`POST /api/trainers/${nazanin.id}/restart`]: () => json(200, { ...nazanin, isActive: true }),
    });
    renderApp("/trainers", { session: session() });
    await screen.findByText("نازنین کاظمی");

    fireEvent.click(within(boxOf("نازنین کاظمی")).getByRole("button", { name: "شروع دوباره" }));

    expect(await screen.findByRole("status")).toHaveTextContent("«نازنین کاظمی» دوباره مربی شد.");
    expect(api.requestsTo("POST", `/api/trainers/${nazanin.id}/restart`)).toHaveLength(1);
  });

  it("RestartTrainer_AlreadyActive_ShowsTheError", async () => {
    ownerWith({
      [`POST /api/trainers/${nazanin.id}/restart`]: () => problem(409, "Trainers.AlreadyActive"),
    });
    renderApp("/trainers", { session: session() });
    await screen.findByText("نازنین کاظمی");

    fireEvent.click(within(boxOf("نازنین کاظمی")).getByRole("button", { name: "شروع دوباره" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("این شخص هم‌اکنون مربی است.");
  });

  // ---- The card the members see (§15 *A trainer's card*, 14.1) ----

  it("TrainersPage_ATrainerWithACard_ShowsThePhotoAndTheTitle", async () => {
    ownerWith();

    renderApp("/trainers", { session: session() });

    await screen.findByText("حمید رستمی");
    expect(within(boxOf("حمید رستمی")).getByText("مربی بدنسازی")).toBeInTheDocument();
    expect(boxOf("حمید رستمی").querySelector("img")).toHaveAttribute(
      "src",
      "/api/trainers/photos/ph1/small",
    );
    expect(boxOf("نازنین کاظمی").querySelector("img")).toBeNull();
  });

  it("EditTrainer_TheCard_SendsPersianDigitsAsANumberAndEmptyBoxesAsNull", async () => {
    const api = ownerWith({ [`PUT /api/trainers/${hamid.id}`]: () => json(200, hamid) });
    const dialog = await openEditOfHamid();

    // Typed as shown: the half-space stays, unlike a name's, which is searched by.
    fireEvent.change(within(dialog).getByLabelText("عنوان"), {
      target: { value: " کمک‌مربی " },
    });
    fireEvent.change(within(dialog).getByLabelText("سال سابقه"), { target: { value: "۸" } });
    fireEvent.change(within(dialog).getByLabelText("تخصص"), { target: { value: "  " } });
    fireEvent.change(within(dialog).getByLabelText("مدرک‌ها"), {
      target: { value: "مربیگری درجه ۲" },
    });
    fireEvent.click(within(dialog).getByRole("button", { name: "ذخیره" }));

    expect(await within(dialog).findByText("تغییرات مربی ذخیره شد")).toBeInTheDocument();
    const [request] = api.requestsTo("PUT", `/api/trainers/${hamid.id}`);
    expect(await bodyOf(request!)).toMatchObject({
      title: "کمک‌مربی",
      specialty: null,
      experienceYears: 8,
      certificates: "مربیگری درجه ۲",
    });
  });

  it("EditTrainer_YearsThatAreNoNumber_SaysSoAndSendsNothing", async () => {
    const api = ownerWith();
    const dialog = await openEditOfHamid();

    fireEvent.change(within(dialog).getByLabelText("سال سابقه"), { target: { value: "خیلی" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "ذخیره" }));

    expect(await within(dialog).findByText("سال سابقه عددی از ۱ تا ۷۰ است.")).toBeInTheDocument();
    expect(api.requestsTo("PUT", `/api/trainers/${hamid.id}`)).toHaveLength(0);
  });

  it("EditTrainer_ANewPhoto_IsSavedAtOnceAndTheFormSendsItsVersion", async () => {
    stubFormData();
    const withNew = { ...hamid, version: 4, photo: { id: "ph2", width: 800, height: 1000 } };
    const api = ownerWith({
      [`POST /api/trainers/${hamid.id}/photo`]: () => json(200, withNew),
      [`PUT /api/trainers/${hamid.id}`]: () => json(200, { ...withNew, version: 5 }),
    });
    const dialog = await openEditOfHamid();

    choosePhoto(dialog, "تغییر عکس");

    await waitFor(() =>
      expect(dialog.querySelector("img")).toHaveAttribute("src", "/api/trainers/photos/ph2/small"),
    );
    fireEvent.click(within(dialog).getByRole("button", { name: "ذخیره" }));
    expect(await within(dialog).findByText("تغییرات مربی ذخیره شد")).toBeInTheDocument();
    const [request] = api.requestsTo("PUT", `/api/trainers/${hamid.id}`);
    expect((await bodyOf(request!)).version).toBe(4);
  });

  it.each([
    ["title", { title: "سرمربی" }],
    ["phone", { phoneNumber: "+989129998877" }],
    ["years", { experienceYears: 13 }],
  ])(
    "EditTrainer_ANewPhotoAfterAnotherTabChangedThe_%s_StillSendsTheOldVersion",
    async (_, changed) => {
      stubFormData();
      // The other tab's change is in the photo's answer; the form still shows what it opened with.
      const answer = {
        ...hamid,
        ...changed,
        version: 9,
        photo: { id: "ph2", width: 800, height: 1000 },
      };
      const api = ownerWith({
        [`POST /api/trainers/${hamid.id}/photo`]: () => json(200, answer),
        [`PUT /api/trainers/${hamid.id}`]: () => problem(409, "Trainers.ChangedConcurrently"),
      });
      const dialog = await openEditOfHamid();

      choosePhoto(dialog, "تغییر عکس");

      // The photo itself is saved and shown.
      await waitFor(() =>
        expect(dialog.querySelector("img")).toHaveAttribute(
          "src",
          "/api/trainers/photos/ph2/small",
        ),
      );
      fireEvent.click(within(dialog).getByRole("button", { name: "ذخیره" }));
      expect(await within(dialog).findByText(/این مربی هم‌زمان تغییر کرد/)).toBeInTheDocument();
      const [request] = api.requestsTo("PUT", `/api/trainers/${hamid.id}`);
      expect((await bodyOf(request!)).version).toBe(3);
    },
  );

  it("EditTrainer_PhotoStillGoingUp_NeitherSavesNorCloses", async () => {
    stubFormData();
    const photo = heldAnswer();
    const withNew = { ...hamid, version: 4, photo: { id: "ph2", width: 800, height: 1000 } };
    const api = ownerWith({
      [`POST /api/trainers/${hamid.id}/photo`]: photo.handler,
      [`PUT /api/trainers/${hamid.id}`]: () => json(200, { ...withNew, version: 5 }),
    });
    const dialog = await openEditOfHamid();
    const save = within(dialog).getByRole("button", { name: "ذخیره" });

    choosePhoto(dialog, "تغییر عکس");

    await waitFor(() => expect(save).toBeDisabled());
    expect(within(dialog).getByRole("button", { name: "انصراف" })).toBeDisabled();
    expect(within(dialog).getByRole("status")).toHaveTextContent("در حال ذخیرهٔ عکس…");
    // Nor by the corner's ✕ or Escape.
    fireEvent.click(within(dialog).getByRole("button", { name: "بستن" }));
    fireEvent.keyDown(dialog, { key: "Escape" });
    expect(screen.getByRole("dialog")).toBeInTheDocument();
    expect(api.requestsTo("PUT", `/api/trainers/${hamid.id}`)).toHaveLength(0);

    photo.answer(json(200, withNew));

    await waitFor(() => expect(save).toBeEnabled());
    fireEvent.click(save);
    expect(await within(dialog).findByText("تغییرات مربی ذخیره شد")).toBeInTheDocument();
    const [request] = api.requestsTo("PUT", `/api/trainers/${hamid.id}`);
    expect((await bodyOf(request!)).version).toBe(4);
  });

  it("EditTrainer_PhotoRefusedAfterAWait_SaysSoAndTheFormWorksAgain", async () => {
    stubFormData();
    const photo = heldAnswer();
    ownerWith({ [`POST /api/trainers/${hamid.id}/photo`]: photo.handler });
    const dialog = await openEditOfHamid();
    choosePhoto(dialog, "تغییر عکس");
    await waitFor(() =>
      expect(within(dialog).getByRole("button", { name: "ذخیره" })).toBeDisabled(),
    );

    photo.answer(problem(400, "Photos.TooLarge"));

    expect(await within(dialog).findByRole("alert")).toBeInTheDocument();
    expect(within(dialog).getByRole("button", { name: "ذخیره" })).toBeEnabled();
    fireEvent.click(within(dialog).getByRole("button", { name: "انصراف" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  });

  it("EditTrainer_TheFormBeingSaved_ThePhotoWaits", async () => {
    const form = heldAnswer();
    ownerWith({ [`PUT /api/trainers/${hamid.id}`]: form.handler });
    const dialog = await openEditOfHamid();

    fireEvent.click(within(dialog).getByRole("button", { name: "ذخیره" }));

    await waitFor(() => expect(within(dialog).getByLabelText("تغییر عکس")).toBeDisabled());
    expect(within(dialog).getByRole("button", { name: "حذف عکس" })).toBeDisabled();
    form.answer(json(200, { ...hamid, version: 4 }));
    expect(await within(dialog).findByText("تغییرات مربی ذخیره شد")).toBeInTheDocument();
  });

  it("EditTrainer_RemovePhoto_ShowsThePlainFigure", async () => {
    const api = ownerWith({
      [`DELETE /api/trainers/${hamid.id}/photo`]: () =>
        json(200, { ...hamid, version: 4, photo: null }),
    });
    const dialog = await openEditOfHamid();

    fireEvent.click(within(dialog).getByRole("button", { name: "حذف عکس" }));

    await waitFor(() => expect(dialog.querySelector("img")).toBeNull());
    expect(within(dialog).getByLabelText("انتخاب عکس")).toBeInTheDocument();
    expect(api.requestsTo("DELETE", `/api/trainers/${hamid.id}/photo`)).toHaveLength(1);
  });

  it("CreateTrainer_Saved_OffersThePhoto", async () => {
    stubFormData();
    const photo = heldAnswer();
    ownerWith({
      "POST /api/trainers": () => json(201, { ...nazanin, isActive: true }),
      [`POST /api/trainers/${nazanin.id}/photo`]: photo.handler,
    });
    renderApp("/trainers", { session: session() });
    await screen.findByText("حمید رستمی");
    fireEvent.click(screen.getByRole("button", { name: "افزودن مربی" }));
    const dialog = await screen.findByRole("dialog");
    // Nothing to give a photo to before the trainer is saved.
    expect(within(dialog).queryByLabelText("انتخاب عکس")).not.toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("نام و نام خانوادگی"), {
      target: { value: "نازنین کاظمی" },
    });
    fireEvent.change(within(dialog).getByLabelText("شماره موبایل"), {
      target: { value: "09351112233" },
    });

    fireEvent.click(within(dialog).getByRole("button", { name: "ثبت مربی" }));

    expect(await within(dialog).findByText("مربی ثبت شد")).toBeInTheDocument();
    expect(within(dialog).getByLabelText("انتخاب عکس")).toBeInTheDocument();

    // The box stays until the photo is in, or its failure would reach nobody.
    choosePhoto(dialog, "انتخاب عکس");
    const [close, corner] = within(dialog).getAllByRole("button", { name: "بستن" });
    await waitFor(() => expect(close).toBeDisabled());
    fireEvent.click(corner!);
    expect(screen.getByRole("dialog")).toBeInTheDocument();
    photo.answer(json(200, { ...nazanin, photo: { id: "ph3", width: 800, height: 1000 } }));
    await waitFor(() => expect(close).toBeEnabled());
    expect(dialog.querySelector("img")).toHaveAttribute("src", "/api/trainers/photos/ph3/small");
  });
});
