import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { json, mockApi, problem, type Handler } from "@/test/mockApi";

import { leaveForPayment } from "../purchases/leave";
import { emptyHome, renderSite, siteAccess } from "../test/renderSite";

// BUSINESS_RULES.md §17 *Paying a debt*, §18 *Paying from it* (roadmap 17.7).

vi.mock("../purchases/leave", () => ({ leaveForPayment: vi.fn() }));

const onlinePath = "/api/site/me/debt/payments";
const walletPath = "/api/site/me/debt/from-wallet";
const paymentId = "0199a000-0000-7000-8000-000000000c01";
const payUrl = "https://pasargadgymplus.ir/pay/?id=A1";

const item = {
  plan: null,
  serviceKind: null,
  sale: null,
  startDate: "2026-12-06",
  endDate: null,
  netPaid: 0,
  cafeItems: [],
  canPayInApp: true,
};
const plan = {
  ...item,
  kind: "Subscription",
  id: "0199a000-0000-7000-8000-000000000401",
  plan: { durationDays: 30, totalSessions: 12, isSingleSession: false },
  price: 1_080_000,
  netPaid: 500_000,
  outstanding: 580_000,
};
const order = {
  ...item,
  kind: "CafeOrder",
  id: "0199a000-0000-7000-8000-000000000501",
  price: 140_000,
  outstanding: 140_000,
  cafeItems: [{ productName: "شیک پروتئین", unitPrice: 140_000, quantity: 1, lineTotal: 140_000 }],
};
const analysis = {
  ...item,
  kind: "ServiceCharge",
  id: "0199a000-0000-7000-8000-000000000601",
  serviceKind: "Analysis",
  sale: { description: null, quantity: 1, unitPrice: 200_000 },
  price: 200_000,
  outstanding: 200_000,
  canPayInApp: false,
};

const owes = (changes: Record<string, unknown> = {}, items: object[] = [plan, order]) => ({
  total: items.reduce((sum, one) => sum + (one as typeof plan).outstanding, 0),
  items,
  canPayOnline: true,
  walletBalance: 0,
  isBeingVerified: false,
  ...changes,
});

function render(debt: object | Handler, handlers: Record<string, Handler> = {}, path = "/debt") {
  const api = mockApi({
    ...emptyHome,
    "GET /api/site/me": () => json(200, siteAccess().me),
    "GET /api/site/me/debt": typeof debt === "function" ? (debt as Handler) : () => json(200, debt),
    [`POST ${onlinePath}`]: () => json(200, { id: paymentId, payUrl, amount: 720_000 }),
    [`POST ${walletPath}`]: () =>
      json(200, { amount: 720_000, balanceAfter: 280_000, remainingDebt: 0 }),
    ...handlers,
  });
  return { ...api, ...renderSite(path, { access: siteAccess() }) };
}

const atTheBank = (amount: string) => ({ name: `پرداخت ${amount} تومان در درگاه بانکی` });
const fromWallet = (amount: string) => ({ name: `پرداخت ${amount} تومان از کیف پول` });

async function sayYes(amount: string) {
  fireEvent.click(await screen.findByRole("button", fromWallet(amount)));
  const question = within(screen.getByRole("dialog", { name: "از کیف پول کم شود؟" }));
  fireEvent.click(question.getByRole("button", { name: "بله، پرداخت کن" }));
}

beforeEach(() => {
  vi.mocked(leaveForPayment).mockReset();
});

describe("the way to the page", () => {
  it.each([
    ["TheGatewayIsOpen", owes(), true],
    [
      "TheWalletHoldsTheSmallestOfThem",
      owes({ canPayOnline: false, walletBalance: 140_000 }),
      true,
    ],
    [
      "TheWalletHoldsLessThanAnyOfThem",
      owes({ canPayOnline: false, walletBalance: 139_999 }),
      false,
    ],
    ["OnlyTheDeskTakesIt", owes({}, [analysis]), false],
  ])("MyDebt_%s_OffersToPayOrDoesNot", async (_, debt, offered) => {
    render(debt, {}, "/");

    await screen.findByText("جمع بدهی");

    const link = screen.queryByRole("link", { name: "پرداخت بدهی" });
    if (offered) {
      expect(link).toHaveAttribute("href", "/debt");
    } else {
      expect(link).not.toBeInTheDocument();
    }
  });

  it("MyDebt_WhileOneIsBeingVerified_AsksThemNotToPayAgain", async () => {
    render(owes({ isBeingVerified: true }), {}, "/");

    expect(await screen.findByText(/در حال تأیید بانک است/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "پرداخت بدهی" })).not.toBeInTheDocument();
  });
});

