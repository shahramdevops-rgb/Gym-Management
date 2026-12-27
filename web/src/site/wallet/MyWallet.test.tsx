import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { json, mockApi, problem, type Handler } from "@/test/mockApi";

import { emptyHome, renderSite, siteAccess, trainer } from "../test/renderSite";

const walletPath = "GET /api/site/me/wallet";
const movementsPath = "GET /api/site/me/wallet/movements";

const plan = { durationDays: 45, totalSessions: 12, isSingleSession: false };

const charge = {
  id: "0199a000-0000-7000-8000-000000000a01",
  kind: "Charge",
  amount: 1_500_000,
  balanceAfter: 1_500_000,
  targetKind: "Wallet",
  subscriptionPlan: null,
  serviceKind: null,
  method: "Card",
  referenceNumber: "123456",
  paidAt: "2026-10-28T08:00:00Z",
};

const spentOnAPlan = {
  ...charge,
  id: "0199a000-0000-7000-8000-000000000a02",
  kind: "Spent",
  amount: 1_080_000,
  balanceAfter: 420_000,
  targetKind: "Subscription",
  subscriptionPlan: plan,
  method: "Wallet",
  referenceNumber: null,
  paidAt: "2026-10-29T08:00:00Z",
};

const returned = {
  ...spentOnAPlan,
  id: "0199a000-0000-7000-8000-000000000a03",
  kind: "Returned",
  balanceAfter: 1_500_000,
};

const spentAtTheCafe = {
  ...spentOnAPlan,
  id: "0199a000-0000-7000-8000-000000000a04",
  amount: 60_000,
  balanceAfter: 1_440_000,
  targetKind: "CafeOrder",
  subscriptionPlan: null,
};

const givenBack = {
  ...charge,
  id: "0199a000-0000-7000-8000-000000000a05",
  kind: "Withdrawal",
  amount: 1_440_000,
  balanceAfter: 0,
  method: "Cash",
  referenceNumber: null,
};

function shown(balance: number, canBeCharged = true, onlineCharge: object | null = null) {
  return { isShown: true, canBeCharged, balance, onlineCharge };
}

function page(items: unknown[], totalCount = items.length) {
  return { items, page: 1, pageSize: 10, totalCount };
}

function render(path: string, handlers: Record<string, Handler>, me = siteAccess().me) {
  const api = mockApi({ ...emptyHome, "GET /api/site/me": () => json(200, me), ...handlers });
  const view = renderSite(path, { access: siteAccess(me) });
  return { ...api, ...view };
}

describe("MyWalletCard", () => {
  it("MyWallet_Shown_HasTheBalanceAndLeadsToItsPage", async () => {
    render("/", { [walletPath]: () => json(200, shown(420_000)) });

    const card = await screen.findByRole("link", { name: /کیف پول من/ });
    expect(card).toHaveAttribute("href", "/wallet");
    expect(card).toHaveTextContent("۴۲۰٬۰۰۰ تومان");
  });

  it("MyWallet_NothingOnIt_IsStillShownWhileTheWalletIsOpen", async () => {
    render("/", { [walletPath]: () => json(200, shown(0)) });

    expect(await screen.findByRole("link", { name: /کیف پول من/ })).toHaveTextContent("۰ تومان");
  });

  it.each<[string, Handler]>([
    ["not shown", () => json(200, { ...shown(0, false), isShown: false })],
    ["not answered", () => problem(500, "Unexpected")],
  ])("MyWallet_%s_LeavesNothingOnTheHome", async (_, answer) => {
    const { requestsTo } = render("/", { [walletPath]: answer });

    await screen.findByRole("heading", { name: "اشتراک من" });
    await waitFor(() => expect(requestsTo("GET", "/api/site/me/wallet").length).toBeGreaterThan(0));
    expect(screen.queryByText(/کیف پول/)).not.toBeInTheDocument();
  });
});

