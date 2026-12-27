import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";

import { json, mockApi, problem, type Handler } from "@/test/mockApi";

import { leaveForPayment } from "../purchases/leave";
import { emptyHome, planOffer, renderSite, siteAccess } from "../test/renderSite";

// BUSINESS_RULES.md §18 *Charging it* (roadmap 18.6): a member charges their own wallet at the gateway.

vi.mock("../purchases/leave", () => ({ leaveForPayment: vi.fn() }));

const chargeId = "0199a000-0000-7000-8000-000000000b01";
const payUrl = "https://pasargadgymplus.ir/pay/?id=A1";
const chargesPath = "/api/site/me/wallet/charges";
const resultPath = `/api/site/me/purchases/${chargeId}`;

const range = { min: 100_000, max: 2_000_000 };

const open = {
  id: chargeId,
  purpose: "WalletCharge",
  status: "Open",
  isBeingVerified: false,
  sessionCount: null,
  durationDays: null,
  amount: 500_000,
  startedAt: "2026-10-31T08:00:00Z",
  referenceNumber: null,
  startDate: null,
  endDate: null,
  walletBalance: null,
};
const paid = { ...open, status: "Paid", referenceNumber: "18735301", walletBalance: 800_000 };

function render(path: string, handlers: Record<string, Handler> = {}) {
  const api = mockApi({
    ...emptyHome,
    "GET /api/site/me": () => json(200, siteAccess().me),
    "GET /api/site/me/wallet": () =>
      json(200, { isShown: true, canBeCharged: true, balance: 300_000, onlineCharge: range }),
    "GET /api/site/me/wallet/movements": () =>
      json(200, { items: [], page: 1, pageSize: 10, totalCount: 0 }),
    [`POST ${chargesPath}`]: () => json(200, { id: chargeId, payUrl, amount: 500_000 }),
    [`GET ${resultPath}`]: () => json(200, open),
    ...handlers,
  });
  const view = renderSite(path, { access: siteAccess() });
  return { ...api, ...view };
}

const form = () => screen.findByRole("form", { name: "شارژ آنلاین" });

async function typeAndPay(amount: string) {
  const box = await form();
  fireEvent.change(within(box).getByLabelText("مبلغ شارژ (تومان)"), { target: { value: amount } });
  fireEvent.click(within(box).getByRole("button", { name: /^پرداخت/ }));
  return box;
}

beforeEach(() => {
  vi.mocked(leaveForPayment).mockReset();
  sessionStorage.clear();
});

