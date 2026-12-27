import { act, cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";

import { currentlyInsidePage, guestInsideRow, guestVisit } from "@/test/attendance";
import { cafePage, orderOnAccount, proteinShake, walkInOrder, water } from "@/test/cafe";
import { json, mockApi, problem, session, signedInHandlers, staffUser } from "@/test/mockApi";
import { membersPage, reza } from "@/test/members";
import { confirmMoneyReceived, pickMethod } from "@/test/payments";
import { renderApp } from "@/test/renderApp";
import { walletHandlers } from "@/test/wallets";

const menu = {
  ...signedInHandlers(staffUser),
  "GET /api/cafe/products": () => cafePage([water, proteinShake]),
  // Asked again after every sale; without an answer each test would wait out the query's retry.
  "GET /api/attendance/currently-inside": () => currentlyInsidePage([]),
};

/** The product's button in the grid, not the cart's buttons that also carry its name. */
function productButton(name: string) {
  return within(screen.getByRole("region", { name: "نوشیدنی" })).getByRole("button", {
    name: new RegExp(name),
  });
}

describe("CafeTillPage", () => {
  it("Till_Loaded_AsksOnlyForSellableProducts", async () => {
    const api = mockApi(menu);

    renderApp("/cafe", { session: session() });

    expect(await screen.findByRole("region", { name: "نوشیدنی" })).toBeInTheDocument();
    const url = new URL(api.requestsTo("GET", "/api/cafe/products")[0]!.url);
    // BUSINESS_RULES.md §8: the till never offers a ناموجود item.
    expect(url.searchParams.get("IsActive")).toBe("true");
  });

  it("Till_SameProductTappedTwice_RaisesTheQuantityInsteadOfAddingALine", async () => {
    mockApi(menu);
    renderApp("/cafe", { session: session() });

    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("آب معدنی"));
    fireEvent.click(productButton("آب معدنی"));

    const cart = screen.getByRole("list", { name: "سبد خرید" });
    expect(within(cart).getAllByRole("listitem")).toHaveLength(1);
    expect(screen.getByLabelText("تعداد آب معدنی")).toHaveValue("۲");
    expect(within(cart).getByText("۵۰٬۰۰۰ تومان")).toBeInTheDocument();
  });

  it("Till_QuantityTypedWithPersianDigits_UpdatesTheTotal", async () => {
    mockApi(menu);
    renderApp("/cafe", { session: session() });

    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("آب معدنی"));
    fireEvent.change(screen.getByLabelText("تعداد آب معدنی"), { target: { value: "۴" } });

    const total = screen.getByText("جمع کل").parentElement!;
    expect(total).toHaveTextContent("۱۰۰٬۰۰۰ تومان");
  });

  it("Till_WalkInSale_SendsTheWholeTotalAsPaymentAndClearsTheCart", async () => {
    const api = mockApi({
      ...menu,
      "POST /api/cafe/orders": () => json(201, walkInOrder),
    });
    renderApp("/cafe", { session: session() });

    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("آب معدنی"));
    fireEvent.click(productButton("آب معدنی"));

    // A walk-in customer pays everything now (§8), so the amount is the total and locked.
    expect(screen.getByLabelText("مبلغ دریافتی (تومان)")).toBeDisabled();
    pickMethod(document.body);
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));
    await confirmMoneyReceived();

    expect(await screen.findByRole("status")).toHaveTextContent("سفارش ۵۰٬۰۰۰ تومان ثبت شد.");
    const [request] = api.requestsTo("POST", "/api/cafe/orders");
    expect(await request!.json()).toEqual({
      memberId: null,
      items: [{ productId: water.id, quantity: 2 }],
      payment: { amount: "50000.00", method: "Cash", referenceNumber: null },
      requestId: expect.any(String),
      leaveWallet: false,
    });
    expect(screen.getByText("سبد خالی است. روی محصول‌ها بزنید.")).toBeInTheDocument();
  });

  it("Till_WalkInWithNoMethodPicked_AsksForOneAndSendsNothing", async () => {
    const api = mockApi({ ...menu });
    renderApp("/cafe", { session: session() });

    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("آب معدنی"));
    expect(screen.getByLabelText("روش پرداخت")).toHaveValue("");
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

    expect(await screen.findByText("روش پرداخت را انتخاب کنید.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/cafe/orders")).toHaveLength(0);
  });

  it("Till_WalkInAnsweredNo_SendsNothingAndKeepsTheCart", async () => {
    const api = mockApi({ ...menu });
    renderApp("/cafe", { session: session() });

    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("آب معدنی"));
    pickMethod(document.body, "Card");
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

    const dialog = await screen.findByRole("dialog", { name: "آیا پول دریافت شد؟" });
    expect(dialog).toHaveTextContent("۲۵٬۰۰۰ تومان");
    expect(dialog).toHaveTextContent("کارت");
    fireEvent.click(within(dialog).getByRole("button", { name: "خیر، برگرد" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(api.requestsTo("POST", "/api/cafe/orders")).toHaveLength(0);
    expect(screen.getByLabelText("تعداد آب معدنی")).toBeInTheDocument();
  });

  it("Till_MemberWithTheAmountCleared_PutsTheWholeOrderOnTheAccount", async () => {
    const api = mockApi({
      ...menu,
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      "POST /api/cafe/orders": () => json(201, orderOnAccount),
    });
    renderApp(`/cafe?member=${reza.id}`, { session: session() });

    expect(await screen.findByText("رضا احمدی")).toBeInTheDocument();
    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("شیک پروتئین"));
    fireEvent.change(screen.getByLabelText("مبلغ دریافتی (تومان)"), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

    expect(await screen.findByRole("status")).toHaveTextContent(
      "۱۲۰٬۰۰۰ تومان به حساب رضا احمدی رفت.",
    );
    const [request] = api.requestsTo("POST", "/api/cafe/orders");
    expect(await request!.json()).toEqual({
      memberId: reza.id,
      items: [{ productId: proteinShake.id, quantity: 1 }],
      payment: null,
      requestId: expect.any(String),
      leaveWallet: false,
    });
  });

  it("Till_MemberPaysPart_SendsThatAmountAndSaysWhatStaysOnTheAccount", async () => {
    const api = mockApi({
      ...menu,
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      "POST /api/cafe/orders": () =>
        json(201, { ...orderOnAccount, netPaid: 50000, outstanding: 70000 }),
    });
    renderApp(`/cafe?member=${reza.id}`, { session: session() });

    await screen.findByText("رضا احمدی");
    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("شیک پروتئین"));
    fireEvent.change(screen.getByLabelText("مبلغ دریافتی (تومان)"), {
      target: { value: "۵۰۰۰۰" },
    });

    expect(screen.getByText("۷۰٬۰۰۰ تومان به حساب رضا احمدی می‌رود.")).toBeInTheDocument();
    pickMethod(document.body, "Card");
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));
    await confirmMoneyReceived();

    await screen.findByRole("status");
    const [request] = api.requestsTo("POST", "/api/cafe/orders");
    expect((await request!.json()).payment).toEqual({
      amount: "50000",
      method: "Card",
      referenceNumber: null,
    });
  });

  it("Till_MemberPaysMoreThanTheTotal_IsRefusedBeforeSending", async () => {
    const api = mockApi({
      ...menu,
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
    });
    renderApp(`/cafe?member=${reza.id}`, { session: session() });

    await screen.findByText("رضا احمدی");
    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("آب معدنی"));
    fireEvent.change(screen.getByLabelText("مبلغ دریافتی (تومان)"), {
      target: { value: "30000" },
    });
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

    expect(await screen.findByText("مبلغ پرداختی از مبلغ سفارش بیشتر است.")).toBeInTheDocument();
    expect(api.requestsTo("POST", "/api/cafe/orders")).toHaveLength(0);
  });

  it("Till_ProductSwitchedOffMeanwhile_ShowsThePersianErrorAndKeepsTheCart", async () => {
    const api = mockApi({
      ...menu,
      "POST /api/cafe/orders": () => problem(422, "Products.Inactive"),
    });
    renderApp("/cafe", { session: session() });

    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("آب معدنی"));
    pickMethod(document.body);
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));
    await confirmMoneyReceived();

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "این محصول غیرفعال است و قابل فروش نیست.",
    );
    expect(screen.getByLabelText("تعداد آب معدنی")).toBeInTheDocument();
    // The menu is asked for again, so a product switched off since it loaded drops out.
    await waitFor(() => expect(api.requestsTo("GET", "/api/cafe/products")).toHaveLength(2));
  });

  it("Till_MemberFoundBySearch_BecomesTheCustomer", async () => {
    mockApi({
      ...menu,
      "GET /api/members": () => membersPage([reza]),
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
    });
    const { router } = renderApp("/cafe", { session: session() });

    fireEvent.change(await screen.findByLabelText("جستجوی عضو"), { target: { value: "رضا" } });
    fireEvent.click(await screen.findByRole("button", { name: /رضا احمدی/ }));

    await waitFor(() => expect(router.state.location.search).toBe(`?member=${reza.id}`));
    expect(await screen.findByRole("button", { name: "مشتری آزاد" })).toBeInTheDocument();
  });

  it("Till_GuestInsideChosen_PutsTheOrderOnTheirVisitWithNoMember", async () => {
    // A guest the gym let in (BUSINESS_RULES.md §7 *Guest visit*): listed under the search, and
    // their order goes on their visit under their name, unpaid until they leave.
    const visit = guestVisit("مریم احمدی");
    const api = mockApi({
      ...menu,
      "GET /api/attendance/currently-inside": () => currentlyInsidePage([guestInsideRow(visit)]),
      "POST /api/cafe/orders": () =>
        json(201, {
          ...orderOnAccount,
          memberId: null,
          memberFullName: null,
          guestName: "مریم احمدی",
          attendanceId: visit.id,
        }),
    });
    renderApp("/cafe", { session: session() });

    const guests = await screen.findByRole("region", { name: "مهمان‌های داخل باشگاه" });
    fireEvent.click(within(guests).getByRole("button", { name: /مریم احمدی/ }));
    expect(await screen.findByText("مهمان · کمد ۳")).toBeInTheDocument();
    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton("شیک پروتئین"));
    fireEvent.change(screen.getByLabelText("مبلغ دریافتی (تومان)"), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

    expect(await screen.findByRole("status")).toHaveTextContent(
      "۱۲۰٬۰۰۰ تومان به نام مریم احمدی ماند و پیش از خروج تسویه می‌شود.",
    );
    const [request] = api.requestsTo("POST", "/api/cafe/orders");
    expect(await request!.json()).toEqual({
      memberId: null,
      attendanceId: visit.id,
      items: [{ productId: proteinShake.id, quantity: 1 }],
      payment: null,
      requestId: expect.any(String),
      leaveWallet: false,
    });
  });
});