describe("MyWalletPage", () => {
  it("MyWalletPage_Movements_SayWhatEachWasForAndWhatWasLeft", async () => {
    render("/wallet", {
      [walletPath]: () => json(200, shown(0)),
      [movementsPath]: () =>
        json(200, page([givenBack, spentAtTheCafe, returned, spentOnAPlan, charge])),
    });

    const rows = within(await screen.findByRole("list", { name: "گردش کیف پول" })).getAllByRole(
      "listitem",
    );
    expect(rows).toHaveLength(5);
    expect(rows[0]).toHaveTextContent("پس دادن موجودی");
    expect(rows[0]).toHaveTextContent("− ۱٬۴۴۰٬۰۰۰ تومان");
    expect(rows[0]).toHaveTextContent("نقد");
    expect(rows[1]).toHaveTextContent("پرداخت بوفه");
    expect(rows[2]).toHaveTextContent("برگشت اشتراک ۱۲ جلسه - ۴۵ روزه");
    expect(rows[2]).toHaveTextContent("+ ۱٬۰۸۰٬۰۰۰ تومان");
    expect(rows[3]).toHaveTextContent("پرداخت اشتراک ۱۲ جلسه - ۴۵ روزه");
    expect(rows[3]).toHaveTextContent("− ۱٬۰۸۰٬۰۰۰ تومان");
    expect(rows[3]).toHaveTextContent("مانده: ۴۲۰٬۰۰۰ تومان");
    expect(rows[4]).toHaveTextContent("شارژ");
    expect(rows[4]).toHaveTextContent("+ ۱٬۵۰۰٬۰۰۰ تومان");
    expect(rows[4]).toHaveTextContent("پیگیری ۱۲۳۴۵۶");
  });

  it("MyWalletPage_AnOnlineCharge_SaysSo", async () => {
    render("/wallet", {
      [walletPath]: () => json(200, shown(1_500_000)),
      [movementsPath]: () => json(200, page([{ ...charge, method: "Online" }])),
    });

    const list = await screen.findByRole("list", { name: "گردش کیف پول" });
    expect(within(list).getByRole("listitem")).toHaveTextContent(/شارژ آنلاین.*درگاه/);
  });

  it("MyWalletPage_MoreThanAPage_IsReadByPages", async () => {
    const { requestsTo } = render("/wallet", {
      [walletPath]: () => json(200, shown(1_500_000)),
      [movementsPath]: () => json(200, page([charge], 11)),
    });

    fireEvent.click(await screen.findByRole("button", { name: "بعدی" }));

    await waitFor(() => {
      const asked = requestsTo("GET", "/api/site/me/wallet/movements").at(-1)!;
      expect(new URL(asked.url).searchParams.get("Page")).toBe("2");
    });
  });

  it.each([
    [true, "برای شارژ به پذیرش باشگاه بیایید"],
    [false, "شارژ کیف پول فعلاً بسته است"],
  ])("MyWalletPage_Balance_SaysHowItIsCharged: open %s", async (canBeCharged, words) => {
    render("/wallet", {
      [walletPath]: () => json(200, shown(300_000, canBeCharged)),
      [movementsPath]: () => json(200, page([])),
    });

    expect(await screen.findByLabelText("موجودی کیف پول")).toHaveTextContent("۳۰۰٬۰۰۰ تومان");
    expect(screen.getByText(new RegExp(words))).toBeInTheDocument();
    expect(await screen.findByText("هنوز گردشی ندارد.")).toBeInTheDocument();
  });

  it("MyWalletPage_WhenNotShown_GoesHome", async () => {
    const { router } = render("/wallet", {
      [movementsPath]: () => json(200, page([])),
    });

    await waitFor(() => expect(router.state.location.pathname).toBe("/"));
  });

  it("MyWalletPage_ATrainerWhoIsNoMember_GoesHome", async () => {
    const { router } = render(
      "/wallet",
      { [walletPath]: () => problem(404, "Members.NotFound") },
      { member: null, trainer },
    );

    await waitFor(() => expect(router.state.location.pathname).toBe("/"));
  });
});
