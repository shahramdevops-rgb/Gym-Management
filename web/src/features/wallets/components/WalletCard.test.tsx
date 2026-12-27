import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";

import type { WalletSettings } from "@/features/wallets/api";
import { attendanceHistoryPage } from "@/test/attendance";
import { memberDebt, reza } from "@/test/members";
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
import { confirmMoneyReceived, pickMethod } from "@/test/payments";
import { renderApp } from "@/test/renderApp";
import { subscriptionsPage } from "@/test/subscriptions";
import { walletHandlers, walletMovements, walletOffAgain, walletOn } from "@/test/wallets";

// BUSINESS_RULES.md §18: «کیف پول» on the member's profile (roadmap 18.4).

const chargesPath = `/api/members/${reza.id}/wallet/charges`;
const withdrawalsPath = `/api/members/${reza.id}/wallet/withdrawals`;
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

const change = {
  paymentId: "p1",
  amount: 500000,
  method: "Card",
  referenceNumber: null,
  paidAt: "2026-09-18T09:00:00Z",
  balance: 700000,
  settledDebt: 0,
};

function profile({
  balance = 200000,
  settings = walletOn,
  user = staffUser,
  member = reza,
  wasChargedOnline = false,
  payableDebt = 0,
  extra = {},
}: {
  balance?: number;
  settings?: WalletSettings;
  user?: typeof owner;
  member?: typeof reza;
  wasChargedOnline?: boolean;
  payableDebt?: number;
  extra?: Record<string, Handler>;
} = {}) {
  const api = mockApi({
    ...signedInHandlers(user),
    [`GET /api/members/${reza.id}`]: () => json(200, member),
    [`GET /api/members/${reza.id}/subscriptions`]: () => subscriptionsPage([]),
    [`GET /api/members/${reza.id}/debt`]: () => memberDebt(),
    // Asked again after a charge, which may have paid something of a visit.
    [`GET /api/members/${reza.id}/attendance`]: () => attendanceHistoryPage([]),
    ...walletHandlers(reza.id, balance, settings, wasChargedOnline, payableDebt),
    ...extra,
  });
  renderApp(`/members/${reza.id}`, { session: session() });

  return api;
}

/** The balance on the card, once it has come. */
const balanceShown = () => screen.findByLabelText("موجودی کیف پول");

async function openCharge() {
  await balanceShown();
  fireEvent.click(screen.getByRole("button", { name: "شارژ" }));
  return screen.findByRole("form", { name: "شارژ کیف پول" });
}

function typeAmount(form: HTMLElement, label: string, amount: string) {
  fireEvent.change(within(form).getByLabelText(label), { target: { value: amount } });
}

