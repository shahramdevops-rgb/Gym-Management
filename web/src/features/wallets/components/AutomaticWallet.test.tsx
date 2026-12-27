import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { currentlyInsidePage, insideRow, cardioCharge, openVisit } from "@/test/attendance";
import { cafePage, orderOnAccount, proteinShake } from "@/test/cafe";
import { allLockers, heldLocker, lockerId, lockersPage } from "@/test/lockers";
import { memberDebt, membersPage, reza } from "@/test/members";
import { json, mockApi, problem, session, signedInHandlers, staffUser } from "@/test/mockApi";
import type { Handler } from "@/test/mockApi";
import { confirmMoneyReceived, pickMethod } from "@/test/payments";
import { pricesResponse } from "@/test/prices";
import { renderApp } from "@/test/renderApp";
import { activeSubscription, subscriptionsPage } from "@/test/subscriptions";
import { walletHandlers } from "@/test/wallets";

// BUSINESS_RULES.md §18 *By itself* (roadmap 18.8): on every form that records something for a member
// with money on their wallet, what will come off it, the tick that leaves it alone, and what did.

const leaveIt = "این بار از کیف پول کم نشود";

async function bodyOf(request: Request | undefined): Promise<Record<string, unknown>> {
  return (await request!.clone().json()) as Record<string, unknown>;
}

describe("AutomaticWallet at the till", () => {
  function till(balance: number, saved: Partial<typeof orderOnAccount>) {
    const api = mockApi({
      ...signedInHandlers(staffUser),
      "GET /api/cafe/products": () => cafePage([proteinShake]),
      "GET /api/attendance/currently-inside": () => currentlyInsidePage([]),
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      ...walletHandlers(reza.id, balance),
      "POST /api/cafe/orders": () => json(201, { ...orderOnAccount, ...saved }),
    });
    renderApp(`/cafe?member=${reza.id}`, { session: session() });

    return api;
  }

  /** A shake of 120,000. */
  async function addShake() {
    const drinks = await screen.findByRole("region", { name: "نوشیدنی" });
    fireEvent.click(within(drinks).getByRole("button", { name: /شیک پروتئین/ }));
    await screen.findByLabelText(leaveIt);
  }

  const amount = () => screen.getByLabelText("مبلغ دریافتی (تومان)");
  const place = () => fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

  it("Till_WalletCoversTheOrder_AsksForNoMoneyAndNoMethod", async () => {
    const api = till(500000, { netPaid: 120000, outstanding: 0 });
    await addShake();

    expect(amount()).toHaveValue("۰");
    expect(
      screen.getByText("۱۲۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۳۸۰٬۰۰۰ تومان در آن می‌ماند."),
    ).toBeInTheDocument();
    expect(screen.queryByLabelText("روش پرداخت")).not.toBeInTheDocument();
    place();

    expect(
      await screen.findByText("سفارش ۱۲۰٬۰۰۰ تومان ثبت شد. ۱۲۰٬۰۰۰ تومان از کیف پول کم شد."),
    ).toBeInTheDocument();
    const [sent] = api.requestsTo("POST", "/api/cafe/orders");
    expect(await bodyOf(sent)).toMatchObject({ payment: null, leaveWallet: false });
  });

  it("Till_WalletCoversPart_AsksForTheRestInCash", async () => {
    const api = till(50000, { netPaid: 120000, outstanding: 0 });
    await addShake();

    expect(amount()).toHaveValue("۷۰٬۰۰۰");
    // «کیف پول» is no method here any more: nobody chooses it.
    expect(screen.queryByRole("option", { name: /کیف پول/ })).not.toBeInTheDocument();
    pickMethod(document.body, "Cash");
    place();
    await confirmMoneyReceived();

    expect(
      await screen.findByText("سفارش ۱۲۰٬۰۰۰ تومان ثبت شد. ۵۰٬۰۰۰ تومان از کیف پول کم شد."),
    ).toBeInTheDocument();
    const [sent] = api.requestsTo("POST", "/api/cafe/orders");
    expect(await bodyOf(sent)).toMatchObject({
      payment: { amount: "70000", method: "Cash", referenceNumber: null },
    });
  });

  it("Till_AmountTyped_SaysWhereTheRestGoes", async () => {
    till(50000, {});
    await addShake();

    fireEvent.change(amount(), { target: { value: "100000" } });
    expect(
      screen.getByText("۲۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۳۰٬۰۰۰ تومان در آن می‌ماند."),
    ).toBeInTheDocument();

    fireEvent.change(amount(), { target: { value: "" } });
    expect(
      screen.getByText("۵۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۷۰٬۰۰۰ تومان بدهی می‌ماند."),
    ).toBeInTheDocument();

    fireEvent.change(amount(), { target: { value: "120000" } });
    expect(screen.getByText("چیزی از کیف پول کم نمی‌شود.")).toBeInTheDocument();
  });

  it("Till_WalletLeftAlone_AsksForTheWholePriceAndTellsTheApi", async () => {
    const api = till(500000, { netPaid: 120000, outstanding: 0 });
    await addShake();

    fireEvent.click(screen.getByLabelText(leaveIt));
    expect(amount()).toHaveValue("۱۲۰٬۰۰۰");
    pickMethod(document.body, "Card");
    place();
    await confirmMoneyReceived();

    expect(await screen.findByText("سفارش ۱۲۰٬۰۰۰ تومان ثبت شد.")).toBeInTheDocument();
    const [sent] = api.requestsTo("POST", "/api/cafe/orders");
    expect(await bodyOf(sent)).toMatchObject({ leaveWallet: true });
  });

  it("Till_TheMemberTakenOff_LosesTheirWalletToo", async () => {
    till(500000, {});
    await addShake();
    fireEvent.click(screen.getByLabelText(leaveIt));

    fireEvent.click(screen.getByRole("button", { name: "مشتری آزاد" }));

    await waitFor(() => expect(screen.queryByLabelText(leaveIt)).not.toBeInTheDocument());
    expect(amount()).toHaveValue("۱۲۰٬۰۰۰");
  });
});

