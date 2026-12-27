import { act, fireEvent, screen } from "@testing-library/react";

import { json, mockApi, problem, type Handler } from "@/test/mockApi";

import { returnToStore } from "../auth/returnTo";
import { emptyHome, renderSite, siteAccess } from "../test/renderSite";

const purchaseId = "0199a000-0000-7000-8000-000000000901";
const path = `/api/site/me/purchases/${purchaseId}`;

const open = {
  id: purchaseId,
  purpose: "Plan",
  status: "Open",
  isBeingVerified: false,
  sessionCount: 12,
  durationDays: 45,
  amount: 1_080_000,
  discountAmount: 0,
  startedAt: "2026-10-31T08:00:00Z",
  referenceNumber: null,
  startDate: null,
  endDate: null,
};

const paid = {
  ...open,
  status: "Paid",
  referenceNumber: "18735301",
  startDate: "2026-10-31",
  endDate: "2026-12-14",
};

function renderPurchase(answer: Handler, search = "") {
  const api = mockApi({
    ...emptyHome,
    "GET /api/site/me": () => json(200, siteAccess().me),
    [`GET ${path}`]: answer,
  });
  renderSite(`/purchases/${purchaseId}${search}`, { access: siteAccess() });
  return api;
}

describe("PurchasePage", () => {
  it("Purchase_Paid_ShowsThePlanItsDaysAndTheReference", async () => {
    renderPurchase(() => json(200, paid));

    expect(await screen.findByRole("heading", { name: "پلن شما ثبت شد" })).toBeInTheDocument();
    expect(screen.getByText("۱۲ جلسه - ۴۵ روزه")).toBeInTheDocument();
    expect(screen.getByText("۱۴۰۵/۰۸/۰۹")).toBeInTheDocument();
    expect(screen.getByText("۱۴۰۵/۰۹/۲۳")).toBeInTheDocument();
    expect(screen.getByText("۱٬۰۸۰٬۰۰۰ تومان")).toBeInTheDocument();
    expect(screen.getByText("۱۸۷۳۵۳۰۱")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "صفحهٔ اول" })).toHaveAttribute("href", "/");
  });

  it("Purchase_PaidWithACode_SaysWhatItTookOff", async () => {
    renderPurchase(() => json(200, { ...paid, amount: 864_000, discountAmount: 216_000 }));

    expect(await screen.findByText("۸۶۴٬۰۰۰ تومان")).toBeInTheDocument();
    expect(screen.getByText("تخفیف").parentElement).toHaveTextContent("۲۱۶٬۰۰۰ تومان");
  });

  it("Purchase_PaidThoughTheAddressSaysCancelled_BelievesTheGymsRecord", async () => {
    renderPurchase(() => json(200, paid), "?cancelled=1");

    expect(await screen.findByRole("heading", { name: "پلن شما ثبت شد" })).toBeInTheDocument();
  });

  it("Purchase_Open_SaysNotKnownYetAndAsksAgainUntilItIs", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let answer: object = open;
      const { requestsTo } = renderPurchase(() => json(200, answer));
      expect(await screen.findByText("نتیجهٔ پرداخت هنوز معلوم نیست")).toBeInTheDocument();
      expect(screen.getByText(/دوباره نخرید/)).toBeInTheDocument();

      answer = paid;
      await act(() => vi.advanceTimersByTimeAsync(3_100));
      expect(await screen.findByRole("heading", { name: "پلن شما ثبت شد" })).toBeInTheDocument();

      // Settled: nothing more to ask.
      const asked = requestsTo("GET", path).length;
      await act(() => vi.advanceTimersByTimeAsync(60_000));
      expect(requestsTo("GET", path)).toHaveLength(asked);
    } finally {
      vi.useRealTimers();
    }
  });

  it("Purchase_TheGymDoesNotAnswer_AsksAgainByItselfUntilItDoes", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      let answer = () => json(502, { status: 502 });
      const { requestsTo } = renderPurchase(() => answer());
      expect(
        await screen.findByRole(
          "heading",
          { name: "نتیجه هنوز به گوشی شما نرسیده" },
          { timeout: 3_000 },
        ),
      ).toBeInTheDocument();
      expect(screen.getByText(/دوباره نخرید/)).toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "خرید دوباره" })).not.toBeInTheDocument();

      // Slower after the first minute or so: a gym that is down is not asked every 3 seconds for ever.
      await act(() => vi.advanceTimersByTimeAsync(120_000));
      const before = requestsTo("GET", path).length;
      await act(() => vi.advanceTimersByTimeAsync(60_000));
      expect(requestsTo("GET", path).length - before).toBeLessThanOrEqual(8);
      expect(screen.getByRole("heading", { name: /به گوشی شما نرسیده/ })).toBeInTheDocument();

      answer = () => json(200, paid);
      await act(() => vi.advanceTimersByTimeAsync(25_000));
      expect(await screen.findByRole("heading", { name: "پلن شما ثبت شد" })).toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });

  it("Purchase_OpenAfterACancel_SaysNotPaidAndOffersToBuyAgain", async () => {
    renderPurchase(() => json(200, open), "?cancelled=1");

    expect(await screen.findByRole("heading", { name: "پرداخت انجام نشد" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "خرید دوباره" })).toHaveAttribute("href", "/buy");
  });

  it("Purchase_PaidAndBeingVerified_NeverOffersToPayAgain", async () => {
    renderPurchase(() => json(200, { ...open, isBeingVerified: true }), "?cancelled=1");

    expect(await screen.findByRole("heading", { name: "پرداخت شما رسید" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "خرید دوباره" })).not.toBeInTheDocument();
  });

  it("Purchase_Failed_LeavesNoPlanAndNoDebt", async () => {
    renderPurchase(() => json(200, { ...open, status: "Failed" }));

    expect(await screen.findByRole("heading", { name: "پرداخت انجام نشد" })).toBeInTheDocument();
    expect(screen.getByText(/بدهی‌ای هم ندارید/)).toBeInTheDocument();
  });

  it("Purchase_NotAccepted_SaysTheMoneyGoesBack", async () => {
    renderPurchase(() => json(200, { ...open, status: "NotAccepted" }));

    expect(await screen.findByRole("heading", { name: "این خرید ثبت نشد" })).toBeInTheDocument();
    expect(screen.getByText(/به کارتتان برمی‌گردد/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "خرید دوباره" })).not.toBeInTheDocument();
  });

  it("Purchase_NotTheirsOrUnknown_SaysWhatToDoIfMoneyLeftTheCard", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      const { requestsTo } = renderPurchase(() => problem(404, "OnlinePayments.NotFound"));

      expect(
        await screen.findByText("این خرید پیدا نشد.", undefined, { timeout: 3_000 }),
      ).toBeInTheDocument();
      expect(screen.getByText(/اگر پولی از کارتتان کم شده/)).toBeInTheDocument();

      // An answer like any other: asking again would not change it.
      const asked = requestsTo("GET", path).length;
      await act(() => vi.advanceTimersByTimeAsync(60_000));
      expect(requestsTo("GET", path)).toHaveLength(asked);
    } finally {
      vi.useRealTimers();
    }
  });

  it("Purchases_WithoutAnId_AsksNothingAndSaysWhatToDo", async () => {
    const { unexpected } = mockApi({
      ...emptyHome,
      "GET /api/site/me": () => json(200, siteAccess().me),
    });
    renderSite("/purchases", { access: siteAccess() });

    expect(await screen.findByText(/اگر پولی از کارتتان کم شده/)).toBeInTheDocument();
    expect(unexpected).toEqual([]);
  });

  it("Purchase_InABrowserNobodyIsSignedInTo_SendsThemToTheAppNotToASignIn", () => {
    const { fetchMock } = mockApi({});
    renderSite(`/purchases/${purchaseId}`);

    expect(screen.getByRole("heading", { name: "نتیجه را در اپ ببینید" })).toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();

    // Signing in here is still possible, and leads back to this purchase.
    fireEvent.click(screen.getByRole("link", { name: "ورود در همین مرورگر" }));
    expect(screen.getByRole("heading", { name: "ورود یا ثبت‌نام" })).toBeInTheDocument();
    expect(returnToStore.target()).toBe(`/purchases/${purchaseId}`);
    returnToStore.clear();
  });
});
