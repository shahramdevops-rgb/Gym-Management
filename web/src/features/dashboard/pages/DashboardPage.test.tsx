import { fireEvent, screen, waitFor, within } from "@testing-library/react";

import { gymToday } from "@/lib/format";
import { json, mockApi, owner, session, signedInHandlers, staffUser } from "@/test/mockApi";
import {
  absenceSmsEffect,
  ali,
  financialReport,
  needsAttention,
  reportHandlers,
} from "@/test/reports";
import { renderApp } from "@/test/renderApp";
import { walletOn } from "@/test/wallets";

import { presetRange } from "../range";

const dashboard = { ...signedInHandlers(owner), ...reportHandlers };

/** The reports that take a range; the other three are of today. */
const rangeReports = [
  "/api/reports/financial",
  "/api/reports/attendance",
  "/api/reports/members",
  "/api/reports/free-plans",
  "/api/reports/cafe-products",
];

function queryOf(request: Request) {
  const url = new URL(request.url);
  return { from: url.searchParams.get("From"), to: url.searchParams.get("To") };
}

function card(label: string) {
  const term = screen.getAllByText(label).find((element) => element.tagName === "DT");
  if (term === undefined || term.parentElement === null) {
    throw new Error(`No card is labelled ${label}`);
  }
  return term.parentElement;
}

/** «اثر پیامک غیبت» in «نیاز به اقدام», once it has come. */
async function absenceBox() {
  const heading = await screen.findByRole("heading", { name: "اثر پیامک غیبت", level: 4 });
  const box = heading.closest("section");
  if (box === null) {
    throw new Error("No box for the absence SMS's effect");
  }
  return box;
}

/** The lines in a card's corner, each as its words and its figure run together. */
function breakdownOf(cardElement: HTMLElement) {
  return within(cardElement)
    .getAllByRole("listitem")
    .map((row) => row.textContent);
}