describe("AutomaticWallet in the locker's box", () => {
  const visit = { ...openVisit(reza.id), lockerId: lockerId(2), lockerNumber: 2 };

  async function openLocker(balance: number, extra: Record<string, Handler>) {
    const api = mockApi({
      ...signedInHandlers(staffUser),
      "GET /api/lockers": () => lockersPage(allLockers(heldLocker(2, reza.id, reza.fullName))),
      "GET /api/attendance/currently-inside": () =>
        currentlyInsidePage([insideRow(reza.fullName, visit)]),
      [`GET /api/members/${reza.id}/debt`]: () => memberDebt(),
      [`GET /api/members/${reza.id}/subscriptions`]: () => subscriptionsPage([]),
      "GET /api/cafe/orders": () => cafePage([]),
      "GET /api/cafe/products": () => cafePage([proteinShake]),
      ...walletHandlers(reza.id, balance),
      ...extra,
    });
    renderApp("/", { session: session() });
    fireEvent.click(await screen.findByRole("button", { name: /^کمد ۲،/ }));
    await screen.findByRole("dialog");

    return api;
  }

  it("Cardio_WalletCoversPart_SaysBeforeAndAfterWhatCameOffIt", async () => {
    const path = `/api/attendance/${visit.id}/service-charges`;
    const api = await openLocker(30000, {
      [`POST ${path}`]: () => json(201, cardioCharge(visit, { amount: 40000, netPaid: 30000 })),
    });

    fireEvent.click(await screen.findByRole("button", { name: "هوازی" }));
    fireEvent.change(await screen.findByLabelText("مبلغ هوازی"), { target: { value: "40000" } });
    expect(
      await screen.findByText("۳۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۱۰٬۰۰۰ تومان بدهی می‌ماند."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "ثبت" }));

    expect(
      await screen.findByText(
        "مبلغ: ۴۰٬۰۰۰ تومان. ۳۰٬۰۰۰ تومان از کیف پول کم شد و ۱۰٬۰۰۰ تومان بدهی ماند.",
      ),
    ).toBeInTheDocument();
    expect(await bodyOf(api.requestsTo("POST", path)[0])).toEqual({
      kind: "Cardio",
      amount: "40000",
      leaveWallet: false,
    });
  });

  it("Analysis_MemberWithABalance_SaysNothingOfTheWallet", async () => {
    // That money is someone else's (§12), so a wallet never pays it.
    await openLocker(30000, {});
    await waitFor(() =>
      expect(screen.getByRole("region", { name: "کیف پول" })).toBeInTheDocument(),
    );

    fireEvent.click(await screen.findByRole("button", { name: "آنالیز" }));
    await screen.findByLabelText(/مبلغ/);

    expect(screen.queryByLabelText(leaveIt)).not.toBeInTheDocument();
  });

  it("CafePurchase_WithABalance_ComesOffItAndTheBoxSaysSo", async () => {
    const api = await openLocker(500000, {
      "POST /api/cafe/orders": () =>
        json(201, { ...orderOnAccount, netPaid: 120000, outstanding: 0 }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "بوفه" }));
    fireEvent.click(await screen.findByRole("button", { name: /شیک پروتئین/ }));
    expect(
      await screen.findByText("۱۲۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۳۸۰٬۰۰۰ تومان در آن می‌ماند."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "ثبت به حساب عضو" }));

    expect(await screen.findByText("۱۲۰٬۰۰۰ تومان از کیف پول کم شد.")).toBeInTheDocument();
    expect(await bodyOf(api.requestsTo("POST", "/api/cafe/orders")[0])).toMatchObject({
      payment: null,
      leaveWallet: false,
    });
  });
});