describe("WalletCard", () => {
  it("WalletCard_NeverSwitchedOn_IsNotThereAndAsksForNoBalance", async () => {
    const api = profile({
      settings: { ...walletOn, isEnabled: false, isUsed: false },
    });

    await screen.findByText("این عضو بدهی ندارد.");
    await waitFor(() =>
      expect(api.requestsTo("GET", "/api/wallet-settings").length).toBeGreaterThan(0),
    );
    expect(screen.queryByText("کیف پول")).not.toBeInTheDocument();
    expect(api.requestsTo("GET", `/api/members/${reza.id}/wallet`)).toHaveLength(0);
  });

  it("WalletCard_SwitchedOn_StaffSeeTheBalanceAndMayChargeButNotGiveBack", async () => {
    profile();

    expect(await balanceShown()).toHaveTextContent("۲۰۰٬۰۰۰ تومان");
    expect(screen.getByRole("button", { name: "شارژ" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "پس دادن موجودی" })).not.toBeInTheDocument();
  });

  it("WalletCard_InactiveMember_IsNotCharged", async () => {
    profile({ member: { ...reza, isActive: false } });

    await balanceShown();
    expect(screen.queryByRole("button", { name: "شارژ" })).not.toBeInTheDocument();
  });

  it("WalletCard_SwitchedOffWithABalance_KeepsTheCardWithoutCharging", async () => {
    profile({ settings: walletOffAgain });

    expect(await balanceShown()).toHaveTextContent("۲۰۰٬۰۰۰ تومان");
    expect(screen.queryByRole("button", { name: "شارژ" })).not.toBeInTheDocument();
    expect(screen.getByText(/شارژ کیف پول خاموش است/)).toBeInTheDocument();
  });

  it("WalletCard_SwitchedOffWithNothingOnIt_IsNotThere", async () => {
    const api = profile({ settings: walletOffAgain, balance: 0 });

    await waitFor(() =>
      expect(api.requestsTo("GET", `/api/members/${reza.id}/wallet`)).toHaveLength(1),
    );
    await screen.findByText("این عضو بدهی ندارد.");
    await waitFor(() => expect(screen.queryByText("کیف پول")).not.toBeInTheDocument());
  });

  it("Charge_Confirmed_SendsTheAmountWithARequestIdAndSaysSo", async () => {
    const api = profile({ extra: { [`POST ${chargesPath}`]: () => json(201, change) } });
    const form = await openCharge();
    expect(
      within(form).getByText(/هر بار از ۱۰۰٬۰۰۰ تومان تا ۳٬۰۰۰٬۰۰۰ تومان/),
    ).toBeInTheDocument();

    typeAmount(form, "مبلغ شارژ (تومان)", "۵۰۰٬۰۰۰");
    pickMethod(form, "Card");
    fireEvent.click(within(form).getByRole("button", { name: "تأیید شارژ" }));
    // Nothing is written before the desk says the money is in hand (§5).
    expect(api.requestsTo("POST", chargesPath)).toHaveLength(0);
    await confirmMoneyReceived();

    expect(await screen.findByText("کیف پول ۵۰۰٬۰۰۰ تومان شارژ شد.")).toBeInTheDocument();
    expect(screen.queryByRole("form", { name: "شارژ کیف پول" })).not.toBeInTheDocument();
    const [request] = api.requestsTo("POST", chargesPath);
    expect(await request!.clone().json()).toEqual({
      amount: "500000",
      method: "Card",
      referenceNumber: null,
      requestId: expect.stringMatching(uuid),
    });
  });

  it("Charge_NoWalletAmongItsMethods_SinceAWalletIsNotChargedFromItself", async () => {
    profile();
    const form = await openCharge();

    const methods = within(within(form).getByLabelText("روش پرداخت")).getAllByRole("option");
    expect(methods.map((option) => option.textContent)).toEqual([
      "انتخاب کنید…",
      "کارت",
      "انتقال بانکی",
      "نقدی",
    ]);
  });

  it.each([
    ["۵۰٬۰۰۰", "این مبلغ از کمترین شارژی که باشگاه می‌پذیرد کمتر است."],
    ["۳٬۰۰۰٬۰۰۱", "این مبلغ از بیشترین شارژی که باشگاه در هر بار می‌پذیرد بیشتر است."],
  ])("Charge_%sOutsideTheLimits_IsRefusedBeforeTheQuestion", async (amount, message) => {
    profile();
    const form = await openCharge();

    typeAmount(form, "مبلغ شارژ (تومان)", amount);
    pickMethod(form, "Cash");
    fireEvent.click(within(form).getByRole("button", { name: "تأیید شارژ" }));

    expect(await within(form).findByText(message)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  /**
   * An outage as it is (found by 18.4's review): the money is written, its answer never comes, and
   * for a while nothing else answers either. `back()` ends it; the balance then holds the money.
   * With `onlyTheAnswer` it is over at once, so the screen already shows that balance.
   */
  function outage(
    path: string,
    before: number,
    after: number,
    { code = "Wallet.AlreadyEntered", onlyTheAnswer = false } = {},
  ) {
    let down = false;
    let balance = before;
    const orDown = (answer: () => Response) => () => {
      if (down) {
        throw new TypeError("Failed to fetch");
      }
      return answer();
    };

    return {
      back: () => {
        down = false;
      },
      handlers: {
        "GET /api/wallet-settings": orDown(() => json(200, walletOn)),
        [`GET /api/members/${reza.id}`]: orDown(() => json(200, reza)),
        [`GET /api/members/${reza.id}/debt`]: orDown(() => memberDebt()),
        [`GET /api/members/${reza.id}/wallet`]: orDown(() => json(200, { balance })),
        [`POST ${path}`]: () => {
          if (balance === before) {
            balance = after;
            down = !onlyTheAnswer;
            throw new TypeError("Failed to fetch");
          }
          return problem(409, code);
        },
      } satisfies Record<string, Handler>,
    };
  }

  async function sendCharge(form: HTMLElement, amount = "500000") {
    typeAmount(form, "مبلغ شارژ (تومان)", amount);
    pickMethod(form, "Cash");
    fireEvent.click(within(form).getByRole("button", { name: "تأیید شارژ" }));
    await confirmMoneyReceived();
  }

  async function sentIds(api: ReturnType<typeof profile>, path: string): Promise<string[]> {
    const bodies = await Promise.all(
      api.requestsTo("POST", path).map((request) => request.clone().json()),
    );
    return bodies.map((body: { requestId: string }) => body.requestId);
  }

  it("Charge_AnswerLostThenPressedAgain_SendsTheSameIdAndSaysItWasEnteredTheFirstTime", async () => {
    // The first try filled the wallet: the form's own limits would now refuse the second, and hide
    // that the money is written.
    const { handlers } = outage(chargesPath, 4500000, 5000000, { onlyTheAnswer: true });
    const api = profile({ extra: handlers });
    const form = await openCharge();

    await sendCharge(form);
    expect(await within(form).findByText(/معلوم\s+نیست ثبت شده یا نه/)).toBeInTheDocument();
    await waitFor(() =>
      expect(screen.getByLabelText("موجودی کیف پول")).toHaveTextContent("۵٬۰۰۰٬۰۰۰ تومان"),
    );
    await sendCharge(form);

    expect(await screen.findByText(/بار اول ثبت شده بود و دوباره ثبت نشد/)).toBeInTheDocument();
    const [first, second, ...more] = await sentIds(api, chargesPath);
    expect(first).toMatch(uuid);
    expect(second).toBe(first);
    expect(more).toHaveLength(0);
  });

  it("Charge_AnswerLostAndTheFormClosed_OpensAgainWithTheSameId", async () => {
    // A page that shows its error, or that the desk reloads, takes the form away; not the key.
    const { back, handlers } = outage(chargesPath, 200000, 700000);
    const api = profile({ extra: handlers });
    await sendCharge(await openCharge());
    await screen.findByText(/معلوم\s+نیست ثبت شده یا نه/);
    cleanup();
    back();
    renderApp(`/members/${reza.id}`, { session: session() });

    const form = await openCharge();
    expect(within(form).getByText(/۵۰۰٬۰۰۰ تومان .*نرسید/)).toBeInTheDocument();
    await sendCharge(form);

    expect(await screen.findByText(/بار اول ثبت شده بود و دوباره ثبت نشد/)).toBeInTheDocument();
    const [first, second] = await sentIds(api, chargesPath);
    expect(second).toBe(first);
  });

  it("Charge_AnswerLostThenAnotherAmount_SaysTheFirstOneIsWhatWasEntered", async () => {
    const { back, handlers } = outage(chargesPath, 200000, 700000, {
      code: "Wallet.AlreadyEnteredDifferently",
    });
    profile({ extra: handlers });
    const form = await openCharge();

    await sendCharge(form);
    await within(form).findByText(/معلوم\s+نیست ثبت شده یا نه/);
    back();
    await sendCharge(form, "600000");

    expect(await screen.findByText(/با مبلغ یا روش دیگری ثبت شده بود/)).toBeInTheDocument();
  });

  it("Charge_TheDeskSaysItIsAnotherOne_SendsAnIdOfItsOwn", async () => {
    const { back, handlers } = outage(chargesPath, 200000, 700000);
    const api = profile({ extra: handlers });
    const form = await openCharge();

    await sendCharge(form);
    fireEvent.click(await within(form).findByRole("button", { name: "این یکی جدا از آن است" }));
    expect(within(form).queryByText(/معلوم\s+نیست ثبت شده یا نه/)).not.toBeInTheDocument();
    back();
    await sendCharge(form);

    await waitFor(() => expect(api.requestsTo("POST", chargesPath)).toHaveLength(2));
    const [first, second] = await sentIds(api, chargesPath);
    expect(second).not.toBe(first);
  });

  it("Charge_RefusedByALimitOnTheServer_LeavesNothingInDoubt", async () => {
    // The answer came, so nothing is written and the form asks nothing about a lost one.
    profile({ extra: { [`POST ${chargesPath}`]: () => problem(422, "Wallet.BalanceTooLarge") } });
    const form = await openCharge();

    await sendCharge(form);

    expect(await within(form).findByText(/بیشتر/)).toBeInTheDocument();
    expect(within(form).queryByText(/معلوم\s+نیست ثبت شده یا نه/)).not.toBeInTheDocument();
    expect(sessionStorage).toHaveLength(0);
  });

  it("GiveBack_AnswerLostWithTheWholeBalanceGone_StillAsksTheServerAndSaysItWasEntered", async () => {
    // Nothing is left to give back by then, which must neither refuse the second try nor close it.
    // Switched off meanwhile, when an empty wallet has no card at all.
    const { handlers } = outage(withdrawalsPath, 200000, 0, { onlyTheAnswer: true });
    const api = profile({
      user: owner,
      extra: { ...handlers, "GET /api/wallet-settings": () => json(200, walletOffAgain) },
    });
    await balanceShown();
    fireEvent.click(await screen.findByRole("button", { name: "پس دادن موجودی" }));
    const form = await screen.findByRole("form", { name: "پس دادن موجودی" });
    async function send() {
      pickMethod(form, "Cash");
      fireEvent.change(within(form).getByLabelText("دلیل"), { target: { value: "درخواست عضو" } });
      fireEvent.click(within(form).getByRole("button", { name: "تأیید پس دادن" }));
      const dialog = await screen.findByRole("dialog");
      fireEvent.click(within(dialog).getByRole("button", { name: "بله، پس داده شد" }));
      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    }

    await send();
    await within(form).findByText(/معلوم\s+نیست ثبت شده یا نه/);
    await waitFor(() =>
      expect(screen.getByLabelText("موجودی کیف پول")).toHaveTextContent("۰ تومان"),
    );
    await send();

    expect(await screen.findByText(/بار اول ثبت شده بود و دوباره ثبت نشد/)).toBeInTheDocument();
    const [first, second] = await sentIds(api, withdrawalsPath);
    expect(second).toBe(first);
  });

  it("Charge_MemberWithADebt_SaysBeforeAndAfterHowMuchOfItIsPaid", async () => {
    // §18 *By itself*: a charge pays what they owe first, so the desk tells them before taking the money.
    profile({
      balance: 0,
      payableDebt: 85000,
      extra: {
        [`POST ${chargesPath}`]: () =>
          json(201, { ...change, balance: 415000, settledDebt: 85000 }),
      },
    });
    const form = await openCharge();
    expect(
      within(form).getByText("این عضو ۸۵٬۰۰۰ تومان بدهی دارد که از همین شارژ تسویه می‌شود."),
    ).toBeInTheDocument();

    typeAmount(form, "مبلغ شارژ (تومان)", "500000");
    expect(within(form).getByText(/؛ ۴۱۵٬۰۰۰ تومان در کیف پول می‌ماند\./)).toBeInTheDocument();
    pickMethod(form, "Cash");
    fireEvent.click(within(form).getByRole("button", { name: "تأیید شارژ" }));
    await confirmMoneyReceived();

    expect(await screen.findByRole("status")).toHaveTextContent(
      "کیف پول ۵۰۰٬۰۰۰ تومان شارژ شد. ۸۵٬۰۰۰ تومان بدهی از آن تسویه شد و موجودی ۴۱۵٬۰۰۰ تومان است.",
    );
  });

  it("Charge_LessThanTheDebt_SaysHowMuchStaysOwed", async () => {
    profile({ balance: 0, payableDebt: 900000 });
    const form = await openCharge();

    typeAmount(form, "مبلغ شارژ (تومان)", "500000");

    expect(
      within(form).getByText(/؛ ۵۰۰٬۰۰۰ تومان آن الان و ۴۰۰٬۰۰۰ تومان هنوز می‌ماند\./),
    ).toBeInTheDocument();
  });

  it("Charge_FormOpenedAgain_IsANewChargeWithAnIdOfItsOwn", async () => {
    const api = profile({ extra: { [`POST ${chargesPath}`]: () => json(201, change) } });
    async function chargeOnce() {
      const form = await openCharge();
      typeAmount(form, "مبلغ شارژ (تومان)", "500000");
      pickMethod(form, "Cash");
      fireEvent.click(within(form).getByRole("button", { name: "تأیید شارژ" }));
      await confirmMoneyReceived();
      await screen.findByText("کیف پول ۵۰۰٬۰۰۰ تومان شارژ شد.");
    }

    await chargeOnce();
    await chargeOnce();

    expect(new Set(await sentIds(api, chargesPath)).size).toBe(2);
  });

  it("GiveBack_Owner_GivesTheWholeBalanceWithAReasonAndSaysWhatIsLeft", async () => {
    const api = profile({
      user: owner,
      extra: {
        [`POST ${withdrawalsPath}`]: () =>
          json(201, { ...change, amount: 150000, method: "Cash", balance: 50000 }),
      },
    });
    await balanceShown();
    fireEvent.click(await screen.findByRole("button", { name: "پس دادن موجودی" }));
    const form = await screen.findByRole("form", { name: "پس دادن موجودی" });
    // All of it, unless a smaller amount is typed.
    expect(within(form).getByLabelText("مبلغ (تومان)")).toHaveValue("۲۰۰٬۰۰۰");

    typeAmount(form, "مبلغ (تومان)", "150000");
    pickMethod(form, "Cash");
    fireEvent.click(within(form).getByRole("button", { name: "تأیید پس دادن" }));
    expect(await within(form).findByText("دلیل پس دادن موجودی را وارد کنید.")).toBeInTheDocument();

    fireEvent.change(within(form).getByLabelText("دلیل"), { target: { value: "به درخواست عضو" } });
    fireEvent.click(within(form).getByRole("button", { name: "تأیید پس دادن" }));
    const dialog = await screen.findByRole("dialog", { name: "آیا پول به عضو پس داده شد؟" });
    expect(dialog).toHaveTextContent("۱۵۰٬۰۰۰ تومان");
    expect(dialog).toHaveTextContent("۵۰٬۰۰۰ تومان در آن می‌ماند");
    fireEvent.click(within(dialog).getByRole("button", { name: "بله، پس داده شد" }));

    expect(await screen.findByText("۱۵۰٬۰۰۰ تومان به عضو پس داده شد.")).toBeInTheDocument();
    const [request] = api.requestsTo("POST", withdrawalsPath);
    expect(await request!.clone().json()).toEqual({
      amount: "150000",
      method: "Cash",
      referenceNumber: null,
      reason: "به درخواست عضو",
      isDeskMistake: false,
      requestId: expect.stringMatching(uuid),
    });
  });

  // §18 *Money back*: a wallet ever charged online must not turn a card into cash.
  async function openGiveBackOfAnOnlineWallet() {
    const api = profile({
      user: owner,
      wasChargedOnline: true,
      extra: {
        [`POST ${withdrawalsPath}`]: () => json(201, { ...change, amount: 200000, balance: 0 }),
      },
    });
    await balanceShown();
    fireEvent.click(await screen.findByRole("button", { name: "پس دادن موجودی" }));
    const form = await screen.findByRole("form", { name: "پس دادن موجودی" });
    fireEvent.change(within(form).getByLabelText("دلیل"), { target: { value: "انصراف" } });

    return { api, form };
  }

  async function giveBack(form: HTMLElement) {
    fireEvent.click(within(form).getByRole("button", { name: "تأیید پس دادن" }));
    const dialog = await screen.findByRole("dialog", { name: "آیا پول به عضو پس داده شد؟" });
    fireEvent.click(within(dialog).getByRole("button", { name: "بله، پس داده شد" }));
    expect(await screen.findByText("۲۰۰٬۰۰۰ تومان به عضو پس داده شد.")).toBeInTheDocument();
  }

  it("GiveBack_AWalletChargedOnline_IsByBankTransferWithItsNumber", async () => {
    const { api, form } = await openGiveBackOfAnOnlineWallet();
    expect(within(form).queryByLabelText("روش پرداخت")).not.toBeInTheDocument();

    fireEvent.click(within(form).getByRole("button", { name: "تأیید پس دادن" }));
    expect(
      await within(form).findByText("شماره پیگیری انتقال بانکی را وارد کنید."),
    ).toBeInTheDocument();

    fireEvent.change(within(form).getByLabelText("شماره پیگیری انتقال"), {
      target: { value: "998877" },
    });
    await giveBack(form);

    const [request] = api.requestsTo("POST", withdrawalsPath);
    expect(await request!.clone().json()).toMatchObject({
      method: "BankTransfer",
      referenceNumber: "998877",
      isDeskMistake: false,
    });
  });

  it("GiveBack_ADeskMistakeOnAWalletChargedOnline_GoesTheWayTheOwnerPicks", async () => {
    const { api, form } = await openGiveBackOfAnOnlineWallet();

    fireEvent.click(within(form).getByLabelText("اصلاح شارژی است که پذیرش اشتباه ثبت کرده"));
    // No way is picked for them, and the number is not needed.
    expect(within(form).getByLabelText("روش پرداخت")).toHaveValue("");
    pickMethod(form, "Cash");
    await giveBack(form);

    const [request] = api.requestsTo("POST", withdrawalsPath);
    expect(await request!.clone().json()).toMatchObject({
      method: "Cash",
      referenceNumber: null,
      isDeskMistake: true,
    });
  });

  it("GiveBack_MoreThanTheBalance_IsRefusedBeforeTheQuestion", async () => {
    profile({ user: owner });
    await balanceShown();
    fireEvent.click(await screen.findByRole("button", { name: "پس دادن موجودی" }));
    const form = await screen.findByRole("form", { name: "پس دادن موجودی" });

    typeAmount(form, "مبلغ (تومان)", "200001");
    pickMethod(form, "Cash");
    fireEvent.change(within(form).getByLabelText("دلیل"), { target: { value: "اشتباه" } });
    fireEvent.click(within(form).getByRole("button", { name: "تأیید پس دادن" }));

    expect(
      await within(form).findByText("موجودی کیف پول برای این مبلغ کافی نیست."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("Movements_Opened_NamesEachRowWithTheBalanceItLeft", async () => {
    profile({
      balance: 700000,
      extra: {
        [`GET /api/members/${reza.id}/wallet/movements`]: () =>
          json(200, { items: walletMovements, page: 1, pageSize: 10, totalCount: 3 }),
      },
    });
    await balanceShown();
    fireEvent.click(screen.getByRole("button", { name: "گردش" }));

    const list = await screen.findByRole("list", { name: "گردش کیف پول" });
    const [returned, spent, charged] = within(list).getAllByRole("listitem");
    expect(returned).toHaveTextContent(/برگشت اشتراک ۱۲ جلسه.*\+ ۲۰۰٬۰۰۰ تومان/);
    expect(returned).toHaveTextContent("موجودی: ۷۰۰٬۰۰۰ تومان");
    expect(returned).toHaveTextContent("انصراف عضو");
    expect(spent).toHaveTextContent(/پرداخت هوازی.*− ۶۰٬۰۰۰ تومان/);
    expect(spent).toHaveTextContent("موجودی: ۵۰۰٬۰۰۰ تومان");
    expect(charged).toHaveTextContent(/شارژ.*\+ ۵۶۰٬۰۰۰ تومان/);
    expect(charged).toHaveTextContent("کارت · 889911");
  });

  it("Movements_AnOnlineCharge_SaysSo", async () => {
    profile({
      balance: 560000,
      extra: {
        [`GET /api/members/${reza.id}/wallet/movements`]: () =>
          json(200, {
            items: [{ ...walletMovements[2]!, method: "Online", referenceNumber: "1001" }],
            page: 1,
            pageSize: 10,
            totalCount: 1,
          }),
      },
    });
    await balanceShown();
    fireEvent.click(screen.getByRole("button", { name: "گردش" }));

    const list = await screen.findByRole("list", { name: "گردش کیف پول" });
    expect(within(list).getByRole("listitem")).toHaveTextContent(/شارژ آنلاین.*درگاه · 1001/);
  });
});