describe("paying at the bank", () => {
  it("PayDebt_AllTicked_SendsEachWithWhatWasReadAndLeaves", async () => {
    const { requestsTo } = render(owes());

    expect(await screen.findByLabelText(/اشتراک ۱۲ جلسه/)).toBeChecked();
    expect(screen.getByLabelText(/شیک پروتئین/)).toBeChecked();
    fireEvent.click(screen.getByRole("button", atTheBank("۷۲۰٬۰۰۰")));

    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledWith(payUrl));
    const sent = requestsTo("POST", onlinePath);
    expect(sent).toHaveLength(1);
    expect(await sent[0]!.json()).toEqual({
      items: [
        { kind: "Subscription", id: plan.id, outstanding: 580_000 },
        { kind: "CafeOrder", id: order.id, outstanding: 140_000 },
      ],
    });
    // A second press would open a second payment.
    expect(screen.getByRole("button", { name: "در حال رفتن به درگاه…" })).toBeDisabled();
  });

  it("PayDebt_OneUnticked_IsLeftOut", async () => {
    const { requestsTo } = render(owes());

    fireEvent.click(await screen.findByLabelText(/اشتراک ۱۲ جلسه/));
    fireEvent.click(screen.getByRole("button", atTheBank("۱۴۰٬۰۰۰")));

    await waitFor(() => expect(requestsTo("POST", onlinePath)).toHaveLength(1));
    expect(await requestsTo("POST", onlinePath)[0]!.json()).toEqual({
      items: [{ kind: "CafeOrder", id: order.id, outstanding: 140_000 }],
    });
  });

  it("PayDebt_NothingTicked_HasNoButton", async () => {
    render(owes({ walletBalance: 1_000_000 }, [order]));

    fireEvent.click(await screen.findByLabelText(/شیک پروتئین/));

    expect(screen.getByText("دست‌کم یکی را تیک بزنید.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
  });

  it("PayDebt_WhatTheDeskTakes_IsListedApartWithoutATick", async () => {
    render(owes({}, [order, analysis]));

    const desk = await screen.findByRole("list", { name: "بدهی‌هایی که در پذیرش پرداخت می‌شوند" });
    expect(desk).toHaveTextContent("آنالیز");
    expect(within(desk).queryByRole("checkbox")).not.toBeInTheDocument();
    expect(screen.getByRole("button", atTheBank("۱۴۰٬۰۰۰"))).toBeInTheDocument();
  });

  it("PayDebt_LessThanTheGatewayTakes_SendsThemToTheDesk", async () => {
    render(owes({}, [{ ...order, outstanding: 500 }]));

    expect(await screen.findByText(/کمتر از ۱٬۰۰۰ تومان را درگاه نمی‌گیرد/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /درگاه بانکی/ })).not.toBeInTheDocument();
  });

  it("PayDebt_AnEarlierOneTurnedOutPaid_SaysSoAndShowsWhatIsLeft", async () => {
    let debt = owes();
    render(() => json(200, debt), {
      [`POST ${onlinePath}`]: () => {
        debt = owes({}, [order]);
        return problem(422, "OnlinePayments.EarlierDebtPaymentRecorded");
      },
    });

    fireEvent.click(await screen.findByRole("button", atTheBank("۷۲۰٬۰۰۰")));

    expect(await screen.findByText(/پرداخت قبلی شما رسیده بود/)).toBeInTheDocument();
    expect(await screen.findByRole("button", atTheBank("۱۴۰٬۰۰۰"))).toBeInTheDocument();
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("PayDebt_WhileOneIsBeingVerified_HasNoButtonAtAll", async () => {
    render(owes({ isBeingVerified: true, walletBalance: 1_000_000 }));

    expect(await screen.findByText("پرداخت قبلی‌تان رسید")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
  });
});

describe("paying from the wallet", () => {
  it("PayDebtFromWallet_AfterTheQuestion_PaysOnceAndShowsWhatIsLeft", async () => {
    const { requestsTo } = render(owes({ walletBalance: 1_000_000 }), {
      [`POST ${walletPath}`]: () =>
        json(200, { amount: 720_000, balanceAfter: 280_000, remainingDebt: 200_000 }),
    });

    fireEvent.click(await screen.findByRole("button", fromWallet("۷۲۰٬۰۰۰")));
    const question = screen.getByRole("dialog", { name: "از کیف پول کم شود؟" });
    expect(question).toHaveTextContent("۷۲۰٬۰۰۰ تومان از کیف پول شما برای بدهی‌تان کم می‌شود");
    expect(question).toHaveTextContent("۲۸۰٬۰۰۰ تومان در آن می‌ماند");
    expect(requestsTo("POST", walletPath)).toHaveLength(0);
    fireEvent.click(within(question).getByRole("button", { name: "بله، پرداخت کن" }));

    expect(await screen.findByRole("heading", { name: "بدهی‌تان پرداخت شد" })).toBeInTheDocument();
    expect(screen.getByText("مانده در کیف پول").parentElement).toHaveTextContent("۲۸۰٬۰۰۰ تومان");
    expect(screen.getByText("بدهی مانده").parentElement).toHaveTextContent("۲۰۰٬۰۰۰ تومان");
    expect(requestsTo("POST", walletPath)).toHaveLength(1);
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("PayDebtFromWallet_TooLittleForAll_SaysHowMuchIsMissingUntilLessIsTicked", async () => {
    render(owes({ walletBalance: 200_000, canPayOnline: false }));

    expect(await screen.findByText(/کم دارد/)).toHaveTextContent("۵۲۰٬۰۰۰ تومان کم دارد");
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
    fireEvent.click(screen.getByLabelText(/اشتراک ۱۲ جلسه/));

    expect(screen.getByRole("button", fromWallet("۱۴۰٬۰۰۰"))).toBeEnabled();
  });

  it("PayDebtFromWallet_TheDebtChanged_SaysItInTheMembersWordsAndReadsItAgain", async () => {
    let debt = owes({ walletBalance: 1_000_000 });
    render(() => json(200, debt), {
      [`POST ${walletPath}`]: () => {
        debt = owes({ walletBalance: 1_000_000 }, [order]);
        return problem(409, "Settlements.DebtChanged");
      },
    });

    await sayYes("۷۲۰٬۰۰۰");

    expect(await screen.findByText(/^بدهی‌تان در این فاصله تغییر کرد/)).toBeInTheDocument();
    expect(await screen.findByRole("button", fromWallet("۱۴۰٬۰۰۰"))).toBeEnabled();
  });

  /** The answer was lost and the debt is paid: what was paid must not be offered again. */
  it("PayDebtFromWallet_TheAnswerIsLost_ReadsTheDebtAgainBeforeAnotherPress", async () => {
    let debt = owes({ walletBalance: 720_000 });
    const { requestsTo } = render(() => json(200, debt), {
      [`POST ${walletPath}`]: () => {
        debt = owes({ walletBalance: 0 }, []);
        throw new TypeError("Failed to fetch");
      },
    });

    await sayYes("۷۲۰٬۰۰۰");

    expect(await screen.findByText("بدهی ندارید.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
    expect(requestsTo("POST", walletPath)).toHaveLength(1);
  });
});

describe("back from the bank", () => {
  const resultPath = `/api/site/me/purchases/${paymentId}`;
  const open = {
    id: paymentId,
    purpose: "Debt",
    status: "Open",
    isBeingVerified: false,
    sessionCount: null,
    durationDays: null,
    amount: 720_000,
    discountAmount: 0,
    startedAt: "2026-12-27T08:00:00Z",
    referenceNumber: null,
    startDate: null,
    endDate: null,
    walletBalance: null,
    settledDebt: null,
    remainingDebt: null,
  };
  const paid = {
    ...open,
    status: "Paid",
    referenceNumber: "18735301",
    settledDebt: 720_000,
    remainingDebt: 200_000,
  };
  const renderResult = (answer: Handler, search = "?debt=1") =>
    render(owes(), { [`GET ${resultPath}`]: answer }, `/purchases/${paymentId}${search}`);

  it("DebtPayment_Paid_SaysHowMuchAndWhatIsStillOwed", async () => {
    renderResult(() => json(200, paid));

    expect(await screen.findByRole("heading", { name: "بدهی‌تان پرداخت شد" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "نتیجهٔ پرداخت" })).toBeInTheDocument();
    expect(screen.getByText("بدهی مانده").parentElement).toHaveTextContent("۲۰۰٬۰۰۰ تومان");
    expect(screen.getByText("۱۸۷۳۵۳۰۱")).toBeInTheDocument();
    expect(screen.queryByText(/کیف پول/)).not.toBeInTheDocument();
  });

  it("DebtPayment_APartNoLongerOwed_SaysItIsOnTheWallet", async () => {
    renderResult(() => json(200, { ...paid, settledDebt: 580_000, remainingDebt: 0 }));

    expect(await screen.findByText(/به کیف پولتان اضافه شد/)).toHaveTextContent("۱۴۰٬۰۰۰ تومان");
    expect(screen.queryByText("بدهی مانده")).not.toBeInTheDocument();
  });

  it("DebtPayment_NotAccepted_SaysTheMoneyGoesBackToTheCard", async () => {
    renderResult(() => json(200, { ...open, status: "NotAccepted" }));

    expect(await screen.findByText("این پرداخت ثبت نشد")).toBeInTheDocument();
    expect(screen.getByText(/به کارتتان برمی‌گردد/)).toHaveTextContent(
      "این بدهی دیگر مثل قبل نبود",
    );
  });

  it("DebtPayment_NotPaid_LeadsBackToTheDebt", async () => {
    renderResult(() => json(200, { ...open, status: "Failed" }), "?debt=1&cancelled=1");

    expect(await screen.findByText("پرداخت انجام نشد")).toBeInTheDocument();
    expect(screen.getByText(/بدهی‌تان مثل قبل است/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "پرداخت دوباره" })).toHaveAttribute("href", "/debt");
  });

  it("DebtPayment_BeforeTheGymAnswers_AlreadySpeaksOfADebt", async () => {
    renderResult(() => problem(404, "OnlinePayments.NotFound"));

    // A failed question is asked once more before the page believes it.
    expect(
      await screen.findByText("این پرداخت پیدا نشد.", undefined, { timeout: 3_000 }),
    ).toBeInTheDocument();
  });
});