describe("CafeTillPage when an answer is lost", () => {
  const again = "همان سفارش است؛ دوباره ثبت کن";
  const inDoubt = /معلوم\s+نیست ثبت شده یا نه/;

  /** The first order is written but its answer never comes; the API then says what it has. */
  function answerLost(then: () => Response = () => problem(409, "CafeOrders.AlreadyEntered")) {
    let sent = 0;

    return {
      "POST /api/cafe/orders": () => {
        sent += 1;
        if (sent === 1) {
          throw new TypeError("Failed to fetch");
        }
        return then();
      },
    };
  }

  async function ringUp(product = "آب معدنی") {
    await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(productButton(product));
  }

  async function pay(button = "ثبت سفارش", method: "Cash" | "Card" = "Cash") {
    pickMethod(document.body, method);
    fireEvent.click(screen.getByRole("button", { name: button }));
    await confirmMoneyReceived();
  }

  async function sentIds(api: ReturnType<typeof mockApi>): Promise<string[]> {
    const bodies = await Promise.all(
      api.requestsTo("POST", "/api/cafe/orders").map((request) => request.clone().json()),
    );

    return bodies.map((body: { requestId: string }) => body.requestId);
  }

  it("Till_AnswerLostAndSentAgain_SendsTheSameIdAndSaysItWasEntered", async () => {
    const api = mockApi({ ...menu, ...answerLost() });
    renderApp("/cafe", { session: session() });
    await ringUp();
    await pay();

    // What was sold and for how much, so the desk knows which order is meant.
    const doubt = (await screen.findByText(inDoubt)).closest<HTMLElement>("[role=status]")!;
    expect(doubt).toHaveTextContent("«آب معدنی × ۱» ۲۵٬۰۰۰ تومان");
    expect(screen.getByLabelText("تعداد آب معدنی")).toBeInTheDocument();
    await pay(again);

    expect(
      await screen.findByText("این سفارش بار اول ثبت شده بود و دوباره ثبت نشد."),
    ).toBeInTheDocument();
    expect(screen.queryByText(inDoubt)).not.toBeInTheDocument();
    expect(screen.getByText("سبد خالی است. روی محصول‌ها بزنید.")).toBeInTheDocument();
    const [first, second] = await sentIds(api);
    expect(second).toBe(first);
    expect(sessionStorage).toHaveLength(0);
  });

  it("Till_AnswerLostAndTheFirstNeverArrived_IsWrittenBySendingAgain", async () => {
    mockApi({ ...menu, ...answerLost(() => json(201, walkInOrder)) });
    renderApp("/cafe", { session: session() });
    await ringUp();
    await pay();
    await screen.findByText(inDoubt);
    await pay(again);

    expect(await screen.findByText("سفارش ۵۰٬۰۰۰ تومان ثبت شد.")).toBeInTheDocument();
    expect(screen.queryByText(inDoubt)).not.toBeInTheDocument();
  });

  it("Till_AnswerLostAndThePageReloaded_StillAsksAboutThatOrder", async () => {
    const api = mockApi({ ...menu, ...answerLost() });
    renderApp("/cafe", { session: session() });
    await ringUp();
    await pay();
    await screen.findByText(inDoubt);
    cleanup();
    renderApp("/cafe", { session: session() });

    expect(await screen.findByText(inDoubt)).toBeInTheDocument();
    await ringUp();
    await pay(again);

    await screen.findByText("این سفارش بار اول ثبت شده بود و دوباره ثبت نشد.");
    const [first, second] = await sentIds(api);
    expect(second).toBe(first);
  });

  it("Till_TheDeskSaysItIsAnotherOrder_SendsAnIdOfItsOwn", async () => {
    const api = mockApi({ ...menu, ...answerLost(() => json(201, walkInOrder)) });
    renderApp("/cafe", { session: session() });
    await ringUp();
    await pay();
    fireEvent.click(await screen.findByRole("button", { name: "این یکی جدا از آن است" }));
    expect(screen.queryByText(inDoubt)).not.toBeInTheDocument();
    await pay();

    await screen.findByText("سفارش ۵۰٬۰۰۰ تومان ثبت شد.");
    const [first, second] = await sentIds(api);
    expect(second).not.toBe(first);
  });

  it("Till_SentAgainWithAnotherCart_KeepsItAndTheNextTryIsItsOwnOrder", async () => {
    // The first one is written and this one is not, so this one must still be there to enter.
    const answers = [
      () => problem(409, "CafeOrders.AlreadyEnteredDifferently"),
      () => json(201, walkInOrder),
    ];
    const api = mockApi({ ...menu, ...answerLost(() => answers.shift()!()) });
    renderApp("/cafe", { session: session() });
    await ringUp();
    await pay();
    await screen.findByText(inDoubt);
    await ringUp("شیک پروتئین");
    await pay(again);

    expect(await screen.findByRole("alert")).toHaveTextContent("این یکی ثبت نشد");
    expect(screen.queryByText(inDoubt)).not.toBeInTheDocument();
    expect(screen.getByLabelText("تعداد شیک پروتئین")).toBeInTheDocument();
    await pay();

    await screen.findByText("سفارش ۵۰٬۰۰۰ تومان ثبت شد.");
    const [first, second, third] = await sentIds(api);
    expect(second).toBe(first);
    expect(third).not.toBe(first);
  });

  it("Till_AnswerLostForOneBuyer_IsNotAskedOfTheNext", async () => {
    const api = mockApi({
      ...menu,
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      ...answerLost(() => json(201, walkInOrder)),
    });
    const { router } = renderApp(`/cafe?member=${reza.id}`, { session: session() });
    await screen.findByText("رضا احمدی");
    await ringUp();
    await pay();
    await screen.findByText(inDoubt);

    fireEvent.click(screen.getByRole("button", { name: "مشتری آزاد" }));
    await waitFor(() => expect(screen.queryByText(inDoubt)).not.toBeInTheDocument());
    await pay();
    await screen.findByText("سفارش ۵۰٬۰۰۰ تومان ثبت شد.");
    const [first, second] = await sentIds(api);
    expect(second).not.toBe(first);

    // Reza's is still waiting for its answer.
    await act(() => router.navigate(`/cafe?member=${reza.id}`));
    expect(await screen.findByText(inDoubt)).toBeInTheDocument();
  });

  it("Till_WalletPaidPartAndTheAnswerLost_IsSentAgainAsItWasThoughTheWalletIsEmptyNow", async () => {
    let balance = 10000;
    const lost = answerLost();
    const api = mockApi({
      ...menu,
      ...walletHandlers(reza.id, balance),
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      [`GET /api/members/${reza.id}/wallet`]: () =>
        json(200, { balance, payableDebt: 0, wasChargedOnline: false }),
      "POST /api/cafe/orders": () => {
        balance = 0;
        return lost["POST /api/cafe/orders"]();
      },
    });
    renderApp(`/cafe?member=${reza.id}`, { session: session() });
    await screen.findByText("رضا احمدی");
    await ringUp();
    const comesOff = "۱۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۰ تومان در آن می‌ماند.";
    await screen.findByText(comesOff);
    await pay();

    await screen.findByText(inDoubt);
    await waitFor(() =>
      expect(api.requestsTo("GET", `/api/members/${reza.id}/wallet`).length).toBeGreaterThan(1),
    );
    // The balance on screen is already without this order. Worked out from it, the desk would ask for
    // the whole price and the second would no longer be the same order.
    expect(screen.getByText(comesOff)).toBeInTheDocument();
    expect(screen.getByLabelText("مبلغ دریافتی (تومان)")).toHaveValue("۱۵٬۰۰۰");
    // Ticked now it would be another order than the one that may be written already.
    expect(screen.getByLabelText("این بار از کیف پول کم نشود")).toBeDisabled();

    // The same after a reload, when the page itself remembers nothing: rung up again, it asks for
    // what was handed over the first time.
    cleanup();
    renderApp(`/cafe?member=${reza.id}`, { session: session() });
    await screen.findByText(inDoubt);
    await screen.findByText("رضا احمدی");
    await ringUp();
    expect(await screen.findByText(comesOff)).toBeInTheDocument();
    expect(screen.getByLabelText("مبلغ دریافتی (تومان)")).toHaveValue("۱۵٬۰۰۰");
    await pay(again);

    await screen.findByText("این سفارش بار اول ثبت شده بود و دوباره ثبت نشد.");
    const [first, second] = await Promise.all(
      api.requestsTo("POST", "/api/cafe/orders").map((request) => request.clone().json()),
    );
    expect(second).toEqual(first);
  });

  it("Till_SentWithTheWalletLeftAlone_StaysSoUntilItIsAnotherOrder", async () => {
    const api = mockApi({
      ...menu,
      ...walletHandlers(reza.id, 10000),
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      ...answerLost(() => json(201, { ...orderOnAccount, netPaid: 0 })),
    });
    renderApp(`/cafe?member=${reza.id}`, { session: session() });
    await ringUp();
    const leave = await screen.findByLabelText("این بار از کیف پول کم نشود");
    fireEvent.click(leave);
    fireEvent.change(screen.getByLabelText("مبلغ دریافتی (تومان)"), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

    await screen.findByText(inDoubt);
    expect(leave).toBeChecked();
    expect(leave).toBeDisabled();
    expect(screen.getByText(/^کیف پول دست نمی‌خورد/)).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "این یکی جدا از آن است" }));
    expect(leave).toBeEnabled();
    fireEvent.click(leave);
    expect(leave).not.toBeChecked();
    expect(api.requestsTo("POST", "/api/cafe/orders")).toHaveLength(1);
  });

  it("Till_RefusedByTheApi_LeavesNothingInDoubt", async () => {
    mockApi({ ...menu, "POST /api/cafe/orders": () => problem(422, "Products.Inactive") });
    renderApp("/cafe", { session: session() });
    await ringUp();
    await pay();

    await screen.findByRole("alert");
    expect(screen.queryByText(inDoubt)).not.toBeInTheDocument();
    expect(sessionStorage).toHaveLength(0);
  });

  it("Till_TwoOrdersOneAfterTheOther_EachHasItsOwnId", async () => {
    const api = mockApi({ ...menu, "POST /api/cafe/orders": () => json(201, walkInOrder) });
    renderApp("/cafe", { session: session() });
    await ringUp();
    await pay();
    await screen.findByText("سفارش ۵۰٬۰۰۰ تومان ثبت شد.");
    await ringUp();
    await pay();

    await waitFor(() => expect(api.requestsTo("POST", "/api/cafe/orders")).toHaveLength(2));
    const [first, second] = await sentIds(api);
    expect(second).not.toBe(first);
  });
});
