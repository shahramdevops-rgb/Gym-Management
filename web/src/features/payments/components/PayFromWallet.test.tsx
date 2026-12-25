import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { currentlyInsidePage, insideRow, openVisit } from "@/test/attendance";
import { cafePage, orderOnAccount, proteinShake } from "@/test/cafe";
import { allLockers, heldLocker, lockerId, lockersPage } from "@/test/lockers";
import { cafeDebtItem, debtItem, memberDebt, reza, serviceChargeDebtItem } from "@/test/members";
import {
  json,
  mockApi,
  problem,
  session,
  signedInHandlers,
  staffUser,
  type Handler,
} from "@/test/mockApi";
import { confirmMoneyReceived, paymentOfActiveSubscription, pickMethod } from "@/test/payments";
import { renderApp } from "@/test/renderApp";
import { activeSubscription, subscriptionsPage } from "@/test/subscriptions";
import { confirmFromWallet, walletHandlers, walletOffAgain } from "@/test/wallets";

/**
 * Paying from the member's wallet, wherever the desk takes money for their items (BUSINESS_RULES.md
 * §18 *Paying from it*, roadmap 18.4): one more method in the same forms, with a question of its own.
 */

const walletOption = "کیف پول (۵۰۰٬۰۰۰ تومان)";

function profile(extra: Record<string, Handler> = {}) {
  const api = mockApi({
    ...signedInHandlers(staffUser),
    [`GET /api/members/${reza.id}`]: () => json(200, reza),
    [`GET /api/members/${reza.id}/subscriptions`]: () => subscriptionsPage([activeSubscription]),
    [`GET /api/members/${reza.id}/debt`]: () => memberDebt(),
    ...walletHandlers(reza.id, 500000),
    ...extra,
  });
  renderApp(`/members/${reza.id}`, { session: session() });

  return api;
}

