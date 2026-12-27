import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import {
  json,
  mockApi,
  owner,
  problem,
  session,
  signedInHandlers,
  staffUser,
} from "@/test/mockApi";
import { prices, pricesNotSet, pricesResponse } from "@/test/prices";
import { renderApp } from "@/test/renderApp";
import { nothingChanged, saveRowOf } from "@/test/saveRow";

/** The page's first card; the others below it have a «ذخیره» of their own. */
const pricesCard = () => screen.getByRole("region", { name: "قیمت‌ها" });

describe("SettingsPage", () => {
  it("SettingsPage_StaffUser_SeesNoAccessMessage", async () => {
    // BUSINESS_RULES.md §1: Staff sell at the prices but only the Owner changes them.
    const api = mockApi(signedInHandlers(staffUser));

    renderApp("/settings", { session: session() });

    expect(await screen.findByText("اجازهٔ دسترسی به این بخش را ندارید.")).toBeInTheDocument();
    expect(api.requestsTo("PUT", "/api/pricing")).toHaveLength(0);
  });

  it("SettingsPage_StaffUser_HasNoMenuItem", async () => {
    mockApi({ ...signedInHandlers(staffUser), "GET /api/lockers": () => json(200, { items: [] }) });

    renderApp("/", { session: session() });

    await screen.findByRole("link", { name: "ورود با کمد" });
    expect(screen.queryByRole("link", { name: "تنظیمات" })).not.toBeInTheDocument();
  });

  it("SettingsPage_PricesNotSetYet_SaysTheDeskCannotSellAndShowsEmptyBoxes", async () => {
    mockApi({ ...signedInHandlers(owner), "GET /api/pricing": () => pricesResponse(pricesNotSet) });

    renderApp("/settings", { session: session() });

    expect(
      await screen.findByText(/پذیرش نمی‌تواند پلن یا ورود تک‌جلسه‌ای بفروشد/),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)")).toHaveValue("");
    expect(screen.getByLabelText("قیمت تک‌جلسهٔ آزاد (تومان)")).toHaveValue("");
  });

  it("SettingsPage_Save_SendsBothPricesWithTheVersionAndSaysSaved", async () => {
    const api = mockApi({
      ...signedInHandlers(owner),
      "GET /api/pricing": () => pricesResponse(pricesNotSet),
      "PUT /api/pricing": () => json(200, { ...prices, version: 2 }),
    });
    renderApp("/settings", { session: session() });

    fireEvent.change(await screen.findByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)"), {
      target: { value: "۷۵٬۰۰۰" },
    });
    fireEvent.change(screen.getByLabelText("قیمت تک‌جلسهٔ آزاد (تومان)"), {
      target: { value: "150000" },
    });
    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));

    expect(await screen.findByText("تغییرها ثبت شد.")).toBeInTheDocument();
    const saves = api.requestsTo("PUT", "/api/pricing");
    expect(saves).toHaveLength(1);
    expect(await saves[0]!.clone().json()).toEqual({
      sessionPrice: "75000",
      singleVisitPrice: "150000",
      version: pricesNotSet.version,
    });
  });

  it("SettingsPage_EmptyPrice_IsRefusedBeforeAnythingIsSent", async () => {
    const api = mockApi({
      ...signedInHandlers(owner),
      "GET /api/pricing": () => pricesResponse(pricesNotSet),
    });
    renderApp("/settings", { session: session() });

    fireEvent.change(await screen.findByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)"), {
      target: { value: "75000" },
    });
    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));

    expect(await screen.findByText("قیمت را وارد کنید.")).toBeInTheDocument();
    expect(api.requestsTo("PUT", "/api/pricing")).toHaveLength(0);
  });

  it("SettingsPage_SomeoneSavedMeanwhile_SaysSoAndOffersToReload", async () => {
    mockApi({
      ...signedInHandlers(owner),
      "GET /api/pricing": () => pricesResponse(prices),
      "PUT /api/pricing": () => problem(409, "Pricing.ChangedConcurrently"),
    });
    renderApp("/settings", { session: session() });

    await waitFor(() =>
      expect(screen.getByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)")).not.toHaveValue(""),
    );
    fireEvent.change(screen.getByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)"), {
      target: { value: "90000" },
    });
    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));

    expect(
      await saveRowOf("ذخیره", pricesCard()).findByText(/قیمت‌ها هم‌زمان توسط شخص دیگری تغییر کرد/),
    ).toBeInTheDocument();
    expect(
      saveRowOf("ذخیره", pricesCard()).getByRole("button", { name: "بارگذاری اطلاعات تازه" }),
    ).toBeInTheDocument();
  });

  // ---- Saving the way every edit form does (roadmap 13.2c) ----

  it("SettingsPage_Saved_SaysSoBesideTheButton", async () => {
    mockApi({
      ...signedInHandlers(owner),
      "GET /api/pricing": () => pricesResponse(prices),
      "PUT /api/pricing": () => json(200, { ...prices, sessionPrice: 90000, version: 8 }),
    });
    renderApp("/settings", { session: session() });
    const sessionPrice = await screen.findByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)");
    await waitFor(() => expect(sessionPrice).not.toHaveValue(""));

    fireEvent.change(sessionPrice, { target: { value: "90000" } });
    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));

    expect(await screen.findByText("تغییرها ثبت شد.")).toBeInTheDocument();
    expect(saveRowOf("ذخیره", pricesCard()).getByText("تغییرها ثبت شد.")).toBeInTheDocument();
  });

  it("SettingsPage_SaveWithNothingChanged_SendsNothingAndSaysSoBesideTheButton", async () => {
    const api = mockApi({
      ...signedInHandlers(owner),
      "GET /api/pricing": () => pricesResponse(prices),
    });
    renderApp("/settings", { session: session() });
    await waitFor(() =>
      expect(screen.getByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)")).not.toHaveValue(""),
    );

    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));

    expect(await saveRowOf("ذخیره", pricesCard()).findByText(nothingChanged)).toBeInTheDocument();
    expect(api.requestsTo("PUT", "/api/pricing")).toHaveLength(0);
  });

  it("SettingsPage_SamePriceTypedInPersianDigits_CountsAsNothingChanged", async () => {
    const api = mockApi({
      ...signedInHandlers(owner),
      "GET /api/pricing": () => pricesResponse(prices),
    });
    renderApp("/settings", { session: session() });
    const sessionPrice = await screen.findByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)");
    await waitFor(() => expect(sessionPrice).not.toHaveValue(""));

    fireEvent.change(sessionPrice, { target: { value: "۷۵٬۰۰۰" } });
    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));

    expect(await screen.findByText(nothingChanged)).toBeInTheDocument();
    expect(api.requestsTo("PUT", "/api/pricing")).toHaveLength(0);
  });

  it("SettingsPage_EditAfterNothingChanged_ClearsTheMessage", async () => {
    mockApi({ ...signedInHandlers(owner), "GET /api/pricing": () => pricesResponse(prices) });
    renderApp("/settings", { session: session() });
    const sessionPrice = await screen.findByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)");
    await waitFor(() => expect(sessionPrice).not.toHaveValue(""));
    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));
    expect(await screen.findByText(nothingChanged)).toBeInTheDocument();

    fireEvent.change(sessionPrice, { target: { value: "80000" } });

    await waitFor(() => expect(screen.queryByText(nothingChanged)).not.toBeInTheDocument());
  });

  it("SettingsPage_ServerError_IsShownBesideTheButton", async () => {
    mockApi({
      ...signedInHandlers(owner),
      "GET /api/pricing": () => pricesResponse(prices),
      "PUT /api/pricing": () => problem(500, "Server.Unexpected"),
    });
    renderApp("/settings", { session: session() });
    const sessionPrice = await screen.findByLabelText("قیمت هر جلسه برای پلن‌ها (تومان)");
    await waitFor(() => expect(sessionPrice).not.toHaveValue(""));

    fireEvent.change(sessionPrice, { target: { value: "80000" } });
    fireEvent.click(within(pricesCard()).getByRole("button", { name: "ذخیره" }));

    expect(await saveRowOf("ذخیره", pricesCard()).findByRole("alert")).toBeInTheDocument();
  });
});