describe("AutomaticWallet on the profile", () => {
  const sellPath = `/api/members/${reza.id}/subscriptions`;

  async function profile(balance: number, extra: Record<string, Handler>) {
    const api = mockApi({
      ...signedInHandlers(staffUser),
      [`GET /api/members/${reza.id}`]: () => json(200, reza),
      [`GET /api/members/${reza.id}/subscriptions`]: () => subscriptionsPage([activeSubscription]),
      [`GET /api/members/${reza.id}/debt`]: () => memberDebt(),
      "GET /api/pricing": () => pricesResponse(),
      ...walletHandlers(reza.id, balance),
      ...extra,
    });
    renderApp(`/members/${reza.id}`, { session: session() });
    await screen.findByLabelText("موجودی کیف پول");

    return api;
  }

  it("SellPlan_WalletCoversPart_SaysBeforeAndAfterWhatCameOffIt", async () => {
    const api = await profile(500000, {
      [`POST ${sellPath}`]: () =>
        json(201, {
          ...activeSubscription,
          price: 900000,
          netPaid: 500000,
          paymentStatus: "Partial",
        }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "فروش اشتراک" }));
    // Before the sessions are typed there is no price to split.
    expect(
      await screen.findByText("مبلغ آن از کیف پول کم می‌شود (موجودی ۵۰۰٬۰۰۰ تومان)."),
    ).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("تعداد جلسات"), { target: { value: "12" } });
    expect(
      await screen.findByText("۵۰۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۴۰۰٬۰۰۰ تومان بدهی می‌ماند."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "تأیید فروش" }));

    expect(
      await screen.findByText(
        "اشتراک فروخته شد. ۵۰۰٬۰۰۰ تومان از کیف پول کم شد و ۴۰۰٬۰۰۰ تومان بدهی ماند.",
      ),
    ).toBeInTheDocument();
    expect(await bodyOf(api.requestsTo("POST", sellPath)[0])).toEqual({
      sessionCount: 12,
      leaveWallet: false,
    });
  });

  it("Renew_WalletLeftAlone_TellsTheApiAndSaysNothingOfIt", async () => {
    const api = await profile(2000000, {
      [`POST ${sellPath}/renew`]: () =>
        json(201, { ...activeSubscription, netPaid: 0, paymentStatus: "Unpaid" }),
    });

    fireEvent.click(await screen.findByRole("button", { name: "تمدید" }));
    fireEvent.click(await screen.findByLabelText(leaveIt));
    expect(screen.getByText("کیف پول دست نمی‌خورد (موجودی ۲٬۰۰۰٬۰۰۰ تومان).")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "تأیید تمدید" }));

    const said = await screen.findByText(/^اشتراک تمدید شد/);
    expect(said).not.toHaveTextContent("کیف پول");
    expect(await bodyOf(api.requestsTo("POST", `${sellPath}/renew`)[0])).toEqual({
      sessionCount: 12,
      leaveWallet: true,
    });
  });

  it("SellPlan_WithADiscountCode_SaysWhatComesOffTheWalletOfWhatIsLeft", async () => {
    // §3: 20% off 900,000, so the wallet pays 720,000 of it and not the full price.
    const api = await profile(1000000, {
      [`GET /api/members/${reza.id}/discounted-price`]: () =>
        json(200, { code: "YALDA", fullPrice: 900000, discountAmount: 180000, price: 720000 }),
      [`POST ${sellPath}`]: () => json(201, activeSubscription),
    });

    fireEvent.click(await screen.findByRole("button", { name: "فروش اشتراک" }));
    fireEvent.change(screen.getByLabelText("تعداد جلسات"), { target: { value: "12" } });
    await screen.findByText("۹۰۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۱۰۰٬۰۰۰ تومان در آن می‌ماند.");
    fireEvent.change(screen.getByLabelText("کد تخفیف (اختیاری)"), { target: { value: "yalda" } });
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));

    expect(
      await screen.findByText("۷۲۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۲۸۰٬۰۰۰ تومان در آن می‌ماند."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "تأیید فروش" }));
    await waitFor(() => expect(api.requestsTo("POST", sellPath)).toHaveLength(1));
    expect(await bodyOf(api.requestsTo("POST", sellPath)[0])).toEqual({
      sessionCount: 12,
      discountCode: "YALDA",
      leaveWallet: false,
    });
  });

  it("SellPlan_AnswerLostThoughItWasWritten_ShowsThePlanAndTheBalanceBeforeThePressAgain", async () => {
    let written = false;
    await profile(900000, {
      [`GET /api/members/${reza.id}/wallet`]: () =>
        json(200, { balance: written ? 0 : 900000, payableDebt: 0, wasChargedOnline: false }),
      [`POST ${sellPath}`]: () => {
        written = true;
        throw new TypeError("Failed to fetch");
      },
    });

    fireEvent.click(await screen.findByRole("button", { name: "فروش اشتراک" }));
    fireEvent.change(screen.getByLabelText("تعداد جلسات"), { target: { value: "12" } });
    await screen.findByText("۹۰۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۰ تومان در آن می‌ماند.");
    fireEvent.click(screen.getByRole("button", { name: "تأیید فروش" }));

    await waitFor(() =>
      expect(screen.getByLabelText("موجودی کیف پول")).toHaveTextContent(/^۰ تومان$/),
    );
    await waitFor(() => expect(screen.queryByLabelText(leaveIt)).not.toBeInTheDocument());
  });

  it("SellPlan_NothingOnTheWallet_SaysNothingOfIt", async () => {
    await profile(0, {});

    fireEvent.click(await screen.findByRole("button", { name: "فروش اشتراک" }));

    await screen.findByLabelText("تعداد جلسات");
    expect(screen.queryByLabelText(leaveIt)).not.toBeInTheDocument();
  });
});

