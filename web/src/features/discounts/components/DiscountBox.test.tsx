import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { attendanceHistoryPage } from "@/test/attendance";
import { reza } from "@/test/members";
import {
  json,
  mockApi,
  problem,
  session,
  signedInHandlers,
  staffUser,
  type Handler,
} from "@/test/mockApi";
import { pricesResponse } from "@/test/prices";
import { renderApp } from "@/test/renderApp";
import {
  activeSubscription,
  expiredPaidSubscription,
  queuedRenewal,
  subscriptionsPage,
} from "@/test/subscriptions";

const discounted = `/api/members/${reza.id}/discounted-price`;
const sale = `/api/members/${reza.id}/subscriptions`;

const singleVisit = {
  ...activeSubscription,
  id: "0199a000-0000-7000-8000-0000000000d1",
  isSingleSession: true,
  totalSessions: 1,
  durationDays: 1,
};

/** As the server does: 20% off what so many sessions cost at 75,000 each. */
const twentyPercent: Handler = (request) => {
  const query = new URL(request.url).searchParams;
  const fullPrice = Number(query.get("SessionCount")) * 75000;
  return json(200, {
    code: query.get("Code")!.toUpperCase(),
    fullPrice,
    discountAmount: fullPrice / 5,
    price: (fullPrice * 4) / 5,
  });
};

function renderProfile(handlers: Record<string, Handler> = {}) {
  const api = mockApi({
    ...signedInHandlers(staffUser),
    [`GET /api/members/${reza.id}`]: () => json(200, reza),
    [`GET /api/members/${reza.id}/attendance`]: () => attendanceHistoryPage([]),
    [`GET ${sale}`]: () => subscriptionsPage([activeSubscription]),
    "GET /api/pricing": () => pricesResponse(),
    [`GET ${discounted}`]: twentyPercent,
    [`POST ${sale}`]: () => json(201, activeSubscription),
    [`POST ${sale}/renew`]: () => json(201, activeSubscription),
    ...handlers,
  });
  renderApp(`/members/${reza.id}`, { session: session() });
  return api;
}

const box = () => screen.getByLabelText("کد تخفیف (اختیاری)");
const typeCode = (code: string) => fireEvent.change(box(), { target: { value: code } });
const typeSessions = (count: string) =>
  fireEvent.change(screen.getByLabelText("تعداد جلسات"), { target: { value: count } });

/** «فروش اشتراک» on the profile, for a plan of 12 sessions: 900,000. */
async function openSale() {
  fireEvent.click(await screen.findByRole("button", { name: "فروش اشتراک" }));
  typeSessions("12");
  await screen.findByText(/= ۹۰۰٬۰۰۰ تومان/);
}

const confirm = () => screen.getByRole("button", { name: "تأیید فروش" });