describe("DashboardPage", () => {
  // The route loads the page lazily (router.tsx). Loading it once here, before any test, keeps
  // that first load out of the tests' own one-second waits: on a busy machine the first test of
  // the file otherwise ran out of time while the module was still being transformed.
  beforeAll(async () => {
    await import("./DashboardPage");
  });

  it("DashboardPage_Staff_SeesNoAccessMessageAndNoRequest", async () => {
    const api = mockApi(signedInHandlers(staffUser));

    renderApp("/dashboard", { session: session() });

    // §12: reports are the Owner's, reading included.
    expect(await screen.findByText("اجازهٔ دسترسی به این بخش را ندارید.")).toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/reports/financial")).toHaveLength(0);
    expect(api.requestsTo("GET", "/api/reports/needs-attention")).toHaveLength(0);
  });

  it("DashboardPage_Staff_HasNoMenuItem", async () => {
    mockApi(signedInHandlers(staffUser));

    renderApp("/", { session: session() });

    await screen.findByRole("link", { name: /ورود با کمد/ });
    expect(screen.queryByRole("link", { name: /داشبورد/ })).not.toBeInTheDocument();
  });

  it("DashboardPage_Opened_AsksEveryReportForThisJalaliMonth", async () => {
    const api = mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    const month = presetRange("month", gymToday());
    for (const path of rangeReports) {
      expect(api.requestsTo("GET", path).map(queryOf)).toEqual([month]);
    }
    expect(screen.getByRole("button", { name: "این ماه" })).toHaveAttribute("aria-pressed", "true");
    expect(api.unexpected).toEqual([]);
  });

  it("DashboardPage_FreePlans_ListedUnderTheSummaryWithTheirReason", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    // §12 Free plans (6.5.39): left out of every figure, so listed on their own.
    const list = await screen.findByRole("region", { name: "پلن‌های رایگان" });
    expect(within(list).getByText("۱ پلن")).toBeInTheDocument();
    expect(within(list).getByRole("link", { name: "سارا امینی" })).toHaveAttribute(
      "href",
      "/members/0199a000-0000-7000-8000-0000000000d9",
    );
    expect(within(list).getByText("۳ از ۱۲ جلسه")).toBeInTheDocument();
    expect(within(list).getByText(/بستگان درجه یک/)).toBeInTheDocument();
    expect(within(list).getByText("فعال")).toBeInTheDocument();
  });

  it("DashboardPage_NoFreePlans_SaysSoInTheirList", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/free-plans": () =>
        json(200, { from: "2026-09-23", to: "2026-10-04", plans: [] }),
    });
    renderApp("/dashboard", { session: session() });

    const list = await screen.findByRole("region", { name: "پلن‌های رایگان" });
    expect(within(list).getByText("در این بازه پلن رایگانی داده نشده است.")).toBeInTheDocument();
    expect(within(list).getByText("۰ پلن")).toBeInTheDocument();
  });

  it("DashboardPage_PresetPressed_AsksForItsRangeAndKeepsItInTheUrl", async () => {
    const api = mockApi(dashboard);
    const { router } = renderApp("/dashboard", { session: session() });
    await screen.findByText("خلاصهٔ بازه");

    fireEvent.click(screen.getByRole("button", { name: "ماه قبل" }));

    const lastMonth = presetRange("lastMonth", gymToday());
    await waitFor(() =>
      expect(api.requestsTo("GET", "/api/reports/financial").map(queryOf)).toContainEqual(
        lastMonth,
      ),
    );
    expect(router.state.location.search).toBe(`?from=${lastMonth.from}&to=${lastMonth.to}`);
    expect(screen.getByRole("button", { name: "ماه قبل" })).toHaveAttribute("aria-pressed", "true");
    // The figures of today do not depend on the range: asked once, not again.
    expect(api.requestsTo("GET", "/api/reports/needs-attention")).toHaveLength(1);
  });

  it("DashboardPage_RangeOfOnesOwnInTheUrl_OpensTheDateBoxesAndAsksForIt", async () => {
    const api = mockApi(dashboard);
    renderApp("/dashboard?from=2026-09-01&to=2026-09-15", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    expect(api.requestsTo("GET", "/api/reports/financial").map(queryOf)).toEqual([
      { from: "2026-09-01", to: "2026-09-15" },
    ]);
    expect(screen.getByLabelText("از تاریخ")).toHaveValue("۱۴۰۵/۰۶/۱۰");
    expect(screen.getByLabelText("تا تاریخ")).toHaveValue("۱۴۰۵/۰۶/۲۴");
    expect(screen.getByRole("button", { name: "دلخواه" })).toHaveAttribute("aria-pressed", "true");
  });

  it("DashboardPage_BackwardsRange_SaysSoAndAsksNoRangeReport", async () => {
    const api = mockApi(dashboard);
    renderApp("/dashboard?from=2026-09-15&to=2026-09-01", { session: session() });

    expect(await screen.findByText("بازهٔ تاریخ نامعتبر است.")).toBeInTheDocument();
    // The lists of today still come.
    await screen.findByText("نیاز به اقدام");
    for (const path of rangeReports) {
      expect(api.requestsTo("GET", path)).toHaveLength(0);
    }
  });

  it("DashboardPage_RangeOverAYear_SaysSoAndAsksNoRangeReport", async () => {
    const api = mockApi(dashboard);
    renderApp("/dashboard?from=2025-01-01&to=2026-09-01", { session: session() });

    expect(await screen.findByText("بازهٔ گزارش حداکثر یک سال (۳۶۶ روز) است.")).toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/reports/financial")).toHaveLength(0);
  });

  it("DashboardPage_Loaded_ShowsTheFiguresAndTheirChangeSinceTheRangeBefore", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");

    // 7,000,000 after 6,000,000: up, and good news.
    expect(within(card("سود خالص")).getByText(/۱۷٪ بیشتر از بازهٔ قبل/)).toHaveClass(
      "text-success-ink",
    );

    // Expenses going up is bad news, whatever the arrow's direction.
    expect(within(card("هزینه‌ها")).getByText(/۲۵٪ بیشتر از بازهٔ قبل/)).toHaveClass(
      "text-destructive",
    );
    // §12: «فروش» leaves فروشگاه, آنالیز and متفرقه out, and its name says so (1405/07/14, 07/15).
    expect(card("فروش (به غیر از آنالیز، فروشگاه و متفرقه)")).toHaveTextContent(
      "بدون تغییر نسبت به بازهٔ قبل",
    );
    // Nothing before: a percent would say nothing, so the figure before is shown.
    expect(card("دریافتی بوفه")).toHaveTextContent("بازهٔ قبل: ۰ تومان");

    expect(within(card("ورود اعضا")).getByText(/۲۰٪ کمتر از بازهٔ قبل/)).toHaveClass(
      "text-destructive",
    );
    expect(card("ورود اعضا")).toHaveTextContent("۱۲ عضو مختلف");
    // 3 renewed of the 4 decided; the one still waiting is left out (§12).
    // In plain words (1405/07/14): what it measures, and the counts it is made of in the corner,
    // 3 renewed ÷ (3 + 1 not renewed); the one still waiting is left out.
    const renewal = card("نرخ تمدید");
    expect(renewal).toHaveTextContent("۷۵٪");
    expect(renewal).toHaveTextContent(
      "از اعضایی که پلنشان در این بازه تمام شد، چند درصد تا ۳۰ روز بعد دوباره پلن خریدند.",
    );
    expect(breakdownOf(renewal)).toEqual([
      "تمدید کردند۳ پلن",
      "تمدید نکردند۱ پلن",
      "در انتظار۱ پلن",
    ]);
  });

  it("DashboardPage_NetProfitThenSales_ComeFirstSalesSplitIntoPaidAndOwed", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    // 1405/07/14: «فروش» took «درآمد ناخالص»'s place, and «صندوق نقدی» is gone.
    // 1405/07/21: «سود خالص» moved before it, where the eye starts (the UX review).
    const terms = screen.getAllByRole("term").map((term) => term.textContent);
    expect(terms.slice(0, 9)).toEqual([
      "سود خالص",
      "فروش (به غیر از آنالیز، فروشگاه و متفرقه)",
      "دریافتی",
      "دریافتی آنالیز و فروشگاه",
      "دریافتی متفرقه",
      "دریافتی بوفه",
      "دریافتی هوازی",
      "دریافتی پلن",
      "دریافتی تک‌جلسه‌ای",
    ]);
    expect(terms).not.toContain("درآمد ناخالص");
    expect(terms).not.toContain("صندوق نقدی");
    // Taken off the summary, 1405/07/14.
    expect(terms).not.toContain("سود بوفه");
    // Renamed, 1405/07/14.
    expect(terms).not.toContain("خرید پلن");

    // A sale on credit is in «فروش» but not in the drawer, so it is written apart (§12).
    const sales = card("فروش (به غیر از آنالیز، فروشگاه و متفرقه)");
    expect(sales).toHaveTextContent("۱۵٬۰۰۰٬۰۰۰ تومان");
    expect(breakdownOf(sales)).toEqual(["پرداخت‌شده۱۳٬۰۰۰٬۰۰۰ تومان", "مانده۲٬۰۰۰٬۰۰۰ تومان"]);
  });

  it("DashboardPage_Received_IsWhatCameInByMethodWithTheShopAnalysisAndOtherApart", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    // What the drawer, the card reader and the account should hold: the three add up to it.
    const received = card("دریافتی");
    expect(received).toHaveTextContent("۱۰٬۸۰۰٬۰۰۰ تومان");
    expect(received).toHaveTextContent("بازهٔ قبل: ۰ تومان");
    expect(breakdownOf(received)).toEqual([
      "کارت۷٬۸۰۰٬۰۰۰ تومان",
      "انتقال۰ تومان",
      "نقد۳٬۰۰۰٬۰۰۰ تومان",
    ]);

    const shop = card("دریافتی آنالیز و فروشگاه");
    expect(shop).toHaveTextContent("۱٬۲۰۰٬۰۰۰ تومان");
    expect(breakdownOf(shop)).toEqual(["کارت۱٬۲۰۰٬۰۰۰ تومان", "انتقال۰ تومان", "نقد۰ تومان"]);

    // Task 6.5.36: متفرقه is someone else's money too, on a card of its own.
    const other = card("دریافتی متفرقه");
    expect(other).toHaveTextContent("۳۰۰٬۰۰۰ تومان");
    expect(breakdownOf(other)).toEqual(["کارت۰ تومان", "انتقال۰ تومان", "نقد۳۰۰٬۰۰۰ تومان"]);
  });

  it("DashboardPage_CafeReceived_IsOneFigureWithoutTheMethods", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    // The cafe's net money of the range, part of «دریافتی», with nothing in its corner.
    const cafe = card("دریافتی بوفه");
    expect(cafe).toHaveTextContent("۱٬۲۰۰٬۰۰۰ تومان");
    expect(cafe).toHaveTextContent("جزئی از «دریافتی» است");
    expect(cafe).toHaveTextContent("بازهٔ قبل: ۰ تومان");
    expect(within(cafe).queryAllByRole("listitem")).toEqual([]);
  });

  it("DashboardPage_CardioReceived_IsOneFigureAfterTheCafe", async () => {
    const cardio = { received: 500000, refunded: 100000, net: 400000 };
    mockApi({
      ...dashboard,
      "GET /api/reports/financial": () =>
        json(200, {
          ...financialReport,
          current: {
            ...financialReport.current,
            bySource: financialReport.current.bySource.map((row) =>
              row.source === "Cardio" ? { ...row, money: cardio } : row,
            ),
          },
        }),
    });
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    const terms = screen.getAllByRole("term").map((term) => term.textContent);
    expect(terms.indexOf("دریافتی هوازی")).toBe(terms.indexOf("دریافتی بوفه") + 1);
    // Net of the refund, part of «دریافتی», with nothing in its corner.
    const cardioCard = card("دریافتی هوازی");
    expect(cardioCard).toHaveTextContent("۴۰۰٬۰۰۰ تومان");
    expect(cardioCard).toHaveTextContent("پول هوازی که در بازه آمد");
    expect(cardioCard).toHaveTextContent("بازهٔ قبل: ۰ تومان");
    expect(within(cardioCard).queryAllByRole("listitem")).toEqual([]);
  });

  it("DashboardPage_PlansAndSingleVisits_ShowWhatWasSoldByTheDayOfTheSale", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    // What they sold for, paid or not (1405/07/14), not the 9,000,000 paid for plans so far.
    const plans = card("دریافتی پلن");
    expect(plans).toHaveTextContent("۱۰٬۸۰۰٬۰۰۰ تومان");
    expect(plans).toHaveTextContent("۱۲ پلن در این بازه فروخته شد، پرداخت شده یا نشده");
    expect(plans).toHaveTextContent("بازهٔ قبل: ۰ تومان");
    // Like «فروش», what of it is paid and what is still owed.
    expect(breakdownOf(plans)).toEqual(["پرداخت‌شده۹٬۰۰۰٬۰۰۰ تومان", "مانده۱٬۸۰۰٬۰۰۰ تومان"]);
    const singleVisits = card("دریافتی تک‌جلسه‌ای");
    expect(singleVisits).toHaveTextContent("۶۰۰٬۰۰۰ تومان");
    expect(singleVisits).toHaveTextContent("۴ تک‌جلسه در این بازه فروخته شد");
    expect(breakdownOf(singleVisits)).toEqual(["پرداخت‌شده۶۰۰٬۰۰۰ تومان", "مانده۰ تومان"]);
  });

  it("DashboardPage_ConversionRate_LeavesThoseStillWaitingOut", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    // Six new people, two converted, two still inside their 30 days: 2 of 4 (§12).
    const conversion = card("نرخ تبدیل تک‌جلسه‌ای به پلن");
    expect(conversion).toHaveTextContent("۵۰٪");
    expect(conversion).toHaveTextContent("۲ از ۴ نفر تا ۳۰ روز بعد پلن خریدند؛ ۲ در انتظار");
  });

  it("DashboardPage_AbsenceSms_IsInNeedsAttentionWithEverythingSinceTheFirst", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    const box = await absenceBox();
    // Not a card of «خلاصهٔ بازه»: it does not follow the range (§12 *The absence SMS's effect*).
    expect(
      screen.queryAllByText("اثر پیامک غیبت").filter((element) => element.tagName === "DT"),
    ).toEqual([]);
    expect(box).toHaveTextContent("۵ پیامک");
    expect(box).toHaveTextContent("همهٔ پیامک‌های غیبت از ۱۴۰۵/۰۶/۲۱ تا امروز.");
    // Two came back, one did not: 2 of 3; the one waiting and the one not measurable are left out.
    expect(box).toHaveTextContent("۶۷٪۲ از ۳ نفر تا ۵ روز بعد از پیامک آمدند");
    expect(box).toHaveTextContent("هزینهٔ کل۶۷۵ تومان");
    expect(box).toHaveTextContent("هزینه برای هر برگشت۳۳۸ تومان");
    expect(box).toHaveTextContent(
      "«قابل سنجش نیست»: پلن عضو در آن ۵ روز تمام می‌شد، لغو شد یا فریز شد؛ در درصد حساب نمی‌شود.",
    );

    // How soon those who came back came: one the same day, one three days after.
    const byDay = within(
      screen.getByRole("heading", { name: /چند روز بعد از پیامک آمدند/ }).parentElement!,
    )
      .getAllByRole("listitem")
      .map((column) => column.textContent);
    expect(byDay).toEqual([
      "۱همان روز",
      "۰۱ روز بعد",
      "۰۲ روز بعد",
      "۱۳ روز بعد",
      "۰۴ روز بعد",
      "۰۵ روز بعد",
    ]);

    // The latest month first; مهر's one waiting and one not measurable leave 2 of 2.
    const months = within(screen.getByRole("heading", { name: "ماه به ماه" }).parentElement!)
      .getAllByRole("listitem")
      .map((row) => row.textContent);
    expect(months).toEqual(["مهر ۱۴۰۵۴ پیامک، ۲ برگشت۱۰۰٪", "شهریور ۱۴۰۵۱ پیامک، ۰ برگشت۰٪"]);
  });

  it("DashboardPage_AbsenceSms_TakesOldDebtsPlaceWhichMovesToTheEnd", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await absenceBox();
    // The panel's own lists: «پلن‌های رایگان» (6.5.39) is a list of the range's, outside it.
    const panel = screen.getByText("نیاز به اقدام").closest<HTMLElement>("[data-slot='card']")!;
    const lists = within(panel)
      .getAllByRole("heading", { level: 4 })
      .map((heading) => heading.textContent);
    expect(lists).toEqual([
      "رو به پایان، بدون تمدید",
      "رفته در ۳۰ روز اخیر",
      "مدتی است نیامده",
      "اثر پیامک غیبت",
      "چک و قسط نزدیک سررسید",
      "بدهی قدیمی",
    ]);
  });

  it("DashboardPage_AbsenceSmsNames_GroupsTheLast30DaysWithWhatBecameOfEach", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    fireEvent.click(within(await absenceBox()).getByRole("button", { name: "فهرست نام‌ها" }));

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByRole("heading", { level: 2 })).toHaveTextContent(
      "پیامک‌های غیبت ۳۰ روز اخیر",
    );
    const headings = within(dialog)
      .getAllByRole("heading", { level: 3 })
      .map((heading) => heading.textContent);
    expect(headings).toEqual([
      "برگشتند (۲ نفر)",
      "در انتظار (۱ نفر)",
      "برنگشتند (۱ نفر)",
      "قابل سنجش نیست (۱ نفر)",
    ]);
    expect(within(dialog).getByRole("link", { name: ali.fullName })).toHaveAttribute(
      "href",
      `/members/${ali.memberId}`,
    );
    const rows = within(dialog)
      .getAllByRole("listitem")
      .map((row) => row.textContent);
    expect(rows).toEqual([
      "ععلی محمدیپیامک: ۱۴۰۵/۰۷/۰۹همان روز آمد",
      "ممریم احمدیپیامک: ۱۴۰۵/۰۷/۰۳بعد از ۳ روز آمد",
      "ررضا کریمیپیامک: ۱۴۰۵/۰۷/۱۱۳ روز مانده",
      "ززهرا رضاییپیامک: ۱۴۰۵/۰۶/۲۱نیامد",
      "ححسن نوریپیامک: ۱۴۰۵/۰۷/۰۶قابل سنجش نیست",
    ]);
  });

  it("DashboardPage_AbsenceSmsNames_LeaveOutMessagesOlderThan30Days", async () => {
    const message = absenceSmsEffect.messages[3];
    mockApi({
      ...dashboard,
      "GET /api/reports/absence-sms": () =>
        json(200, {
          ...absenceSmsEffect,
          // The report's today is 2026-10-04: 30 days back, today included, start on 2026-09-05.
          messages: [
            {
              ...message,
              notificationId: "0199a000-0000-7000-8000-0000000000f1",
              fullName: "روز سی‌ام",
              sentOn: "2026-09-05",
            },
            {
              ...message,
              notificationId: "0199a000-0000-7000-8000-0000000000f2",
              fullName: "روز سی‌ویکم",
              sentOn: "2026-09-04",
            },
          ],
        }),
    });
    renderApp("/dashboard", { session: session() });

    fireEvent.click(within(await absenceBox()).getByRole("button", { name: "فهرست نام‌ها" }));

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("روز سی‌ام")).toBeInTheDocument();
    expect(within(dialog).queryByText("روز سی‌ویکم")).not.toBeInTheDocument();
  });

  it("DashboardPage_NoAbsenceSms_SaysSoWithNoList", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/absence-sms": () =>
        json(200, {
          ...absenceSmsEffect,
          sent: 0,
          cameBack: 0,
          waiting: 0,
          didNotComeBack: 0,
          notMeasurable: 0,
          averageDaysToComeBack: null,
          cameBackByDay: [0, 0, 0, 0, 0, 0],
          costToman: 0,
          costPerReturnToman: null,
          messages: [],
        }),
    });
    renderApp("/dashboard", { session: session() });

    const box = await absenceBox();
    expect(box).toHaveTextContent("هنوز پیامک غیبتی فرستاده نشده است.");
    expect(within(box).queryByRole("button")).not.toBeInTheDocument();
  });

  it("DashboardPage_Profit_IsShownInGreen", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    // §12: a profit is green.
    expect(within(card("سود خالص")).getByText("۷٬۰۰۰٬۰۰۰ تومان")).toHaveClass("text-success-ink");
  });

  it("DashboardPage_Loss_IsRedWithItsMinusSign", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/financial": () =>
        json(200, {
          ...financialReport,
          current: { ...financialReport.current, netProfit: -30500000 },
        }),
    });
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    // §12: a month with more expenses than revenue is a loss, shown as one, not as «—».
    const loss = within(card("سود خالص")).getByText(/۳۰٬۵۰۰٬۰۰۰ تومان$/);
    expect(loss.textContent).toMatch(/^\u200e\u2212۳۰٬۵۰۰٬۰۰۰ تومان$/);
    expect(loss).toHaveClass("text-destructive");
  });

  it("DashboardPage_ZeroProfit_IsNeitherColour", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/financial": () =>
        json(200, {
          ...financialReport,
          current: { ...financialReport.current, netProfit: 0 },
        }),
    });
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    const zero = within(card("سود خالص")).getByText("۰ تومان");
    expect(zero).not.toHaveClass("text-success-ink");
    expect(zero).not.toHaveClass("text-destructive");
  });

  it("DashboardPage_Loaded_ShowsThePlansAndDebtsOfToday", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByRole("heading", { name: "امروز" });
    expect(card("پلن فعال")).toHaveTextContent("۴۲");
    expect(card("پلن فریز")).toHaveTextContent("۳");
    expect(card("کل مطالبات")).toHaveTextContent("۳٬۵۰۰٬۰۰۰ تومان");
    expect(card("مطالبات بیش از ۳۰ روز")).toHaveTextContent("۲٬۰۰۰٬۰۰۰ تومان");
  });

  it("DashboardPage_NeedsAttention_ListsWhoToCallWithALinkToTheirProfile", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    const runningOut = await screen.findByRole("region", { name: "رو به پایان، بدون تمدید" });
    expect(within(runningOut).getByRole("link", { name: ali.fullName })).toHaveAttribute(
      "href",
      `/members/${ali.memberId}`,
    );
    expect(runningOut).toHaveTextContent("جلسه‌ای نمانده");
    expect(runningOut).toHaveTextContent("۰۹۱۲ ۱۲۳ ۴۵۶۷");

    const oldDebts = screen.getByRole("region", { name: "بدهی قدیمی" });
    expect(oldDebts).toHaveTextContent("۲٬۰۰۰٬۰۰۰ تومان");

    expect(screen.getByRole("region", { name: "مدتی است نیامده" })).toHaveTextContent(
      "کسی در این فهرست نیست.",
    );
    // Nothing owed by walk-ins or guests: the line is left out.
    expect(screen.queryByText(/مشتری آزاد بوفه و مهمان‌ها/)).not.toBeInTheDocument();
  });

  it("DashboardPage_SignInCodeLimitReached_IsInNeedsAttentionWithALinkToTheSms", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/needs-attention": () =>
        json(200, { ...needsAttention, signInCodeLimitReached: true }),
    });
    renderApp("/dashboard", { session: session() });

    // §15: today's code SMS for the site are used up, so nobody can sign in until tomorrow.
    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent(/سقف روزانهٔ پیامک کد ورود سایت امروز پر شده است/);
    expect(within(alert).getByRole("link", { name: "پیامک‌ها" })).toHaveAttribute("href", "/sms");
  });

  it("DashboardPage_SignInCodesLeft_SaysNothingAboutThem", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("نیاز به اقدام");
    expect(screen.queryByText(/پیامک کد ورود سایت/)).not.toBeInTheDocument();
  });

  it("DashboardPage_OldDebtWithoutAMember_IsOneFigureBesideTheList", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/needs-attention": () =>
        json(200, {
          ...needsAttention,
          absent: [{ ...ali, lastVisitOn: null, daysAway: 12 }],
          oldDebtWithoutMember: 150000,
        }),
    });
    renderApp("/dashboard", { session: session() });

    expect(
      await screen.findByText("بدهی قدیمی مشتری آزاد بوفه و مهمان‌ها: ۱۵۰٬۰۰۰ تومان"),
    ).toBeInTheDocument();
    const absent = screen.getByRole("region", { name: "مدتی است نیامده" });
    expect(absent).toHaveTextContent("۱۲ روز");
    expect(absent).toHaveTextContent("از شروع پلن نیامده");
  });

  it("DashboardPage_PayablesDue_ListsEachWithKindOverdueAndTodayMarked", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/needs-attention": () =>
        json(200, {
          ...needsAttention,
          payablesDue: [
            {
              payableId: "0199a000-0000-7000-8000-0000000000e1",
              kind: "Cheque",
              payee: "فروشگاه تجهیزات",
              amount: 50000000,
              dueDate: "2026-09-28",
              description: "تردمیل",
              installmentNumber: null,
              installmentCount: null,
            },
            {
              payableId: "0199a000-0000-7000-8000-0000000000e2",
              kind: "Installment",
              payee: "بانک ملت",
              amount: 8000000,
              dueDate: "2026-10-04",
              description: "وام دستگاه",
              installmentNumber: 2,
              installmentCount: 12,
            },
          ],
        }),
    });
    renderApp("/dashboard", { session: session() });

    // §9: past its date and not marked stays on the list, marked; the date is Jalali.
    const payables = await screen.findByRole("region", { name: "چک و قسط نزدیک سررسید" });
    const [overdue, dueToday] = within(payables).getAllByRole("listitem");
    expect(overdue).toHaveTextContent("فروشگاه تجهیزات");
    expect(overdue).toHaveTextContent("چک — تردمیل");
    expect(overdue).toHaveTextContent("۵۰٬۰۰۰٬۰۰۰ تومان");
    expect(overdue).toHaveTextContent("سررسید گذشته، ۱۴۰۵/۰۷/۰۶");
    expect(dueToday).toHaveTextContent("قسط ۲ از ۱۲ — وام دستگاه");
    expect(dueToday).toHaveTextContent("امروز، ۱۴۰۵/۰۷/۱۲");
    expect(within(payables).getByRole("link", { name: "همهٔ چک‌ها و قسط‌ها" })).toHaveAttribute(
      "href",
      "/payables",
    );
  });

  // ---- Online plans (roadmap 17.4) ----

  it("DashboardPage_MoneyThroughTheGateway_IsALineOfItsOwn", async () => {
    const withOnline = (rows: typeof financialReport.current.byMethod) =>
      rows.map((row) =>
        row.method === "Online"
          ? { ...row, money: { received: 1440000, refunded: 0, net: 1440000 } }
          : row,
      );
    mockApi({
      ...dashboard,
      "GET /api/reports/financial": () =>
        json(200, {
          ...financialReport,
          current: {
            ...financialReport.current,
            byMethod: withOnline(financialReport.current.byMethod),
            receivedByMethod: withOnline(financialReport.current.receivedByMethod),
          },
        }),
    });
    renderApp("/dashboard", { session: session() });

    await screen.findByText("خلاصهٔ بازه");
    const received = card("دریافتی");
    expect(received).toHaveTextContent("۱۲٬۲۴۰٬۰۰۰ تومان");
    expect(breakdownOf(received)).toEqual([
      "کارت۷٬۸۰۰٬۰۰۰ تومان",
      "انتقال۰ تومان",
      "درگاه۱٬۴۴۰٬۰۰۰ تومان",
      "نقد۳٬۰۰۰٬۰۰۰ تومان",
    ]);
    // Nothing of the shop's came by the gateway, so its card keeps the desk's three.
    expect(breakdownOf(card("دریافتی آنالیز و فروشگاه"))).toHaveLength(3);
  });

  const refund = {
    ...ali,
    onlineRefundId: "0199a000-0000-7000-8000-0000000000f7",
    source: "Subscription",
    amount: 1440000,
    cardNumber: "502229******5995",
    referenceNumber: "201",
    cancelledOn: "2026-10-01",
    daysSince: 3,
  };

  it("DashboardPage_NoRefundToSend_ShowsNoSuchList", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByRole("region", { name: "رو به پایان، بدون تمدید" });
    expect(screen.queryByText("پول برگشتی پرداخت آنلاین")).not.toBeInTheDocument();
  });

  it("DashboardPage_RefundToSend_IsRecordedOnceTheOwnerConfirmsTheTransfer", async () => {
    let waiting = [refund];
    const api = mockApi({
      ...dashboard,
      "GET /api/reports/needs-attention": () =>
        json(200, { ...needsAttention, refundsToSend: waiting }),
      [`POST /api/online-refunds/${refund.onlineRefundId}/sent`]: () => {
        waiting = [];
        return new Response(null, { status: 204 });
      },
    });
    renderApp("/dashboard", { session: session() });

    const list = await screen.findByRole("region", { name: "پول برگشتی پرداخت آنلاین" });
    expect(list).toHaveTextContent("۱ مورد");
    expect(list).toHaveTextContent("۰۹۱۲ ۱۲۳ ۴۵۶۷");
    expect(list).toHaveTextContent("۱٬۴۴۰٬۰۰۰ تومان");
    expect(list).toHaveTextContent("کارت ۵۰۲۲۲۹******۵۹۹۵ · پلن، ۳ روز از لغو گذشته");
    expect(list).toHaveTextContent("پیگیری پرداخت ۲۰۱");

    fireEvent.click(within(list).getByRole("button", { name: "ثبت واریز به علی محمدی" }));
    fireEvent.click(within(list).getByRole("button", { name: "ثبت واریز" }));
    expect(await within(list).findByText("شماره پیگیری واریز را وارد کنید.")).toBeInTheDocument();

    fireEvent.change(within(list).getByLabelText("شماره پیگیری واریز"), {
      target: { value: " ۱۴۰۵۰۷ " },
    });
    fireEvent.click(within(list).getByRole("button", { name: "ثبت واریز" }));

    // Recorded once and never changed, so the Owner is asked first (approved with 17.4's plan).
    const dialog = await screen.findByRole("dialog", { name: "آیا پول را واریز کردید؟" });
    expect(dialog).toHaveTextContent("۱٬۴۴۰٬۰۰۰ تومان به کارت علی محمدی با شماره پیگیری ۱۴۰۵۰۷");
    const path = `/api/online-refunds/${refund.onlineRefundId}/sent`;
    expect(api.requestsTo("POST", path)).toHaveLength(0);
    fireEvent.click(within(dialog).getByRole("button", { name: "بله، واریز کردم" }));

    expect(
      await screen.findByText("واریز ۱٬۴۴۰٬۰۰۰ تومان به کارت علی محمدی ثبت شد."),
    ).toBeInTheDocument();
    const sent = api.requestsTo("POST", path);
    expect(sent).toHaveLength(1);
    expect(await sent[0]!.json()).toEqual({ trackingNumber: "140507" });
    // Off the list, which stays only to say so until the page is opened again.
    await waitFor(() => expect(list).toHaveTextContent("۰ مورد"));
    expect(within(list).queryByRole("button")).not.toBeInTheDocument();
  });

  it("DashboardPage_RefundAlreadyRecorded_SaysSoInTheForm", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/needs-attention": () =>
        json(200, {
          ...needsAttention,
          refundsToSend: [{ ...refund, source: "CafeOrder", daysSince: 0, cardNumber: null }],
        }),
      [`POST /api/online-refunds/${refund.onlineRefundId}/sent`]: () =>
        json(422, { code: "OnlinePayments.RefundAlreadySent" }),
    });
    renderApp("/dashboard", { session: session() });

    const list = await screen.findByRole("region", { name: "پول برگشتی پرداخت آنلاین" });
    expect(list).toHaveTextContent("شمارهٔ کارت نامعلوم · بوفه، امروز لغو شد");
    fireEvent.click(within(list).getByRole("button", { name: "ثبت واریز به علی محمدی" }));
    fireEvent.change(within(list).getByLabelText("شماره پیگیری واریز"), {
      target: { value: "99" },
    });
    fireEvent.click(within(list).getByRole("button", { name: "ثبت واریز" }));
    fireEvent.click(await screen.findByRole("button", { name: "بله، واریز کردم" }));

    expect(await within(list).findByText(/قبلاً ثبت شده است/)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("DashboardPage_NoPayablesDue_SaysTheListIsEmpty", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    expect(await screen.findByRole("region", { name: "چک و قسط نزدیک سررسید" })).toHaveTextContent(
      "چک یا قسطی در این فهرست نیست.",
    );
  });

  it("DashboardPage_Loaded_ShowsMoneyByStaffMemberAndTheWeekdayHourTable", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    const staffTable = (await screen.findByText("دریافتی به تفکیک کارمند")).closest(
      "[data-slot=card]",
    ) as HTMLElement;
    const row = within(staffTable).getByText("سارا رضایی").closest("tr") as HTMLElement;
    expect(row).toHaveTextContent("۱۳٬۰۰۰٬۰۰۰ تومان");
    expect(row).toHaveTextContent("۱٬۰۰۰٬۰۰۰ تومان");

    // Sunday 18:00 is the only busy hour, so it is the only column.
    expect(screen.getByTitle("یکشنبه، ساعت ۱۸: ۴۰ ورود")).toHaveTextContent("۴۰");
    expect(screen.getByTitle("شنبه، ساعت ۱۸: ۰ ورود")).toHaveTextContent("");
  });

  it("DashboardPage_RevenueBySource_ListsTheCafeAboveTheShopAndCountsPlansAndSingleVisitsSold", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    const chart = (await screen.findByText("درآمد به تفکیک منبع")).closest(
      "[data-slot=card]",
    ) as HTMLElement;
    const rows = within(chart).getAllByRole("listitem");

    // The cafe above فروشگاه (asked by the developer, 1405/07/13).
    expect(rows.map((row) => row.firstElementChild?.textContent)).toEqual([
      "پلن",
      "تک‌جلسه‌ای",
      "هوازی",
      "بوفه",
      "فروشگاه",
      "آنالیز",
      "متفرقه",
    ]);

    // How many were sold in the range, on the plan and single-visit bars only.
    expect(rows[0]).toHaveTextContent("۱۲ پلن فروخته شد");
    expect(rows[0]).toHaveTextContent("۹٬۰۰۰٬۰۰۰ تومان");
    expect(rows[1]).toHaveTextContent("۴ تک‌جلسه فروخته شد");
    expect(rows[3]).not.toHaveTextContent("فروخته شد");
  });

  it("DashboardPage_WalletsCharged_AreABarOfTheirOwnUnderTheOthers", async () => {
    // Zero in the test above, where the chart is what it was before there was a wallet (§18).
    const charged = { received: 2500000, refunded: 500000, net: 2000000 };
    mockApi({
      ...dashboard,
      "GET /api/reports/financial": () =>
        json(200, {
          ...financialReport,
          current: {
            ...financialReport.current,
            bySource: financialReport.current.bySource.map((row) =>
              row.source === "WalletCharge" ? { ...row, money: charged } : row,
            ),
          },
        }),
    });
    renderApp("/dashboard", { session: session() });

    const chart = (await screen.findByText("درآمد به تفکیک منبع")).closest(
      "[data-slot=card]",
    ) as HTMLElement;
    const rows = within(chart).getAllByRole("listitem");

    expect(rows).toHaveLength(8);
    expect(rows[7]).toHaveTextContent("شارژ کیف پول");
    expect(rows[7]).toHaveTextContent("۲٬۰۰۰٬۰۰۰ تومان");
  });

  it("DashboardPage_WalletNeverUsed_SaysAndAsksNothingOfIt", async () => {
    // §18: until a wallet is used the dashboard is exactly what it was before there was one.
    const api = mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    await screen.findByText("دریافتی بوفه");
    await screen.findByText("کل مطالبات");
    expect(screen.queryByText(/کیف پول/)).not.toBeInTheDocument();
    expect(api.requestsTo("GET", "/api/reports/wallets")).toHaveLength(0);
  });

  it("DashboardPage_WalletInUse_ShowsWhatTheMembersWalletsHold", async () => {
    mockApi({
      ...dashboard,
      "GET /api/wallet-settings": () => json(200, walletOn),
      "GET /api/reports/wallets": () => json(200, { total: 3250000 }),
    });
    renderApp("/dashboard", { session: session() });

    expect(await screen.findByText("موجودی کیف پول اعضا")).toBeInTheDocument();
    expect(card("موجودی کیف پول اعضا")).toHaveTextContent("۳٬۲۵۰٬۰۰۰ تومان");
    // Beside what the gym is owed, which stays.
    expect(screen.getByText("کل مطالبات")).toBeInTheDocument();
  });

  it("DashboardPage_CafePaidFromWallets_SaysHowMuchApartFromWhatCameIn", async () => {
    mockApi({
      ...dashboard,
      "GET /api/reports/financial": () =>
        json(200, {
          ...financialReport,
          current: {
            ...financialReport.current,
            bySource: financialReport.current.bySource.map((row) =>
              row.source === "Cafe" ? { ...row, fromWallet: 180000 } : row,
            ),
          },
        }),
    });
    renderApp("/dashboard", { session: session() });

    await screen.findByText("دریافتی بوفه");
    expect(card("دریافتی بوفه")).toHaveTextContent("۱٬۲۰۰٬۰۰۰ تومان");
    expect(card("دریافتی بوفه")).toHaveTextContent("از کیف پول: ۱۸۰٬۰۰۰ تومان، جدا از این مبلغ");
    expect(card("دریافتی هوازی")).not.toHaveTextContent("کیف پول");
  });

  it("DashboardPage_NewMembers_SayTheyAreCountedOnTheirFirstPaidPlansSale", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    // A free plan makes nobody a new member (§12, 6.5.39): their first paid plan does.
    expect(
      await screen.findByText("عضوهایی که اولین پلن پولی‌شان در این بازه فروخته شده"),
    ).toBeInTheDocument();
    expect(
      screen.getByText("عضوهایی که اولین پلن پولی‌شان در این ماه فروخته شده"),
    ).toBeInTheDocument();
  });

  it("DashboardPage_OwnerMenu_LinksToTheDashboard", async () => {
    mockApi(dashboard);
    renderApp("/dashboard", { session: session() });

    expect(await screen.findByRole("link", { name: /داشبورد/ })).toHaveAttribute(
      "href",
      "/dashboard",
    );
  });
});
