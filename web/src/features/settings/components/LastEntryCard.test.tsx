import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import type { LastEntry } from "@/features/settings/api";
import { json, mockApi, owner, problem, session, signedInHandlers } from "@/test/mockApi";
import { pricesResponse } from "@/test/prices";
import { renderApp } from "@/test/renderApp";
import { nothingChanged, saveRowOf } from "@/test/saveRow";

// BUSINESS_RULES.md §7 *Last entry* (roadmap 6.5.40): the card under the prices on «تنظیمات».

const noLimit: LastEntry = {
  saturday: null,
  sunday: null,
  monday: null,
  tuesday: null,
  wednesday: null,
  thursday: null,
  friday: null,
  version: 3,
};

const saturdayNinePm: LastEntry = { ...noLimit, saturday: "21:00:00" };

function renderSettings(lastEntry: LastEntry, extra: Parameters<typeof mockApi>[0] = {}) {
  const api = mockApi({
    ...signedInHandlers(owner),
    "GET /api/pricing": () => pricesResponse(),
    "GET /api/last-entry": () => json(200, lastEntry),
    ...extra,
  });
  renderApp("/settings", { session: session() });

  return api;
}

/** The card once its form has loaded (it shows «در حال بارگذاری…» until then). */
async function card() {
  const region = await screen.findByRole("region", { name: "آخرین ورود" });
  await within(region).findAllByRole("checkbox");
  return region;
}