describe("PayFromWallet", () => {
  it("PlanPayment_MemberWithABalance_IsPaidFromTheWalletAndSaysWhatIsLeft", async () => {
    const path = `/api/subscriptions/${activeSubscription.id}/payments`;
    const api = profile({
      [`POST ${path}`]: () =>
        json(201, { ...paymentOfActiveSubscription, amount: 400000, method: "Wallet" }),
    });
    fireEvent.click(await screen.findByRole("button", { name: /^ثبت پرداخت برای/ }));
    fireEvent.change(screen.getByLabelText("مبلغ (تومان)"), { target: { value: "400000" } });
    await screen.findByRole("option", { name: walletOption });
    pickMethod(document.body, "Wallet");
    fireEvent.click(screen.getByRole("button", { name: "تأیید پرداخت" }));

    // Not "was the money received?": nobody hands anything over.
    const question = await confirmFromWallet();

    expect(question).toContain("۴۰۰٬۰۰۰ تومان");
    expect(question).toContain("۱۰۰٬۰۰۰ تومان در آن می‌ماند");
    expect(await screen.findByText("پرداخت ثبت شد.")).toBeInTheDocument();
    const [request] = api.requestsTo("POST", path);
    expect(await request!.clone().json()).toMatchObject({ amount: "400000", method: "Wallet" });
  });

  it("PlanPayment_MoreThanTheBalance_IsRefusedBeforeTheQuestion", async () => {
    profile();
    fireEvent.click(await screen.findByRole("button", { name: /^ثبت پرداخت برای/ }));
    fireEvent.change(screen.getByLabelText("مبلغ (تومان)"), { target: { value: "500001" } });
    await screen.findByRole("option", { name: walletOption });
    pickMethod(document.body, "Wallet");
    fireEvent.click(screen.getByRole("button", { name: "تأیید پرداخت" }));

    expect(await screen.findByText("موجودی کیف پول برای این مبلغ کافی نیست.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("PlanPayment_SpentOnAnotherComputerMeanwhile_SaysWhyAndOffersWhatIsLeft", async () => {
    let balance = 500000;
    profile({
      [`GET /api/members/${reza.id}/wallet`]: () => json(200, { balance }),
      [`POST /api/subscriptions/${activeSubscription.id}/payments`]: () => {
        balance = 150000;
        return problem(422, "Wallet.NotEnoughBalance");
      },
    });
    fireEvent.click(await screen.findByRole("button", { name: /^ثبت پرداخت برای/ }));
    fireEvent.change(screen.getByLabelText("مبلغ (تومان)"), { target: { value: "400000" } });
    await screen.findByRole("option", { name: walletOption });
    pickMethod(document.body, "Wallet");
    fireEvent.click(screen.getByRole("button", { name: "تأیید پرداخت" }));
    await confirmFromWallet();

    expect(await screen.findByText("موجودی کیف پول برای این مبلغ کافی نیست.")).toBeInTheDocument();
    expect(
      await screen.findByRole("option", { name: "کیف پول (۱۵۰٬۰۰۰ تومان)" }),
    ).toBeInTheDocument();
  });

  it("PlanPayment_WalletSwitchedOffWithABalance_StillOffersIt", async () => {
    // Switching it off stops new charges only: the balance is the member's own money (§18).
    profile(walletHandlers(reza.id, 500000, walletOffAgain));
    fireEvent.click(await screen.findByRole("button", { name: /^ثبت پرداخت برای/ }));

    expect(await screen.findByRole("option", { name: walletOption })).toBeInTheDocument();
  });

  it("PlanPayment_EmptyWallet_OffersTheThreeMethodsOnly", async () => {
    const api = profile(walletHandlers(reza.id, 0));
    fireEvent.click(await screen.findByRole("button", { name: /^ثبت پرداخت برای/ }));
    await waitFor(() =>
      expect(api.requestsTo("GET", `/api/members/${reza.id}/wallet`).length).toBeGreaterThan(0),
    );
    await screen.findByLabelText("موجودی کیف پول");

    const methods = within(screen.getByLabelText("روش پرداخت")).getAllByRole("option");
    expect(methods).toHaveLength(4);
    expect(screen.queryByRole("option", { name: /کیف پول/ })).not.toBeInTheDocument();
  });

  describe("settling", () => {
    const shop = serviceChargeDebtItem({
      id: "0199a000-0000-7000-8000-0000000000b9",
      serviceKind: "Miscellaneous",
      sale: { description: "دستکش", quantity: 1, unitPrice: 80000 },
      price: 80000,
      outstanding: 80000,
    });

    async function openSettlement(items: Parameters<typeof memberDebt>[0], balance = 500000) {
      const api = profile({
        ...walletHandlers(reza.id, balance),
        [`GET /api/members/${reza.id}/debt`]: () => memberDebt(items),
        [`POST /api/members/${reza.id}/settlements`]: () =>
          json(200, { amount: 40000, method: "Wallet", payments: [], remainingDebt: 0 }),
      });
      fireEvent.click(await screen.findByRole("button", { name: "تسویه یکجا" }));
      const form = await screen.findByRole("form", { name: "تسویه یکجا" });

      return { api, form };
    }

    it("Settle_FromTheWallet_SendsItAsTheOneMethod", async () => {
      const { api, form } = await openSettlement([serviceChargeDebtItem(), cafeDebtItem()]);
      await within(form).findByRole("option", { name: walletOption });
      pickMethod(form, "Wallet");
      fireEvent.click(within(form).getByRole("button", { name: "تأیید تسویه" }));

      expect(await confirmFromWallet()).toContain("۴۶۰٬۰۰۰ تومان در آن می‌ماند");
      expect(await screen.findByText(/تسویه ثبت شد: ۴۰٬۰۰۰ تومان \(کیف پول\)/)).toBeInTheDocument();
      const [request] = api.requestsTo("POST", `/api/members/${reza.id}/settlements`);
      expect(await request!.clone().json()).toMatchObject({ amount: "40000", method: "Wallet" });
    });

    it("Settle_WithAShopItemTicked_AsksToUntickItBeforeAnythingIsSent", async () => {
      // فروشگاه, آنالیز and متفرقه are someone else's money, so no wallet pays for them (§18).
      const { api, form } = await openSettlement([cafeDebtItem(), shop]);
      await within(form).findByRole("option", { name: walletOption });
      pickMethod(form, "Wallet");
      fireEvent.click(within(form).getByRole("button", { name: "تأیید تسویه" }));

      expect(
        await within(form).findByText(/تیک فروشگاه، آنالیز و متفرقه را بردارید/),
      ).toBeInTheDocument();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
      expect(api.requestsTo("POST", `/api/members/${reza.id}/settlements`)).toHaveLength(0);

      fireEvent.click(within(form).getByRole("checkbox", { name: /فروشگاه/ }));
      fireEvent.click(within(form).getByRole("button", { name: "تأیید تسویه" }));
      expect(await confirmFromWallet()).toContain("۳۰٬۰۰۰ تومان");
    });

    it("Settle_ShopDebtAlone_DoesNotOfferTheWallet", async () => {
      const { form } = await openSettlement([shop]);
      await screen.findByLabelText("موجودی کیف پول");

      expect(within(form).queryByRole("option", { name: /کیف پول/ })).not.toBeInTheDocument();
    });

    it("Settle_MoreThanTheBalance_IsRefusedBeforeTheQuestion", async () => {
      const { form } = await openSettlement([debtItem()]);
      await within(form).findByRole("option", { name: walletOption });
      pickMethod(form, "Wallet");
      fireEvent.click(within(form).getByRole("button", { name: "تأیید تسویه" }));

      expect(
        await within(form).findByText("موجودی کیف پول برای این مبلغ کافی نیست."),
      ).toBeInTheDocument();
    });
  });

  describe("at the till", () => {
    function till() {
      const api = mockApi({
        ...signedInHandlers(staffUser),
        "GET /api/cafe/products": () => cafePage([proteinShake]),
        [`GET /api/members/${reza.id}`]: () => json(200, reza),
        ...walletHandlers(reza.id, 500000),
        "POST /api/cafe/orders": () =>
          json(201, { ...orderOnAccount, netPaid: 120000, outstanding: 0 }),
      });
      renderApp(`/cafe?member=${reza.id}`, { session: session() });

      return api;
    }

    async function addShake() {
      const drinks = await screen.findByRole("region", { name: "نوشیدنی" });
      fireEvent.click(within(drinks).getByRole("button", { name: /شیک پروتئین/ }));
      await screen.findByRole("option", { name: walletOption });
    }

    it("Till_MembersOrder_IsPaidFromTheirWallet", async () => {
      const api = till();
      await addShake();
      pickMethod(document.body, "Wallet");
      fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));

      expect(await confirmFromWallet()).toContain("۳۸۰٬۰۰۰ تومان در آن می‌ماند");
      await screen.findByRole("status");
      const [request] = api.requestsTo("POST", "/api/cafe/orders");
      expect(((await request!.clone().json()) as { payment: unknown }).payment).toEqual({
        amount: "120000",
        method: "Wallet",
        referenceNumber: null,
      });
    });

    it("Till_TheMemberTakenOff_LosesTheirWalletAndTheChoice", async () => {
      const api = till();
      await addShake();
      pickMethod(document.body, "Wallet");

      fireEvent.click(screen.getByRole("button", { name: "مشتری آزاد" }));

      await waitFor(() =>
        expect(screen.queryByRole("option", { name: walletOption })).not.toBeInTheDocument(),
      );
      expect(screen.getByLabelText("روش پرداخت")).toHaveValue("");
      fireEvent.click(screen.getByRole("button", { name: "ثبت سفارش" }));
      expect(await screen.findByText("روش پرداخت را انتخاب کنید.")).toBeInTheDocument();
      expect(api.requestsTo("POST", "/api/cafe/orders")).toHaveLength(0);
    });
  });

  describe("in the locker's box", () => {
    const visit = { ...openVisit(reza.id), lockerId: lockerId(2), lockerNumber: 2 };

    async function lockerBox(extra: Record<string, Handler> = {}) {
      const api = mockApi({
        ...signedInHandlers(staffUser),
        "GET /api/lockers": () => lockersPage(allLockers(heldLocker(2, reza.id, reza.fullName))),
        "GET /api/attendance/currently-inside": () =>
          currentlyInsidePage([insideRow(reza.fullName, visit)]),
        [`GET /api/members/${reza.id}/debt`]: () => memberDebt(),
        [`GET /api/members/${reza.id}/subscriptions`]: () => subscriptionsPage([]),
        "GET /api/cafe/orders": () => cafePage([]),
        ...walletHandlers(reza.id, 500000),
        ...extra,
      });
      renderApp("/", { session: session() });
      fireEvent.click(await screen.findByRole("button", { name: /^کمد ۲،/ }));
      await screen.findByRole("dialog");

      return api;
    }

    it("VisitBox_WalletInUse_ShowsTheBalanceAndChargesIt", async () => {
      const api = await lockerBox({
        [`POST /api/members/${reza.id}/wallet/charges`]: () =>
          json(201, {
            paymentId: "p1",
            amount: 200000,
            method: "Cash",
            referenceNumber: null,
            paidAt: "2026-09-18T09:00:00Z",
            balance: 700000,
          }),
      });
      const box = await screen.findByRole("region", { name: "کیف پول" });
      expect(box).toHaveTextContent("کیف پول: ۵۰۰٬۰۰۰ تومان");
      // Money is given back on the profile only.
      expect(within(box).queryByRole("button", { name: /پس دادن/ })).not.toBeInTheDocument();

      fireEvent.click(within(box).getByRole("button", { name: "شارژ" }));
      fireEvent.change(await within(box).findByLabelText("مبلغ شارژ (تومان)"), {
        target: { value: "200000" },
      });
      pickMethod(box, "Cash");
      fireEvent.click(within(box).getByRole("button", { name: "تأیید شارژ" }));
      await confirmMoneyReceived();

      expect(await within(box).findByText("کیف پول ۲۰۰٬۰۰۰ تومان شارژ شد.")).toBeInTheDocument();
      expect(api.requestsTo("POST", `/api/members/${reza.id}/wallet/charges`)).toHaveLength(1);
    });

    it("VisitBox_SwitchedOffWithNothingOnIt_SaysNothingOfAWallet", async () => {
      const api = await lockerBox(walletHandlers(reza.id, 0, walletOffAgain));

      await waitFor(() =>
        expect(api.requestsTo("GET", `/api/members/${reza.id}/wallet`)).toHaveLength(1),
      );
      await screen.findByText("این عضو بدهی ندارد.");
      expect(screen.queryByRole("region", { name: "کیف پول" })).not.toBeInTheDocument();
    });
  });
});
