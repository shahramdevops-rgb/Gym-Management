import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { gymToday } from "@/lib/format";
import { json, mockApi, problem, type Handler } from "@/test/mockApi";

import { emptyHome, planOffer, renderSite, siteAccess } from "../test/renderSite";
import { leaveForPayment } from "./leave";

vi.mock("./leave", () => ({ leaveForPayment: vi.fn() }));

const offerPath = "GET /api/site/me/purchases/offer";
const buyPath = "POST /api/site/me/purchases/from-wallet";

const bought = {
  subscriptionId: "0199a000-0000-7000-8000-000000000402",
  sessionCount: 12,
  durationDays: 45,
  amount: 1_080_000,
  discountAmount: 0,
  startDate: "2026-10-31",
  endDate: "2026-12-14",
  balanceAfter: 420_000,
};

const discounted = {
  code: "YALDA",
  fullPrice: 1_080_000,
  discountAmount: 216_000,
  price: 864_000,
};

const richOffer = () =>
  planOffer({ wallet: { balance: 1_500_000, canBeCharged: true, onlineCharge: null } });

function renderBuy(handlers: Record<string, Handler> = {}) {
  const api = mockApi({
    ...emptyHome,
    "GET /api/site/me": () => json(200, siteAccess().me),
    [offerPath]: () => json(200, richOffer()),
    [buyPath]: () => json(200, bought),
    ...handlers,
  });
  const view = renderSite("/buy", { access: siteAccess() });
  return { ...api, ...view };
}

const fromWallet = { name: "پرداخت ۱٬۰۸۰٬۰۰۰ تومان از کیف پول" };
const purchases = "/api/site/me/purchases/from-wallet";

async function askToPay() {
  fireEvent.click(await screen.findByRole("button", fromWallet));
  return within(screen.getByRole("dialog", { name: "از کیف پول کم شود؟" }));
}

async function payFromWallet() {
  fireEvent.click((await askToPay()).getByRole("button", { name: "بله، بخر" }));
}

