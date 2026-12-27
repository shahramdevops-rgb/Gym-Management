import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";

import { json, mockApi, problem, type Handler } from "@/test/mockApi";

import { returnToStore } from "../auth/returnTo";
import { emptyHome, planOffer, renderSite, siteAccess, trainer } from "../test/renderSite";
import { leaveForPayment } from "./leave";

vi.mock("./leave", () => ({ leaveForPayment: vi.fn() }));

const purchaseId = "0199a000-0000-7000-8000-000000000901";
const payUrl = "https://gym.test/pay/#A1";

const plan = {
  id: "0199a000-0000-7000-8000-000000000401",
  price: 1_080_000,
  durationDays: 45,
  totalSessions: 12,
  usedSessions: 4,
  remainingSessions: 8,
  startDate: "2026-10-10",
  endDate: "2026-11-23",
  status: "Active",
  frozenSince: null,
  totalFrozenDays: 0,
  cancelledAt: null,
  isSingleSession: false,
  isFree: false,
  netPaid: 1_080_000,
  paymentStatus: "Paid",
};

function renderBuy(handlers: Record<string, Handler> = {}, path = "/buy") {
  const api = mockApi({
    ...emptyHome,
    "GET /api/site/me": () => json(200, siteAccess().me),
    "GET /api/site/me/purchases/offer": () => json(200, planOffer()),
    // As the server does: the amount is worked out from the sessions asked for.
    "POST /api/site/me/purchases": async (request) => {
      const { sessionCount } = (await request.json()) as { sessionCount: number };
      return json(200, {
        id: purchaseId,
        payUrl,
        amount: sessionCount * 90_000,
        startDate: planOffer().startDate,
      });
    },
    [`GET /api/site/me/purchases/${purchaseId}`]: () =>
      json(200, {
        id: purchaseId,
        purpose: "Plan",
        status: "Open",
        isBeingVerified: false,
        sessionCount: 12,
        durationDays: 45,
        amount: 1_080_000,
        startedAt: "2026-10-31T08:00:00Z",
        referenceNumber: null,
        startDate: null,
        endDate: null,
      }),
    ...handlers,
  });
  const view = renderSite(path, { access: siteAccess() });
  return { ...api, ...view };
}

const sessions = () => screen.getByRole("status", { name: "تعداد جلسه" });
const boxOf = (term: string) => screen.getByText(term).parentElement!;