describe("AutomaticWallet with the check-in", () => {
  const checkInPath = `/api/members/${reza.id}/attendance/check-in`;

  it("SingleVisit_SoldAtTheLocker_SaysBeforeAndAfterWhatCameOffTheWallet", async () => {
    const api = mockApi({
      ...signedInHandlers(staffUser),
      "GET /api/lockers": () => lockersPage(allLockers()),
      "GET /api/attendance/currently-inside": () => currentlyInsidePage([]),
      "GET /api/members": () => membersPage([reza]),
      "GET /api/pricing": () => pricesResponse(),
      [`GET /api/members/${reza.id}/subscriptions`]: () => subscriptionsPage([]),
      ...walletHandlers(reza.id, 500000),
      [`POST ${checkInPath}`]: async (request) =>
        (await bodyOf(request)).sale === undefined
          ? problem(422, "Attendance.NoSubscription")
          : json(201, { ...openVisit(reza.id), lockerNumber: 12, paidFromWallet: 100000 }),
    });
    renderApp("/", { session: session() });
    fireEvent.click(await screen.findByRole("button", { name: /^کمد ۱۲،/ }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(await within(dialog).findByRole("searchbox"), { target: { value: "رضا" } });
    fireEvent.click(await within(dialog).findByRole("button", { name: /رضا احمدی/ }));
    fireEvent.click(await within(dialog).findByRole("button", { name: /بله/ }));

    // Before the press, since that press sells it.
    expect(await within(dialog).findByText(/از کیف پول کم می‌شود/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole("button", { name: /ورود تک‌جلسه‌ای/ }));

    expect(await within(dialog).findByText("۱۰۰٬۰۰۰ تومان از کیف پول کم شد.")).toBeInTheDocument();
    expect(await bodyOf(api.requestsTo("POST", checkInPath)[1])).toMatchObject({
      sale: { kind: "SingleVisit", leaveWallet: false },
    });
  });
});