describe("buying a plan from the wallet", () => {
  beforeEach(() => {
    vi.mocked(leaveForPayment).mockReset();
    sessionStorage.clear();
  });

  it("BuyFromWallet_AfterTheQuestion_BuysOnceAndShowsThePlanAndWhatIsLeft", async () => {
    const { requestsTo } = renderBuy();

    const question = await askToPay();
    expect(question.getByText(/از کیف پول شما کم می‌شود/)).toHaveTextContent(
      "۱٬۰۸۰٬۰۰۰ تومان از کیف پول شما کم می‌شود و ۴۲۰٬۰۰۰ تومان در آن می‌ماند",
    );
    expect(requestsTo("POST", purchases)).toHaveLength(0);
    fireEvent.click(question.getByRole("button", { name: "بله، بخر" }));

    expect(await screen.findByRole("heading", { name: "پلن شما ثبت شد" })).toBeInTheDocument();
    expect(screen.getByText("۱۲ جلسه - ۴۵ روزه")).toBeInTheDocument();
    expect(screen.getByText("پایان").parentElement).toHaveTextContent("۱۴۰۵/۰۹/۲۳");
    expect(screen.getByText("مانده در کیف پول").parentElement).toHaveTextContent("۴۲۰٬۰۰۰ تومان");
    // What the page showed goes along: the server refuses it when it is no longer so.
    const sent = requestsTo("POST", purchases);
    expect(sent).toHaveLength(1);
    expect(await sent[0]!.json()).toEqual({
      sessionCount: 12,
      amount: 1_080_000,
      startDate: "2026-10-31",
      isRepeat: false,
    });
    expect(sessionStorage).toHaveLength(0);
    expect(leaveForPayment).not.toHaveBeenCalled();
  });

  it("BuyFromWallet_WithACode_AsksAndPaysForWhatIsLeftAndShowsWhatItTookOff", async () => {
    const { requestsTo } = renderBuy({
      "GET /api/site/me/purchases/discounted-price": () => json(200, discounted),
      [buyPath]: () => json(200, { ...bought, amount: 864_000, discountAmount: 216_000 }),
    });
    fireEvent.click(await screen.findByRole("button", { name: "کد تخفیف دارم" }));
    fireEvent.change(screen.getByLabelText("کد تخفیف"), { target: { value: "yalda" } });
    // Typed and not applied: it would be paid at the full price without a word.
    expect(screen.getByRole("button", fromWallet)).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));

    fireEvent.click(await screen.findByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان از کیف پول" }));
    const question = within(screen.getByRole("dialog", { name: "از کیف پول کم شود؟" }));
    expect(question.getByText(/از کیف پول شما کم می‌شود/)).toHaveTextContent(
      "۸۶۴٬۰۰۰ تومان از کیف پول شما کم می‌شود و ۶۳۶٬۰۰۰ تومان در آن می‌ماند",
    );
    fireEvent.click(question.getByRole("button", { name: "بله، بخر" }));

    expect(await screen.findByRole("heading", { name: "پلن شما ثبت شد" })).toBeInTheDocument();
    expect(screen.getByText("تخفیف").parentElement).toHaveTextContent("۲۱۶٬۰۰۰ تومان");
    expect(await requestsTo("POST", purchases)[0]!.json()).toEqual({
      sessionCount: 12,
      amount: 864_000,
      startDate: "2026-10-31",
      discountCode: "YALDA",
      isRepeat: false,
    });
  });

  it("BuyFromWallet_EnoughOnlyWithTheCode_OffersTheWalletOnceItIsApplied", async () => {
    renderBuy({
      [offerPath]: () =>
        json(
          200,
          planOffer({ wallet: { balance: 900_000, canBeCharged: true, onlineCharge: null } }),
        ),
      "GET /api/site/me/purchases/discounted-price": () => json(200, discounted),
    });
    fireEvent.click(await screen.findByRole("button", { name: "کد تخفیف دارم" }));
    expect(screen.queryByRole("button", { name: /از کیف پول$/ })).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("کد تخفیف"), { target: { value: "YALDA" } });
    fireEvent.click(screen.getByRole("button", { name: "اعمال" }));

    expect(
      await screen.findByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان از کیف پول" }),
    ).toBeEnabled();
  });

  it("BuyFromWallet_QuestionAnsweredNo_BuysNothing", async () => {
    const { requestsTo } = renderBuy();

    fireEvent.click((await askToPay()).getByRole("button", { name: "انصراف" }));

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("button", fromWallet)).toBeEnabled();
    expect(requestsTo("POST", purchases)).toHaveLength(0);
  });

  it.each([
    [gymToday(), "از امروز شروع می‌شود"],
    ["2099-01-01", "بعد از پلنی که دارید، شروع می‌شود"],
  ])("BuyFromWallet_Question_SaysFromWhichDay: %s", async (startDate, words) => {
    renderBuy({ [offerPath]: () => json(200, { ...richOffer(), startDate }) });

    expect((await askToPay()).getByText(/کم می‌شود/)).toHaveTextContent(words);
  });

  it("BuyFromWallet_WhileTheGatewayIsOpen_LeavesTheBankAsTheOtherWay", async () => {
    renderBuy();

    expect(await screen.findByRole("button", fromWallet)).toBeEnabled();
    expect(
      screen.getByRole("button", { name: "پرداخت ۱٬۰۸۰٬۰۰۰ تومان در درگاه بانکی" }),
    ).toBeEnabled();
  });

  it("BuyFromWallet_TooLittle_SaysHowMuchIsMissingAndLeavesTheBank", async () => {
    renderBuy({
      [offerPath]: () =>
        json(
          200,
          planOffer({ wallet: { balance: 500_000, canBeCharged: true, onlineCharge: null } }),
        ),
    });

    expect(await screen.findByText(/موجودی کیف پول شما/)).toHaveTextContent(
      "موجودی کیف پول شما ۵۰۰٬۰۰۰ تومان است و برای این پلن ۵۸۰٬۰۰۰ تومان کم دارد. برای شارژ به پذیرش باشگاه بیایید.",
    );
    expect(screen.queryByRole("button", fromWallet)).not.toBeInTheDocument();
    // Beside a wallet the bank's button says that it is the bank's.
    expect(
      screen.getByRole("button", { name: "پرداخت ۱٬۰۸۰٬۰۰۰ تومان در درگاه بانکی" }),
    ).toBeEnabled();

    // Fewer sessions, and it is enough.
    fireEvent.click(screen.getByRole("button", { name: "یک جلسه کمتر" }));
    for (let i = 0; i < 6; i++) {
      fireEvent.click(screen.getByRole("button", { name: "یک جلسه کمتر" }));
    }
    expect(
      screen.getByRole("button", { name: "پرداخت ۴۵۰٬۰۰۰ تومان از کیف پول" }),
    ).toBeInTheDocument();
  });

  it.each([
    [true, "برای شارژ به پذیرش باشگاه بیایید یا جلسه‌های کمتری انتخاب کنید."],
    [false, "کم دارد. جلسه‌های کمتری انتخاب کنید."],
  ])(
    "BuyFromWallet_TooLittleAndTheGatewayClosed_HasNoWayToPay: charging %s",
    async (canBeCharged, words) => {
      renderBuy({
        [offerPath]: () =>
          json(
            200,
            planOffer({
              canPayOnline: false,
              wallet: { balance: 500_000, canBeCharged, onlineCharge: null },
            }),
          ),
      });

      expect(await screen.findByText(/موجودی کیف پول شما/)).toHaveTextContent(words);
      expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
      expect(screen.queryByText(/درگاه بانکی/)).not.toBeInTheDocument();
    },
  );

  it("BuyFromWallet_ThePriceWasChangedMeanwhile_ShowsTheNewOneAndBuysNothing", async () => {
    let sessionPrice = 90_000;
    renderBuy({
      [offerPath]: () => json(200, { ...richOffer(), sessionPrice }),
      [buyPath]: () => problem(409, "OnlinePayments.OfferChanged"),
    });
    await screen.findByRole("button", fromWallet);

    sessionPrice = 100_000;
    await payFromWallet();

    expect(
      await screen.findByRole("button", { name: "پرداخت ۱٬۲۰۰٬۰۰۰ تومان از کیف پول" }),
    ).toBeEnabled();
    expect(screen.getByRole("alert")).toHaveTextContent("شرایط این خرید همین حالا عوض شد");
    expect(sessionStorage).toHaveLength(0);
  });

  it("BuyFromWallet_AnEarlierPaymentTurnsOutPaid_LeadsToThatPlan", async () => {
    renderBuy({ [buyPath]: () => problem(422, "OnlinePayments.EarlierPaymentRecorded") });

    await payFromWallet();

    expect(await screen.findByText(/پلن آن همین حالا ثبت شد/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();
  });

  it("BuyFromWallet_AnswerLost_SendsTheVerySameAgainAndNotTheNextPlan", async () => {
    let answers = false;
    let startDate = "2026-10-31";
    const { requestsTo } = renderBuy({
      [offerPath]: () => json(200, { ...richOffer(), startDate }),
      [buyPath]: () => {
        if (!answers) {
          // Written, and the answer lost on the way: what is offered now is the plan after it.
          startDate = "2026-12-15";
          throw new TypeError("Failed to fetch");
        }
        return json(200, bought);
      },
    });

    await payFromWallet();
    expect(
      await screen.findByRole("heading", { name: "نتیجهٔ خرید به گوشی شما نرسید" }),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^پرداخت/ })).not.toBeInTheDocument();

    answers = true;
    fireEvent.click(screen.getByRole("button", { name: "دوباره بفرست" }));

    expect(await screen.findByRole("heading", { name: "پلن شما ثبت شد" })).toBeInTheDocument();
    const sent = requestsTo("POST", purchases);
    expect(sent).toHaveLength(2);
    // The same purchase, and said to be a repeat of it.
    expect(await sent[1]!.json()).toEqual({ ...(await sent[0]!.json()), isRepeat: true });
  });

  it("BuyFromWallet_AnswerLostAndThePageOpenedAgain_StillAsksAboutThatOne", async () => {
    const lost = {
      [buyPath]: () => {
        throw new TypeError("Failed to fetch");
      },
    };
    const first = renderBuy(lost);
    await payFromWallet();
    await screen.findByRole("heading", { name: "نتیجهٔ خرید به گوشی شما نرسید" });
    first.unmount();

    renderBuy(lost);

    expect(
      await screen.findByRole("heading", { name: "نتیجهٔ خرید به گوشی شما نرسید" }),
    ).toBeInTheDocument();
    // Unless the member says that they want another.
    fireEvent.click(screen.getByRole("button", { name: "خرید دیگری می‌خواهم" }));
    expect(await screen.findByRole("button", fromWallet)).toBeEnabled();
    expect(sessionStorage).toHaveLength(0);
  });

  it("BuyFromWallet_ResentAfterTheGymCancelledIt_SaysSoAndLeavesTheChoiceToThem", async () => {
    let lost = true;
    renderBuy({
      [buyPath]: () => {
        if (lost) {
          lost = false;
          throw new TypeError("Failed to fetch");
        }
        return problem(422, "OnlinePayments.BoughtPlanCancelled");
      },
    });
    await payFromWallet();
    fireEvent.click(await screen.findByRole("button", { name: "دوباره بفرست" }));

    expect(await screen.findByRole("button", fromWallet)).toBeEnabled();
    expect(screen.getByRole("alert")).toHaveTextContent("پولش به کیف پول شما برگشته");
    expect(sessionStorage).toHaveLength(0);
  });

  it("BuyFromWallet_ResentAndTurnedAwayAtTheDoor_IsStillInDoubt", async () => {
    let lost = true;
    renderBuy({
      [buyPath]: () => {
        if (lost) {
          lost = false;
          throw new TypeError("Failed to fetch");
        }
        // Too many requests: it says nothing of the one before it.
        return problem(429, "Site.TooManyRequests");
      },
    });
    await payFromWallet();
    fireEvent.click(await screen.findByRole("button", { name: "دوباره بفرست" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "دوباره بفرست" })).toBeEnabled());
    expect(
      screen.getByRole("heading", { name: "نتیجهٔ خرید به گوشی شما نرسید" }),
    ).toBeInTheDocument();
    expect(sessionStorage).toHaveLength(1);
  });
});