describe("BuyPage", () => {
  beforeEach(() => vi.mocked(leaveForPayment).mockReset());

  it("Buy_Opened_StartsFromTheSuggestedPlanWithItsDaysAndPrice", async () => {
    renderBuy();

    expect(await screen.findByRole("heading", { name: "خرید پلن" })).toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "پرداخت ۱٬۰۸۰٬۰۰۰ تومان" })).toBeEnabled();
    expect(sessions()).toHaveTextContent("۱۲ جلسه");
    expect(boxOf("مهلت")).toHaveTextContent("۴۵ روز");
    expect(boxOf("شروع")).toHaveTextContent("۱۴۰۵/۰۸/۰۹");
    expect(boxOf("هر جلسه")).toHaveTextContent("۹۰٬۰۰۰ تومان");
    expect(screen.getByRole("button", { name: "۱۲ جلسه" })).toHaveAttribute("aria-pressed", "true");
  });

  it("Buy_AnotherNumber_ChangesTheDaysAndThePriceAtOnce", async () => {
    renderBuy();

    fireEvent.click(await screen.findByRole("button", { name: "۱۰ جلسه" }));
    expect(boxOf("مهلت")).toHaveTextContent("۳۰ روز");
    expect(screen.getByRole("button", { name: "پرداخت ۹۰۰٬۰۰۰ تومان" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "یک جلسه بیشتر" }));
    expect(sessions()).toHaveTextContent("۱۱ جلسه");
    expect(boxOf("مهلت")).toHaveTextContent("۴۵ روز");
    expect(screen.getByRole("button", { name: "پرداخت ۹۹۰٬۰۰۰ تومان" })).toBeInTheDocument();
  });

  it("Buy_AtTheLeastAndTheMost_GoesNoFurther", async () => {
    renderBuy({
      "GET /api/site/me/purchases/offer": () => json(200, planOffer({ suggestedSessions: 6 })),
    });

    fireEvent.click(await screen.findByRole("button", { name: "یک جلسه کمتر" }));
    expect(sessions()).toHaveTextContent("۵ جلسه");
    expect(screen.getByRole("button", { name: "یک جلسه کمتر" })).toBeDisabled();

    fireEvent.click(screen.getByRole("button", { name: "۳۰ جلسه" }));
    expect(screen.getByRole("button", { name: "یک جلسه بیشتر" })).toBeDisabled();
    expect(boxOf("مهلت")).toHaveTextContent("۷۰ روز");
  });

  it("Buy_Pay_StartsOnePurchaseAndLeavesForItsAddress", async () => {
    const { requestsTo } = renderBuy();

    fireEvent.click(await screen.findByRole("button", { name: "۱۶ جلسه" }));
    fireEvent.click(screen.getByRole("button", { name: /^پرداخت/ }));

    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledExactlyOnceWith(payUrl));
    const started = requestsTo("POST", "/api/site/me/purchases");
    expect(started).toHaveLength(1);
    expect(await started[0]!.json()).toEqual({ sessionCount: 16 });
    // On its way out: a second press must not open a second payment.
    expect(screen.getByRole("button", { name: "در حال رفتن به درگاه…" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "۸ جلسه" })).toBeDisabled();
  });

  // ---- A discount code (BUSINESS_RULES.md §3 *Discount codes*, roadmap 17.8) ----

  const discounted = "GET /api/site/me/purchases/discounted-price";
  /** As the server does: 20% off what so many sessions cost at 90,000 each. */
  const twentyPercent: Handler = (request) => {
    const query = new URL(request.url).searchParams;
    const fullPrice = Number(query.get("SessionCount")) * 90_000;
    return json(200, {
      code: "YALDA",
      fullPrice,
      discountAmount: fullPrice / 5,
      price: (fullPrice * 4) / 5,
    });
  };

  async function applyCode(code: string) {
    fireEvent.click(await screen.findByRole("button", { name: "کد تخفیف دارم" }));
    fireEvent.change(screen.getByLabelText("کد تخفیف"), { target: { value: code } });
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));
  }

  it("Buy_WithACode_ShowsThePriceBeforeAndAfterAndPaysWhatIsLeft", async () => {
    const { requestsTo } = renderBuy({
      [discounted]: twentyPercent,
      "POST /api/site/me/purchases": () =>
        json(200, { id: purchaseId, payUrl, amount: 864_000, startDate: planOffer().startDate }),
    });

    await applyCode("yalda");

    expect(await screen.findByText(/۲۱۶٬۰۰۰ تومان تخفیف/)).toBeInTheDocument();
    expect(screen.getByText("۱٬۰۸۰٬۰۰۰ تومان")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان" }));

    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledExactlyOnceWith(payUrl));
    expect(await requestsTo("POST", "/api/site/me/purchases")[0]!.json()).toEqual({
      sessionCount: 12,
      discountCode: "YALDA",
    });
  });

  it("Buy_ACodeTypedAndNotApplied_HoldsThePaymentBack", async () => {
    renderBuy({ [discounted]: twentyPercent });

    fireEvent.click(await screen.findByRole("button", { name: "کد تخفیف دارم" }));
    fireEvent.change(screen.getByLabelText("کد تخفیف"), { target: { value: "YALDA" } });

    expect(screen.getByRole("button", { name: /^پرداخت/ })).toBeDisabled();
    expect(screen.getByText(/«اعمال» را بزنید/)).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("کد تخفیف"), { target: { value: "" } });
    expect(screen.getByRole("button", { name: /^پرداخت/ })).toBeEnabled();
  });

  it("Buy_AnotherNumberWithACode_AsksAgainAndTakingItOffGivesTheFullPriceBack", async () => {
    renderBuy({ [discounted]: twentyPercent });
    await applyCode("YALDA");
    await screen.findByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان" });

    fireEvent.click(screen.getByRole("button", { name: "۱۰ جلسه" }));
    expect(await screen.findByRole("button", { name: "پرداخت ۷۲۰٬۰۰۰ تومان" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "برداشتن" }));
    expect(screen.getByRole("button", { name: "پرداخت ۹۰۰٬۰۰۰ تومان" })).toBeEnabled();
  });

  it("Buy_ACodeThatDoesNotFit_SaysWhy", async () => {
    renderBuy({ [discounted]: () => problem(422, "Discounts.AlreadyUsed") });

    await applyCode("YALDA");

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "از این کد تخفیف قبلاً استفاده شده است. هر عضو یک بار می‌تواند.",
    );
    expect(screen.getByRole("button", { name: /^پرداخت/ })).toBeDisabled();
    expect(screen.getByText("برای خرید بدون کد، آن را پاک کنید.")).toBeInTheDocument();
  });

  it("Buy_TheCodeIsStoppedMeanwhile_SaysSoAndAsksAboutItAgain", async () => {
    let isStopped = false;
    renderBuy({
      [discounted]: (request) =>
        isStopped ? problem(422, "Discounts.Stopped") : twentyPercent(request),
      "POST /api/site/me/purchases": () => {
        isStopped = true;
        return problem(422, "Discounts.Stopped");
      },
    });
    await applyCode("YALDA");
    fireEvent.click(await screen.findByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان" }));

    await waitFor(() =>
      expect(
        screen.queryByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان" }),
      ).not.toBeInTheDocument(),
    );
    expect(screen.getAllByText("این کد تخفیف دیگر فعال نیست.").length).toBeGreaterThan(0);
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("Buy_SeenAgainAfterLeavingForTheBank_AsksWhatBecameOfThePurchase", async () => {
    const { router } = renderBuy();
    fireEvent.click(await screen.findByRole("button", { name: /^پرداخت/ }));
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalled());

    act(() => void document.dispatchEvent(new Event("visibilitychange")));

    expect(await screen.findByText("نتیجهٔ پرداخت هنوز معلوم نیست")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/purchases/${purchaseId}`);
  });

  it("Buy_TheGatewayDoesNotAnswer_SaysSoAndCanBeTriedAgain", async () => {
    renderBuy({
      "POST /api/site/me/purchases": () => problem(422, "OnlinePayments.GatewayUnavailable"),
    });

    fireEvent.click(await screen.findByRole("button", { name: /^پرداخت/ }));

    expect(await screen.findByRole("alert")).toHaveTextContent("پولی کم نشد");
    expect(screen.getByRole("button", { name: /^پرداخت/ })).toBeEnabled();
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("Buy_ThePriceWasChangedMeanwhile_ShowsTheNewOneInsteadOfLeavingToPayIt", async () => {
    let sessionPrice = 90_000;
    renderBuy({
      "GET /api/site/me/purchases/offer": () => json(200, planOffer({ sessionPrice })),
      "POST /api/site/me/purchases": () =>
        json(200, {
          id: purchaseId,
          payUrl,
          amount: 12 * sessionPrice,
          startDate: planOffer().startDate,
        }),
    });
    const oldPrice = await screen.findByRole("button", { name: "پرداخت ۱٬۰۸۰٬۰۰۰ تومان" });

    sessionPrice = 100_000;
    fireEvent.click(oldPrice);

    const newPrice = await screen.findByRole("button", { name: "پرداخت ۱٬۲۰۰٬۰۰۰ تومان" });
    expect(screen.getByRole("alert")).toHaveTextContent("شرایط این خرید همین حالا عوض شد");
    expect(leaveForPayment).not.toHaveBeenCalled();

    fireEvent.click(newPrice);
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledExactlyOnceWith(payUrl));
  });

  it("Buy_AnotherPlanWasRecordedMeanwhile_ShowsTheNewFirstDayInsteadOfLeavingToPay", async () => {
    let startDate = "2026-10-31";
    renderBuy({
      "GET /api/site/me/purchases/offer": () => json(200, planOffer({ startDate })),
      "POST /api/site/me/purchases": () =>
        json(200, { id: purchaseId, payUrl, amount: 1_080_000, startDate }),
    });
    const pay = await screen.findByRole("button", { name: /^پرداخت/ });

    // The payment they made a minute ago became a plan while this page was open.
    startDate = "2026-12-15";
    fireEvent.click(pay);

    expect(await screen.findByRole("alert")).toHaveTextContent("روز شروع تازه را ببینید");
    expect(boxOf("شروع")).toHaveTextContent("۱۴۰۵/۰۹/۲۴");
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("Buy_AnEarlierPaymentTurnsOutPaid_LeadsToThatPlanAndNotToAnotherPayment", async () => {
    renderBuy({
      "POST /api/site/me/purchases": () => problem(422, "OnlinePayments.EarlierPaymentRecorded"),
    });

    fireEvent.click(await screen.findByRole("button", { name: /^پرداخت/ }));

    expect(await screen.findByText(/پلن آن همین حالا ثبت شد/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "صفحهٔ اول" })).toHaveAttribute("href", "/");
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("Buy_RefusedAsItStarts_SaysWhyInPlaceOfTheButton", async () => {
    let refusal: string | null = null;
    renderBuy({
      "GET /api/site/me/purchases/offer": () => json(200, planOffer({ refusal })),
      "POST /api/site/me/purchases": () => problem(409, "OnlinePayments.TooManyPlansWaiting"),
    });
    const pay = await screen.findByRole("button", { name: /^پرداخت/ });

    // The desk sold them a plan while this page was open.
    refusal = "OnlinePayments.TooManyPlansWaiting";
    fireEvent.click(pay);

    expect(await screen.findByRole("link", { name: "صفحهٔ اول" })).toBeInTheDocument();
    expect(screen.getByText(/۳ پلن در صف دارید/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
  });

  it.each([
    ["OnlinePayments.Closed", "خرید آنلاین هنوز باز نشده است"],
    ["OnlinePayments.TooManyPlansWaiting", "۳ پلن در صف دارید"],
    ["OnlinePayments.EarlierPaymentUnsettled", "در حال تأیید بانک است"],
    ["OnlinePayments.MembersOnly", "برای اولین خرید به پذیرش باشگاه بیایید"],
  ])("Buy_WhenRefused_SaysWhyWithoutAPayButton: %s", async (refusal, message) => {
    renderBuy({ "GET /api/site/me/purchases/offer": () => json(200, planOffer({ refusal })) });

    expect(await screen.findByText(new RegExp(message))).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
    expect(screen.queryAllByRole("link", { name: "آدرس و تلفن باشگاه" })).toHaveLength(
      refusal === "OnlinePayments.MembersOnly" ? 1 : 0,
    );
  });

  // ---- «می‌خواهید پلن بعدی را هم بخرید؟» ----

  const waiting = (id: string, totalSessions: number) => ({
    ...plan,
    id,
    totalSessions,
    usedSessions: 0,
    remainingSessions: totalSessions,
    startDate: "2026-11-24",
    endDate: "2027-01-07",
    status: "Upcoming",
  });

  it("Buy_WithAPlanInTheLine_SaysWhatTheyHaveAndAsksFirst", async () => {
    renderBuy({
      "GET /api/site/me/plan": () => json(200, { current: plan, waiting: [waiting("w1", 16)] }),
    });

    expect(await screen.findByRole("heading", { name: "یک پلن در صف دارید" })).toBeInTheDocument();
    const rows = within(screen.getByRole("list", { name: "پلن‌های شما" })).getAllByRole("listitem");
    expect(rows).toHaveLength(2);
    expect(rows[0]).toHaveTextContent("پلن باز");
    expect(rows[0]).toHaveTextContent("۸ جلسه مانده، تا ۱۴۰۵/۰۹/۰۲");
    expect(rows[1]).toHaveTextContent("۱۶ جلسه - ۴۵ روزه");
    expect(rows[1]).toHaveTextContent("بعد از تمام شدن پلن قبلی شروع می‌شود");
    expect(screen.getByText("می‌خواهید پلن بعدی را هم بخرید؟")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "نه، صفحهٔ اول" })).toHaveAttribute("href", "/");

    fireEvent.click(screen.getByRole("button", { name: "ادامه" }));
    fireEvent.click(screen.getByRole("button", { name: /^پرداخت/ }));
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledExactlyOnceWith(payUrl));
  });

  it("Buy_WithNoPlanRunningAndTwoInTheLine_SaysWhenTheFirstStarts", async () => {
    renderBuy({
      "GET /api/site/me/plan": () =>
        json(200, { current: waiting("w1", 16), waiting: [waiting("w2", 8)] }),
    });

    expect(await screen.findByRole("heading", { name: "۲ پلن در صف دارید" })).toBeInTheDocument();
    const rows = within(screen.getByRole("list", { name: "پلن‌های شما" })).getAllByRole("listitem");
    expect(rows[0]).toHaveTextContent("از ۱۴۰۵/۰۹/۰۳ شروع می‌شود");
    expect(rows[1]).toHaveTextContent("بعد از تمام شدن پلن قبلی شروع می‌شود");
    expect(screen.queryByText("پلن باز")).not.toBeInTheDocument();
  });

  it("Buy_BackFromChargingForAPlan_IsNotAskedAgain", async () => {
    renderBuy(
      { "GET /api/site/me/plan": () => json(200, { current: plan, waiting: [waiting("w1", 16)] }) },
      "/buy?sessions=20",
    );

    expect(await screen.findByRole("button", { name: /^پرداخت/ })).toBeInTheDocument();
    expect(sessions()).toHaveTextContent("۲۰ جلسه");
    expect(screen.queryByText(/پلن بعدی را هم بخرید/)).not.toBeInTheDocument();
  });

  it("Buy_WithOnlyAPlanRunning_AsksNothing", async () => {
    renderBuy({ "GET /api/site/me/plan": () => json(200, { current: plan, waiting: [] }) });

    expect(await screen.findByRole("button", { name: /^پرداخت/ })).toBeEnabled();
    expect(screen.queryByText(/پلن بعدی را هم بخرید/)).not.toBeInTheDocument();
  });

  it("Buy_APlanBoughtSinceTheHomeWasRead_IsAskedAbout", async () => {
    let inTheLine: unknown[] = [];
    const { router } = renderBuy({
      "GET /api/site/me/plan": () => json(200, { current: plan, waiting: inTheLine }),
    });
    await screen.findByRole("button", { name: /^پرداخت/ });

    // The copy kept from before says there is nothing in the line.
    await act(() => router.navigate("/"));
    await screen.findByRole("link", { name: "خرید پلن جدید" });
    inTheLine = [waiting("w1", 16)];
    await act(() => router.navigate("/buy"));

    expect(await screen.findByRole("heading", { name: "یک پلن در صف دارید" })).toBeInTheDocument();
  });

  it("Buy_ThePlanIsWrittenWhileTheyAreAtTheBank_StillAsksWhatBecameOfThePurchase", async () => {
    // The plans are read again as the page is seen again; the question must not take its place.
    let inTheLine: unknown[] = [];
    const { router } = renderBuy({
      "GET /api/site/me/plan": () => json(200, { current: plan, waiting: inTheLine }),
    });
    fireEvent.click(await screen.findByRole("button", { name: /^پرداخت/ }));
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalled());

    inTheLine = [waiting("w1", 12)];
    act(() => void document.dispatchEvent(new Event("visibilitychange")));

    await waitFor(() => expect(router.state.location.pathname).toBe(`/purchases/${purchaseId}`));
  });

  it("Buy_ATrainerWhoIsNoMember_GoesHome", async () => {
    const me = { member: null, trainer };
    mockApi({ ...emptyHome, "GET /api/site/me": () => json(200, me) });
    const { router } = renderSite("/buy", { access: siteAccess(me) });

    await waitFor(() => expect(router.state.location.pathname).toBe("/"));
  });

  it("Buy_SignedOut_IsRememberedForAfterSigningIn", () => {
    mockApi({});
    renderSite("/buy");

    expect(screen.getByRole("heading", { name: "ورود یا ثبت‌نام" })).toBeInTheDocument();
    expect(returnToStore.target()).toBe("/buy");
    returnToStore.clear();
  });
});

describe("the way to the buying page, on «اشتراک من»", () => {
  async function planCard(refusal: string | null, current: unknown) {
    const { requestsTo } = mockApi({
      ...emptyHome,
      "GET /api/site/me": () => json(200, siteAccess().me),
      "GET /api/site/me/plan": () => json(200, { current, waiting: [] }),
      "GET /api/site/me/purchases/offer": () => json(200, planOffer({ refusal })),
    });
    renderSite("/", { access: siteAccess() });
    const heading = await screen.findByRole("heading", { name: "اشتراک من" });
    await waitFor(() =>
      expect(requestsTo("GET", "/api/site/me/purchases/offer").length).toBeGreaterThan(0),
    );
    return within(heading.closest<HTMLElement>("[data-slot='card']")!);
  }

  it("MyPlan_WithAPlan_OffersToBuyANewOne", async () => {
    const card = await planCard(null, plan);

    expect(await card.findByRole("link", { name: "خرید پلن جدید" })).toHaveAttribute(
      "href",
      "/buy",
    );
  });

  it.each([null, { ...plan, isSingleSession: true }])(
    "MyPlan_WithoutAPlanOfTheirOwn_OffersToBuy",
    async (current) => {
      const card = await planCard(null, current);

      expect(await card.findByRole("link", { name: "خرید پلن" })).toHaveAttribute("href", "/buy");
    },
  );

  it("MyPlan_ASiteUser_ReadsWhereTheFirstPlanIsBought", async () => {
    const card = await planCard("OnlinePayments.MembersOnly", null);

    expect(await card.findByText(/برای اولین خرید به پذیرش/)).toBeInTheDocument();
    expect(card.queryByRole("link")).not.toBeInTheDocument();
  });

  it("MyPlan_WhileAPaymentIsBeingVerified_SaysItHasCome", async () => {
    const card = await planCard("OnlinePayments.EarlierPaymentUnsettled", null);

    expect(await card.findByText(/پرداخت قبلی شما به باشگاه رسیده/)).toBeInTheDocument();
    expect(card.queryByRole("link")).not.toBeInTheDocument();
  });

  it("MyPlan_WithAFullLine_SaysWhyThereIsNoButton", async () => {
    const card = await planCard("OnlinePayments.TooManyPlansWaiting", plan);

    expect(await card.findByText(/۳ پلن در صف دارید/)).toBeInTheDocument();
    expect(card.queryByRole("link")).not.toBeInTheDocument();
  });

  it("MyPlan_WhileBuyingIsClosed_SaysNothingOfIt", async () => {
    const card = await planCard("OnlinePayments.Closed", plan);

    expect(await card.findByText("فعال")).toBeInTheDocument();
    expect(card.queryByRole("link")).not.toBeInTheDocument();
    expect(card.queryByText(/خرید آنلاین/)).not.toBeInTheDocument();
  });
});