describe("charging on «کیف پول من»", () => {
  it("Charge_AnAmount_IsWrittenInWordsAndLeavesForTheBank", async () => {
    const { requestsTo } = render("/wallet");

    const box = await typeAndPay("۵۰۰۰۰۰");

    expect(within(box).getByText("پانصد هزار تومان")).toBeInTheDocument();
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledExactlyOnceWith(payUrl));
    const [sent, ...more] = requestsTo("POST", chargesPath);
    expect(more).toEqual([]);
    expect(await sent!.json()).toEqual({ amount: "500000" });
    // On its way out: a second press must not open a second payment.
    expect(within(box).getByRole("button", { name: "در حال رفتن به درگاه…" })).toBeDisabled();
    expect(screen.getByText("از همین صفحه یا در پذیرش باشگاه شارژ می‌شود.")).toBeInTheDocument();
  });

  it.each(["", "99999", "2000001"])("Charge_%s_IsRefusedOnTheBoxAndNotSent", async (amount) => {
    const { requestsTo } = render("/wallet");

    const box = await typeAndPay(amount);

    expect(within(box).getByLabelText("مبلغ شارژ (تومان)")).toBeInvalid();
    expect(
      within(box).getByText(
        amount === ""
          ? "مبلغ را وارد کنید."
          : "مبلغ باید از ۱۰۰٬۰۰۰ تومان تا ۲٬۰۰۰٬۰۰۰ تومان باشد.",
      ),
    ).toBeInTheDocument();
    expect(requestsTo("POST", chargesPath)).toHaveLength(0);
  });

  it.each([
    ["500000", /که از همین شارژ تسویه می‌شود و ۷۱۵٬۰۰۰ تومان در کیف پولتان می‌ماند\.$/, 85_000],
    ["500000", /؛ ۸۰۰٬۰۰۰ تومان آن الان و ۱۰۰٬۰۰۰ تومان هنوز بدهی می‌ماند\.$/, 900_000],
  ])("Charge_%sWithADebt_SaysWhatPaysItBeforeTheBank %s", async (amount, words, payableDebt) => {
    // §18 *By itself*: their debt comes first out of any charge, so it is said before they pay.
    render("/wallet", {
      "GET /api/site/me/wallet": () =>
        json(200, {
          isShown: true,
          canBeCharged: true,
          balance: 300_000,
          payableDebt,
          onlineCharge: range,
        }),
    });
    const box = await form();
    const said = within(box).getByText(/بدهی دارید/);
    expect(said).toHaveTextContent(/و بقیه‌اش در کیف پولتان می‌ماند\.$/);

    fireEvent.change(within(box).getByLabelText("مبلغ شارژ (تومان)"), {
      target: { value: amount },
    });

    expect(said).toHaveTextContent(words);
  });

  it("Charge_AnEarlierOneTurnsOutPaid_SaysSoAndShowsTheNewBalance", async () => {
    let balance = 300_000;
    render("/wallet", {
      "GET /api/site/me/wallet": () =>
        json(200, { isShown: true, canBeCharged: true, balance, onlineCharge: range }),
      [`POST ${chargesPath}`]: () => {
        balance = 800_000;
        return problem(422, "Wallet.EarlierChargeRecorded");
      },
    });

    await typeAndPay("500000");

    expect(await screen.findByRole("alert")).toHaveTextContent("شارژ قبلی‌تان پرداخت شده بود");
    expect(screen.getByLabelText("موجودی کیف پول")).toHaveTextContent("۸۰۰٬۰۰۰ تومان");
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("Charge_AFullWallet_SaysSoWithoutABox", async () => {
    render("/wallet", {
      "GET /api/site/me/wallet": () =>
        json(200, {
          isShown: true,
          canBeCharged: true,
          balance: 4_950_000,
          onlineCharge: { min: 100_000, max: 50_000 },
        }),
    });

    expect(await screen.findByText(/کیف پولتان پر است/)).toBeInTheDocument();
    expect(screen.queryByRole("form", { name: "شارژ آنلاین" })).not.toBeInTheDocument();
  });

  it("Charge_WhileTheGymDoesNotTakeItOnline_IsNotSpokenOf", async () => {
    render("/wallet", {
      "GET /api/site/me/wallet": () =>
        json(200, { isShown: true, canBeCharged: true, balance: 300_000, onlineCharge: null }),
    });

    expect(await screen.findByText("برای شارژ به پذیرش باشگاه بیایید.")).toBeInTheDocument();
    expect(screen.queryByText(/شارژ آنلاین|درگاه/)).not.toBeInTheDocument();
  });

  it("Charge_SeenAgainAfterLeavingForTheBank_AsksWhatBecameOfIt", async () => {
    const { router } = render("/wallet");
    await typeAndPay("500000");
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalled());

    act(() => void document.dispatchEvent(new Event("visibilitychange")));

    expect(await screen.findByRole("heading", { name: "نتیجهٔ شارژ" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/purchases/${chargeId}`);
  });
});

describe("charging what a plan is missing", () => {
  const offerWith = (
    onlineCharge: object | null,
    changes: object = {},
  ): Record<string, Handler> => ({
    "GET /api/site/me/purchases/offer": () =>
      json(
        200,
        planOffer({ wallet: { balance: 500_000, canBeCharged: true, onlineCharge }, ...changes }),
      ),
  });

  it("Missing_Charged_ComesBackToTheSamePlan", async () => {
    let wallet = { balance: 500_000, canBeCharged: true, onlineCharge: range };
    let answerOffer = () => json(200, planOffer({ wallet }));
    const { requestsTo, router } = render("/buy", {
      "GET /api/site/me/purchases/offer": () => answerOffer(),
      [`GET ${resultPath}`]: () =>
        json(200, { ...paid, amount: 940_000, walletBalance: 1_440_000 }),
    });
    fireEvent.click(await screen.findByRole("button", { name: "۱۶ جلسه" }));
    expect(screen.getByText(/موجودی کیف پول شما/)).toHaveTextContent(/۹۴۰٬۰۰۰ تومان کم دارد\.$/);

    fireEvent.click(screen.getByRole("button", { name: "شارژ کیف پول با ۹۴۰٬۰۰۰ تومان" }));
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledExactlyOnceWith(payUrl));
    expect(await requestsTo("POST", chargesPath)[0]!.json()).toEqual({ amount: "940000" });
    expect(requestsTo("POST", "/api/site/me/purchases")).toHaveLength(0);

    // Back from the bank, where they landed on the result. The app was never closed, and the gym is slow
    // to answer: what was missing before must not be offered again meanwhile.
    wallet = { ...wallet, balance: 1_440_000 };
    let release = () => {};
    const slow = new Promise<void>((resolve) => (release = resolve));
    answerOffer = () => slow.then(() => json(200, planOffer({ wallet }))) as never;
    await act(() => router.navigate(`/purchases/${chargeId}?charge=1`));
    expect(await screen.findByRole("heading", { name: "کیف پولتان شارژ شد" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("link", { name: "ادامهٔ خرید پلن ۱۶ جلسه" }));
    expect(await screen.findByRole("heading", { name: "خرید پلن" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^شارژ کیف پول/ })).not.toBeInTheDocument();

    release();
    expect(await screen.findByLabelText("تعداد جلسه")).toHaveTextContent("۱۶ جلسه");
    expect(screen.getByRole("button", { name: "پرداخت ۱٬۴۴۰٬۰۰۰ تومان از کیف پول" })).toBeEnabled();
  });

  it("Missing_ChargedWithADiscountCode_ComesBackToTheSameCode", async () => {
    // Worked out from the price with the code: without it on the way back, the wallet would be short.
    const offer = (balance: number) => () =>
      json(200, planOffer({ wallet: { balance, canBeCharged: true, onlineCharge: range } }));
    let answerOffer = offer(500_000);
    const { requestsTo, router } = render("/buy", {
      "GET /api/site/me/purchases/offer": () => answerOffer(),
      "GET /api/site/me/purchases/discounted-price": () =>
        json(200, {
          code: "YALDA",
          fullPrice: 1_080_000,
          discountAmount: 216_000,
          price: 864_000,
        }),
      [`GET ${resultPath}`]: () => json(200, { ...paid, amount: 364_000, walletBalance: 864_000 }),
    });
    fireEvent.click(await screen.findByRole("button", { name: "کد تخفیف دارم" }));
    fireEvent.change(screen.getByLabelText("کد تخفیف"), { target: { value: "yalda" } });
    expect(screen.getByRole("button", { name: /^شارژ کیف پول با/ })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));
    fireEvent.click(await screen.findByRole("button", { name: "شارژ کیف پول با ۳۶۴٬۰۰۰ تومان" }));
    await waitFor(() => expect(leaveForPayment).toHaveBeenCalledExactlyOnceWith(payUrl));
    expect(await requestsTo("POST", chargesPath)[0]!.json()).toEqual({ amount: "364000" });

    answerOffer = offer(864_000);
    await act(() => router.navigate(`/purchases/${chargeId}?charge=1`));
    fireEvent.click(await screen.findByRole("link", { name: "ادامهٔ خرید پلن ۱۲ جلسه" }));

    expect(
      await screen.findByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان از کیف پول" }),
    ).toBeEnabled();
  });

  it("Missing_WithADebt_ChargesBothAndSaysSo", async () => {
    // The debt is paid first, so a charge of the missing part alone would leave the plan short again.
    render(
      "/buy",
      offerWith(range, {
        wallet: { balance: 500_000, payableDebt: 85_000, canBeCharged: true, onlineCharge: range },
      }),
    );

    expect(
      await screen.findByRole("button", { name: "شارژ کیف پول با ۶۶۵٬۰۰۰ تومان" }),
    ).toBeEnabled();
    expect(
      screen.getByText(/^۸۵٬۰۰۰ تومان آن بدهی‌ای است که دارید و اول از همین شارژ تسویه می‌شود\./),
    ).toBeInTheDocument();
    expect(screen.queryByText(/کمترین شارژ باشگاه است/)).not.toBeInTheDocument();
  });

  it("Missing_LessThanTheSmallestCharge_ChargesTheSmallest", async () => {
    render("/buy", offerWith({ min: 700_000, max: 2_000_000 }));

    expect(
      await screen.findByRole("button", { name: "شارژ کیف پول با ۷۰۰٬۰۰۰ تومان" }),
    ).toBeEnabled();
    expect(screen.getByText(/کمترین شارژ باشگاه است/)).toBeInTheDocument();
  });

  it.each([
    ["more than one charge", { min: 100_000, max: 300_000 }, /در چند بار/],
    ["a wallet with no room", { min: 100_000, max: 50_000 }, /کم دارد\.$/],
    ["charging online closed", null, /برای شارژ به پذیرش باشگاه بیایید\.$/],
  ])("Missing_%s_OffersNoButtonForIt", async (_, onlineCharge, words) => {
    render("/buy", offerWith(onlineCharge));

    expect(await screen.findByText(/موجودی کیف پول شما/)).toHaveTextContent(words);
    expect(screen.queryByRole("button", { name: /^شارژ/ })).not.toBeInTheDocument();
  });

  it.each(["4", "31", "12.5", "abc"])(
    "Buy_OpenedOnANumberNoPlanHas_StartsFromTheSuggested: %s",
    async (asked) => {
      render(`/buy?sessions=${asked}`, offerWith(null, { suggestedSessions: 8 }));

      expect(await screen.findByLabelText("تعداد جلسه")).toHaveTextContent("۸ جلسه");
    },
  );
});

describe("the result of a charge", () => {
  const at = `/purchases/${chargeId}?charge=1`;

  it("Result_Paid_ShowsWhatTheWalletHoldsNow", async () => {
    render(at, { [`GET ${resultPath}`]: () => json(200, paid) });

    expect(await screen.findByRole("heading", { name: "کیف پولتان شارژ شد" })).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("۵۰۰٬۰۰۰ تومان به کیف پولتان اضافه شد.");
    expect(screen.getByText("موجودی کیف پول").parentElement).toHaveTextContent("۸۰۰٬۰۰۰ تومان");
    expect(screen.getByText("۱۸۷۳۵۳۰۱")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "کیف پول من" })).toHaveAttribute("href", "/wallet");
    expect(screen.queryByText(/بدهی/)).not.toBeInTheDocument();
  });

  it("Result_PaidWithADebt_SaysHowMuchOfItWasPaid", async () => {
    render(at, {
      [`GET ${resultPath}`]: () =>
        json(200, { ...paid, settledDebt: 85_000, walletBalance: 715_000 }),
    });

    expect(await screen.findByRole("heading", { name: "کیف پولتان شارژ شد" })).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent(
      "از ۵۰۰٬۰۰۰ تومان شارژ، اول بدهی‌تان به باشگاه پرداخت شد.",
    );
    expect(screen.getByText("تسویهٔ بدهی").parentElement).toHaveTextContent("۸۵٬۰۰۰ تومان");
    expect(screen.getByText("موجودی کیف پول").parentElement).toHaveTextContent("۷۱۵٬۰۰۰ تومان");
  });

  it.each([
    ["open", open, "", "نتیجهٔ پرداخت هنوز معلوم نیست"],
    ["cancelled", open, "&cancelled=1", "پرداخت انجام نشد"],
    ["failed", { ...open, status: "Failed" }, "", "پرداخت انجام نشد"],
    ["being verified", { ...open, isBeingVerified: true }, "", "پرداخت شما رسید"],
  ])("Result_%s_SpeaksOfTheWalletAndNeverOfAPlan", async (_, answer, more, title) => {
    render(`${at}${more}`, { [`GET ${resultPath}`]: () => json(200, answer) });

    expect(await screen.findByRole("heading", { name: title })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "نتیجهٔ شارژ" })).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("دوباره شارژ نکنید");
    expect(document.body).not.toHaveTextContent(/پلن|نخرید|خرید/);
  });

  it("Result_NotPaid_StartsAgainWhereItWasBegun", async () => {
    sessionStorage.setItem(
      `gym-site-charge-for-plan.${chargeId}`,
      JSON.stringify({ sessions: 16, code: "YALDA" }),
    );
    render(`${at}&cancelled=1`);

    expect(await screen.findByRole("link", { name: "شارژ دوباره" })).toHaveAttribute(
      "href",
      "/buy?sessions=16&code=YALDA",
    );
  });

  it("Result_WithoutTheWordInTheAddress_IsKnownByTheGymsRecord", async () => {
    render(`/purchases/${chargeId}`, { [`GET ${resultPath}`]: () => json(200, paid) });

    expect(await screen.findByRole("heading", { name: "نتیجهٔ شارژ" })).toBeInTheDocument();
  });

  it("Result_Unknown_SaysWhereToLook", async () => {
    render(at, { [`GET ${resultPath}`]: () => problem(404, "OnlinePayments.NotFound") });

    expect(
      await screen.findByText("این شارژ پیدا نشد.", undefined, { timeout: 3_000 }),
    ).toBeInTheDocument();
    expect(screen.getByText(/در «کیف پول من» نیست/)).toBeInTheDocument();
  });

  it("Result_InABrowserNobodyIsSignedInTo_SaysTheMoneyIsOnTheWallet", () => {
    mockApi({});
    renderSite(at);

    expect(screen.getByRole("heading", { name: "نتیجهٔ شارژ" })).toBeInTheDocument();
    expect(screen.getByText(/پولتان در «کیف پول من» است/)).toBeInTheDocument();
  });
});