describe("DiscountBox", () => {
  it("SellPlan_WithACode_ShowsThePriceBeforeAndAfterAndSendsTheCode", async () => {
    const api = renderProfile();
    await openSale();

    typeCode("yalda");
    // Typed and not applied: the sale waits rather than leaving the code out without a word.
    expect(confirm()).toBeDisabled();
    expect(screen.getByText(/«اعمال» را بزنید/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));

    expect(await screen.findByText(/۱۸۰٬۰۰۰ تومان تخفیف/)).toBeInTheDocument();
    expect(screen.getByText("۷۲۰٬۰۰۰ تومان")).toBeInTheDocument();
    fireEvent.click(confirm());

    await waitFor(() => expect(api.requestsTo("POST", sale)).toHaveLength(1));
    expect(await api.requestsTo("POST", sale)[0]!.json()).toEqual({
      sessionCount: 12,
      discountCode: "YALDA",
      leaveWallet: false,
    });
  });

  it("SellPlan_AnotherNumberOfSessions_AsksAboutTheCodeAgainByItself", async () => {
    renderProfile();
    await openSale();
    typeCode("YALDA");
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));
    await screen.findByText("۷۲۰٬۰۰۰ تومان");

    typeSessions("10");

    expect(await screen.findByText("۶۰۰٬۰۰۰ تومان")).toBeInTheDocument();
    await waitFor(() => expect(confirm()).toBeEnabled());
  });

  it("SellPlan_EnterInTheCodesBox_AppliesItAndSellsNothing", async () => {
    const api = renderProfile();
    await openSale();

    typeCode("YALDA");
    const pressed = fireEvent.keyDown(box(), { key: "Enter" });

    expect(pressed).toBe(false);
    expect(await screen.findByText("۷۲۰٬۰۰۰ تومان")).toBeInTheDocument();
    expect(api.requestsTo("POST", sale)).toHaveLength(0);
  });

  it("SellPlan_ACodeThatDoesNotFit_SaysWhyAndHoldsTheSaleUntilItIsCleared", async () => {
    const api = renderProfile({ [`GET ${discounted}`]: () => problem(422, "Discounts.Expired") });
    await openSale();
    typeCode("OLD");
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));

    expect(await screen.findByText("مهلت این کد تخفیف تمام شده است.")).toBeInTheDocument();
    expect(screen.getByText("برای فروش بدون کد، آن را پاک کنید.")).toBeInTheDocument();
    expect(confirm()).toBeDisabled();

    typeCode("");
    fireEvent.click(confirm());
    await waitFor(() => expect(api.requestsTo("POST", sale)).toHaveLength(1));
    expect(await api.requestsTo("POST", sale)[0]!.json()).toEqual({
      sessionCount: 12,
      leaveWallet: false,
    });
  });

  it("SellPlan_TheCodeIsUsedUpMeanwhile_SaysSoAndTakesThePriceBack", async () => {
    let isUsedUp = false;
    renderProfile({
      [`GET ${discounted}`]: (request) =>
        isUsedUp ? problem(422, "Discounts.UsedUp") : twentyPercent(request),
      [`POST ${sale}`]: () => {
        isUsedUp = true;
        return problem(422, "Discounts.UsedUp");
      },
    });
    await openSale();
    typeCode("YALDA");
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));
    await screen.findByText("۷۲۰٬۰۰۰ تومان");
    fireEvent.click(confirm());

    await waitFor(() => expect(screen.queryByText("۷۲۰٬۰۰۰ تومان")).not.toBeInTheDocument());
    expect(screen.getAllByText("ظرفیت این کد تخفیف پر شده است.").length).toBeGreaterThan(0);
    expect(confirm()).toBeDisabled();
  });

  it("Renew_WithACode_SendsIt", async () => {
    const api = renderProfile();
    fireEvent.click(await screen.findByRole("button", { name: "تمدید" }));
    await screen.findByText("همان پلن «۱۲ جلسه - ۳۰ روزه»");
    typeCode("YALDA");
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));
    await screen.findByText("۷۲۰٬۰۰۰ تومان");
    fireEvent.click(screen.getByRole("button", { name: "تأیید تمدید" }));

    await waitFor(() => expect(api.requestsTo("POST", `${sale}/renew`)).toHaveLength(1));
    expect(await api.requestsTo("POST", `${sale}/renew`)[0]!.json()).toEqual({
      sessionCount: 12,
      discountCode: "YALDA",
      leaveWallet: false,
    });
  });

  it("Renew_WithAnotherPlanInTheLine_ShowsAndPricesTheOneThatIsSoldAgain", async () => {
    // Renewing sells the last of the line (§4), not the plan on the card: 20 sessions, not 12.
    const api = renderProfile({
      [`GET ${sale}`]: () =>
        subscriptionsPage([
          { ...queuedRenewal, totalSessions: 20, durationDays: 45 },
          activeSubscription,
        ]),
    });
    fireEvent.click(await screen.findByRole("button", { name: "تمدید" }));

    expect(await screen.findByText("همان پلن «۲۰ جلسه - ۴۵ روزه»")).toBeInTheDocument();
    expect(await screen.findByText("۱٬۵۰۰٬۰۰۰ تومان")).toBeInTheDocument();
    typeCode("YALDA");
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));
    expect(await screen.findByText("۱٬۲۰۰٬۰۰۰ تومان")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "تأیید تمدید" }));

    await waitFor(() => expect(api.requestsTo("POST", `${sale}/renew`)).toHaveLength(1));
    expect(await api.requestsTo("POST", `${sale}/renew`)[0]!.json()).toEqual({
      sessionCount: 20,
      discountCode: "YALDA",
      leaveWallet: false,
    });
  });

  it("Renew_AfterASingleVisit_ShowsThePlanBeforeIt", async () => {
    renderProfile({
      [`GET ${sale}`]: () =>
        subscriptionsPage([
          { ...singleVisit, startDate: "2026-12-26", endDate: "2026-12-26" },
          expiredPaidSubscription,
        ]),
    });
    fireEvent.click(await screen.findByRole("button", { name: "تمدید" }));

    expect(await screen.findByText("همان پلن «۱۲ جلسه - ۳۰ روزه»")).toBeInTheDocument();
  });

  it("Profile_APlanSoldWithACode_SaysHowMuchWasTakenOff", async () => {
    renderProfile({
      [`GET ${sale}`]: () =>
        subscriptionsPage([{ ...activeSubscription, price: 720000, discountAmount: 180000 }]),
    });

    const row = within(await screen.findByRole("table")).getAllByRole("row")[1]!;
    expect(row).toHaveTextContent("۱۸۰٬۰۰۰ تومان تخفیف");
    expect(screen.getByText("(۱۸۰٬۰۰۰ تومان تخفیف)")).toBeInTheDocument();
  });
});