describe("LastEntryCard", () => {
  it("LastEntryCard_Loaded_ShowsSevenDaysSaturdayFirstWithTheirSwitches", async () => {
    renderSettings(saturdayNinePm);
    const lastEntry = await card();

    const switches = await within(lastEntry).findAllByRole("checkbox");
    expect(switches.map((box) => box.getAttribute("aria-label"))).toEqual([
      "شنبه روشن",
      "یکشنبه روشن",
      "دوشنبه روشن",
      "سه‌شنبه روشن",
      "چهارشنبه روشن",
      "پنجشنبه روشن",
      "جمعه روشن",
    ]);
    expect(within(lastEntry).getByRole("checkbox", { name: "شنبه روشن" })).toBeChecked();
    expect(within(lastEntry).getByRole("combobox", { name: "ساعت شنبه" })).toHaveValue("21");
    expect(within(lastEntry).getByRole("combobox", { name: "دقیقه شنبه" })).toHaveValue("00");
    // A day that is off has no boxes, only what off means.
    expect(within(lastEntry).getByRole("checkbox", { name: "یکشنبه روشن" })).not.toBeChecked();
    expect(
      within(lastEntry).queryByRole("combobox", { name: "ساعت یکشنبه" }),
    ).not.toBeInTheDocument();
    expect(within(lastEntry).getAllByText("بدون محدودیت")).toHaveLength(6);
    // The rule in words: no entry after the time, everything else open.
    expect(within(lastEntry).getByText(/هیچ ورودی ثبت نمی‌شود/)).toBeInTheDocument();
    expect(
      within(lastEntry).getByText(/خروج، تسویه، بوفه، هوازی و بقیهٔ کارها/),
    ).toBeInTheDocument();
  });

  it("LastEntryCard_HoursAndMinutes_OfferTwelveToTwentyTwoAndStepsOfFive", async () => {
    renderSettings(saturdayNinePm);
    const lastEntry = await card();

    const hours = within(within(lastEntry).getByRole("combobox", { name: "ساعت شنبه" }))
      .getAllByRole("option")
      .filter((option) => option.getAttribute("value") !== "");
    expect(hours.map((option) => option.getAttribute("value"))).toEqual([
      "12",
      "13",
      "14",
      "15",
      "16",
      "17",
      "18",
      "19",
      "20",
      "21",
      "22",
    ]);
    expect(hours[0]).toHaveTextContent("۱۲");
    const minutes = within(
      within(lastEntry).getByRole("combobox", { name: "دقیقه شنبه" }),
    ).getAllByRole("option");
    expect(minutes.map((option) => option.getAttribute("value"))).toEqual([
      "00",
      "05",
      "10",
      "15",
      "20",
      "25",
      "30",
      "35",
      "40",
      "45",
      "50",
      "55",
    ]);
  });

  it("LastEntryCard_TurnADayOnSetItsTimeAndSave_SendsAllSevenDaysAndSaysSaved", async () => {
    const api = renderSettings(saturdayNinePm, {
      "PUT /api/last-entry": () => json(200, { ...saturdayNinePm, friday: "20:30:00", version: 4 }),
    });
    const lastEntry = await card();

    fireEvent.click(within(lastEntry).getByRole("checkbox", { name: "جمعه روشن" }));
    fireEvent.change(await within(lastEntry).findByRole("combobox", { name: "ساعت جمعه" }), {
      target: { value: "20" },
    });
    fireEvent.change(within(lastEntry).getByRole("combobox", { name: "دقیقه جمعه" }), {
      target: { value: "30" },
    });
    fireEvent.click(within(lastEntry).getByRole("button", { name: "ذخیره" }));

    // The save brings a new version, which rebuilds the form: the row is looked up afterwards.
    expect(await within(lastEntry).findByText("تغییرها ثبت شد.")).toBeInTheDocument();
    expect(saveRowOf("ذخیره", lastEntry).getByText("تغییرها ثبت شد.")).toBeInTheDocument();
    const saves = api.requestsTo("PUT", "/api/last-entry");
    expect(saves).toHaveLength(1);
    expect(await saves[0]!.clone().json()).toEqual({
      saturday: "21:00:00",
      sunday: null,
      monday: null,
      tuesday: null,
      wednesday: null,
      thursday: null,
      friday: "20:30:00",
      version: 3,
    });
  });

  it("LastEntryCard_TurnADayOff_SendsItAsNoLimit", async () => {
    const api = renderSettings(saturdayNinePm, {
      "PUT /api/last-entry": () => json(200, { ...noLimit, version: 4 }),
    });
    const lastEntry = await card();

    fireEvent.click(within(lastEntry).getByRole("checkbox", { name: "شنبه روشن" }));
    fireEvent.click(within(lastEntry).getByRole("button", { name: "ذخیره" }));

    await waitFor(() => expect(api.requestsTo("PUT", "/api/last-entry")).toHaveLength(1));
    const [save] = api.requestsTo("PUT", "/api/last-entry");
    expect((await save!.clone().json()).saturday).toBeNull();
  });

  it("LastEntryCard_DayOnWithoutAnHour_IsRefusedBeforeAnythingIsSent", async () => {
    const api = renderSettings(noLimit);
    const lastEntry = await card();

    fireEvent.click(within(lastEntry).getByRole("checkbox", { name: "دوشنبه روشن" }));
    fireEvent.click(within(lastEntry).getByRole("button", { name: "ذخیره" }));

    expect(
      await within(lastEntry).findByText("ساعت آخرین ورود را انتخاب کنید."),
    ).toBeInTheDocument();
    expect(api.requestsTo("PUT", "/api/last-entry")).toHaveLength(0);
  });

  it("LastEntryCard_SaveWithNothingChanged_SendsNothingAndSaysSo", async () => {
    const api = renderSettings(saturdayNinePm);
    const lastEntry = await card();

    fireEvent.click(within(lastEntry).getByRole("button", { name: "ذخیره" }));

    expect(await saveRowOf("ذخیره", lastEntry).findByText(nothingChanged)).toBeInTheDocument();
    expect(api.requestsTo("PUT", "/api/last-entry")).toHaveLength(0);
  });

  it("LastEntryCard_SomeoneSavedMeanwhile_SaysSoAndOffersToReload", async () => {
    renderSettings(saturdayNinePm, {
      "PUT /api/last-entry": () => problem(409, "LastEntry.ChangedConcurrently"),
    });
    const lastEntry = await card();

    fireEvent.click(within(lastEntry).getByRole("checkbox", { name: "شنبه روشن" }));
    fireEvent.click(within(lastEntry).getByRole("button", { name: "ذخیره" }));

    expect(
      await saveRowOf("ذخیره", lastEntry).findByText(/ساعت‌های آخرین ورود هم‌زمان/),
    ).toBeInTheDocument();
    expect(
      saveRowOf("ذخیره", lastEntry).getByRole("button", { name: "بارگذاری اطلاعات تازه" }),
    ).toBeInTheDocument();
  });
});
