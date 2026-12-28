import { expect, test, type Locator, type Page } from "@playwright/test";

import { statusOf } from "./hosts";
import { ensurePrices, ownerPassword, seedMember } from "./seed";
import { baseURL, owner, publicURL, queryValue, signInCode, siteURL } from "./stack";

/**
 * A member buys a plan in the app (roadmap 17.3, BUSINESS_RULES.md §17), against the production stack
 * with the pretend bank: out to the bank and back through the gym's public host, paid, cancelled and
 * returned from twice. The way out through the real pay page is walked apart, up to Zarinpal's door.
 * Then the Owner's side (17.4): the plan cancelled in the panel, its money sent back to the card.
 *
 * `BUYING_SCREENSHOTS` set to a folder also saves the panel's and the app's screens of the last part
 * there, light and dark, to look at after a change.
 */

const buyer = {
  fullName: "کاوه رستمی",
  phoneNumber: "09181112244",
  stored: "+989181112244",
  birthDate: "1991-05-20",
};

const canceller = {
  fullName: "مینا شریفی",
  phoneNumber: "09181112255",
  stored: "+989181112255",
  birthDate: "1993-08-11",
};

const closer = {
  fullName: "پیمان نوری",
  phoneNumber: "09181112277",
  stored: "+989181112277",
  birthDate: "1990-04-17",
};

const refunded = {
  fullName: "نگار صادقی",
  phoneNumber: "09181112288",
  stored: "+989181112288",
  birthDate: "1995-02-09",
};

test.beforeAll(async ({ request }) => {
  await ensurePrices(request);
  await seedMember(request, buyer);
  await seedMember(request, canceller);
  await seedMember(request, closer);
  await seedMember(request, refunded);
});

const screenshots = process.env.BUYING_SCREENSHOTS;

/** The screen as it is, or scrolled to one part of it: a phone's screen shows a page piece by piece. */
async function shot(page: Page, name: string, at?: Locator) {
  if (screenshots === undefined) {
    return;
  }
  await at?.scrollIntoViewIfNeeded();
  for (const colorScheme of ["light", "dark"] as const) {
    // The app follows the phone; the panel has a switch of its own, which is this class.
    await page.emulateMedia({ colorScheme });
    await page.evaluate(
      `document.documentElement.classList.toggle("dark", ${colorScheme === "dark"})`,
    );
    await page.screenshot({
      path: `${screenshots}/${name}-${colorScheme}.png`,
      fullPage: true,
      animations: "disabled",
    });
  }
  await page.emulateMedia({ colorScheme: "light" });
  await page.evaluate(`document.documentElement.classList.remove("dark")`);
}

async function signIn(page: Page, member: typeof buyer) {
  await page.getByLabel("شماره موبایل").fill(member.phoneNumber);
  await page.getByRole("button", { name: "دریافت کد" }).click();
  await expect(page.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await page.getByLabel("کد پنج‌رقمی").fill(signInCode(member.stored));
}

/** «plans | payments by the gateway with no receiver | their sum» of one member, from the database. */
function written(storedPhone: string): string {
  return queryValue(`
    select count(distinct s.id) || '|' || count(p.id) || '|' || coalesce(sum(p.amount), 0)::bigint
    from members m
    left join subscriptions s on s.member_id = m.id
    left join payments p on p.subscription_id = s.id
      and p.method = 'Online' and p.received_by_user_id is null
    where m.phone_number = '${storedPhone}'`);
}

test("Buy_PaidAtTheBank_WritesThePlanOnceHoweverOftenTheyReturn", async ({ page }) => {
  // From the gym's public address, signed out: the way there is remembered through the sign-in.
  await page.goto(publicURL);
  await page.locator("#prices").getByRole("link", { name: "خرید پلن" }).click();
  await signIn(page, buyer);
  await expect(page.getByRole("heading", { name: "خرید پلن" })).toBeVisible();

  await page.getByRole("button", { name: "۱۶ جلسه" }).click();
  await page.getByRole("button", { name: "پرداخت ۱٬۴۴۰٬۰۰۰ تومان" }).click();

  await expect(page.getByRole("heading", { name: "بانک آزمایشی" })).toBeVisible();
  expect(written(buyer.stored)).toBe("0|0|0");
  // The address the bank sends the browser to, on the gym's public host, to open it again later.
  const returned = page.waitForRequest((request) =>
    request.url().startsWith(`${publicURL}/pay/return?`),
  );
  await page.getByRole("link", { name: "پرداخت" }).click();
  const returnAddress = (await returned).url();

  await expect(page.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();
  expect(page.url()).toMatch(new RegExp(`^${siteURL}/purchases/[0-9a-f-]{36}$`));
  await expect(page.getByText("۱۶ جلسه - ۴۵ روزه")).toBeVisible();
  expect(written(buyer.stored)).toBe("1|1|1440000");

  // «Back» and a reload of the bank's return, or the link opened again: the same page, one plan.
  await page.goto(returnAddress);
  await expect(page.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();
  expect(written(buyer.stored)).toBe("1|1|1440000");

  await page.getByRole("link", { name: "صفحهٔ اول" }).click();
  const plan = page.locator("[data-slot='card']", {
    has: page.getByRole("heading", { name: "اشتراک من" }),
  });
  await expect(plan).toContainText("۱۶ جلسه");
  await expect(plan).toContainText("پرداخت‌شده");

  // The next plan (17.6): with only one running nothing is asked, and it waits for the first to end.
  await plan.getByRole("link", { name: "خرید پلن جدید" }).click();
  await page.getByRole("button", { name: "۸ جلسه" }).click();
  await page.getByRole("button", { name: "پرداخت ۷۲۰٬۰۰۰ تومان" }).click();
  await page.getByRole("link", { name: "پرداخت" }).click();
  await expect(page.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();
  expect(written(buyer.stored)).toBe("2|2|2160000");
  await page.getByRole("link", { name: "صفحهٔ اول" }).click();
  await expect(plan.getByRole("list", { name: "پلن‌های در صف" })).toContainText("۸ جلسه - ۳۰ روزه");

  // One more, now that one waits: the page says what they have and asks first.
  await plan.getByRole("link", { name: "خرید پلن جدید" }).click();
  await expect(page.getByText("می‌خواهید پلن بعدی را هم بخرید؟")).toBeVisible();
  await shot(page, "0-app-next-plan");
  await page.getByRole("button", { name: "ادامه" }).click();
  await expect(page.getByRole("button", { name: "پرداخت ۷۲۰٬۰۰۰ تومان" })).toBeEnabled();
});

test("Buy_PaidAndNeverCameBack_FindsThatPlanInsteadOfSellingAnother", async ({ page, request }) => {
  await page.goto(siteURL);
  await signIn(page, closer);
  await page.getByRole("link", { name: "خرید پلن" }).click();
  await page.getByRole("button", { name: /^پرداخت/ }).click();
  await expect(page.getByRole("heading", { name: "بانک آزمایشی" })).toBeVisible();

  // Paid, and the browser never reaches the gym's address again.
  const pay = await page.getByRole("link", { name: "پرداخت" }).getAttribute("href");
  const paid = await request.get(new URL(pay!, page.url()).href, { maxRedirects: 0 });
  expect(paid.status()).toBe(302);
  expect(written(closer.stored)).toBe("0|0|0");

  await page.goto(`${siteURL}/buy`);
  await page.getByRole("button", { name: /^پرداخت/ }).click();

  await expect(page.getByText("پلن آن همین حالا ثبت شد")).toBeVisible();
  expect(written(closer.stored)).toBe("1|1|1080000");
  await page.getByRole("link", { name: "صفحهٔ اول" }).click();
  await expect(page.getByText("۱۲ جلسه - ۴۵ روزه")).toBeVisible();
});

test("Buy_CancelledAtTheBank_LeavesNothingAndCanBeTriedAgain", async ({ page }) => {
  await page.goto(siteURL);
  await signIn(page, canceller);
  await page.getByRole("link", { name: "خرید پلن" }).click();
  await page.getByRole("button", { name: /^پرداخت/ }).click();
  await page.getByRole("link", { name: "انصراف" }).click();

  await expect(page.getByRole("heading", { name: "پرداخت انجام نشد" })).toBeVisible();
  expect(written(canceller.stored)).toBe("0|0|0");

  await page.getByRole("link", { name: "خرید دوباره" }).click();
  await expect(page.getByRole("button", { name: /^پرداخت/ })).toBeEnabled();

  // «Back» at the bank's page asks what became of the payment instead of offering a second one.
  await page.getByRole("button", { name: /^پرداخت/ }).click();
  await expect(page.getByRole("heading", { name: "بانک آزمایشی" })).toBeVisible();
  await page.goBack();
  await expect(page.getByRole("heading", { name: /^(نتیجهٔ خرید|خرید پلن)$/ })).toBeVisible();
  expect(written(canceller.stored)).toBe("0|0|0");
});

test("Cancel_PlanBoughtOnline_MoneyGoesOnTheWalletAndBackByTransferOnly", async ({ browser }) => {
  test.setTimeout(90_000);
  const phone = {
    baseURL,
    ignoreHTTPSErrors: true,
    viewport: { width: 390, height: 844 },
    hasTouch: true,
  };
  const memberContext = await browser.newContext(phone);
  const app = await memberContext.newPage();
  await app.goto(`${siteURL}/buy`);
  await signIn(app, refunded);
  await app.getByRole("button", { name: "۱۶ جلسه" }).click();
  await app.getByRole("button", { name: "پرداخت ۱٬۴۴۰٬۰۰۰ تومان" }).click();
  await app.getByRole("link", { name: "پرداخت" }).click();
  await expect(app.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();

  const ownerContext = await browser.newContext(phone);
  const panel = await ownerContext.newPage();
  await panel.goto("/login");
  await panel.getByLabel("نام کاربری").fill(owner.userName);
  await panel.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await panel.getByRole("button", { name: "ورود" }).click();
  await expect(panel).not.toHaveURL(/\/login$/);

  // Money of the gateway has a line of its own, and the drawer check says how much of it there is.
  await panel.goto("/dashboard");
  await expect(panel.getByText("درگاه", { exact: true }).first()).toBeVisible();
  await shot(panel, "1-dashboard-online", panel.getByText("درگاه", { exact: true }).first());
  await panel.goto("/history?tab=sales");
  await expect(panel.getByText("خرید آنلاین").first()).toBeVisible();
  const onlinePart = panel.getByText(/تومان آن از درگاه است$/);
  await expect(onlinePart).toBeVisible();
  await shot(panel, "2-sales", onlinePart);

  const memberId = queryValue(`select id from members where phone_number = '${refunded.stored}'`);
  await panel.goto(`/members/${memberId}`);
  await panel.getByRole("button", { name: /^لغو اشتراک / }).click();
  await expect(panel.getByText(/به کیف پول عضو می‌رود؛ چیزی به او ندهید/)).toBeVisible();
  // The bank has confirmed it, so there is no "it never came" to tick.
  await expect(panel.getByLabel(/این پول دریافت نشده بود/)).toHaveCount(0);
  await panel.getByLabel("دلیل لغو").fill("پشیمان شد");
  await shot(panel, "3-cancel-form");
  await panel.getByRole("button", { name: "تأیید لغو" }).click();
  await expect(panel.getByText("۱٬۴۴۰٬۰۰۰ تومان به کیف پول عضو رفت.")).toBeVisible();
  await shot(panel, "4-cancelled");

  await app.goto(siteURL);
  await app.getByRole("tab", { name: "پرداخت‌ها" }).click();
  await expect(app.getByText("به کیف پول شما")).toBeVisible();
  await shot(app, "5-app-on-the-wallet");

  // The wallet was never switched on, and still holds it: from there it leaves as the gateway's money
  // does, by bank transfer with its number (§18 *Money back*).
  await expect(panel.getByLabel("موجودی کیف پول")).toHaveText("۱٬۴۴۰٬۰۰۰ تومان");
  await panel.getByRole("button", { name: "پس دادن موجودی" }).click();
  const giveBack = panel.getByRole("form", { name: "پس دادن موجودی" });
  await expect(giveBack.getByLabel("روش پرداخت")).toHaveCount(0);
  await giveBack.getByLabel("دلیل").fill("پشیمان شد");
  await giveBack.getByLabel("شماره پیگیری انتقال").fill("۱۴۰۵۱۰۰۴");
  await shot(panel, "6-give-back", giveBack);
  await giveBack.getByRole("button", { name: "تأیید پس دادن" }).click();
  await panel.getByRole("dialog").getByRole("button", { name: "بله، پس داده شد" }).click();
  await expect(panel.getByText("۱٬۴۴۰٬۰۰۰ تومان به عضو پس داده شد.")).toBeVisible();

  await panel.goto("/history?tab=payments");
  const onWallet = panel.getByText("پرداخت شده بود: درگاه");
  await expect(onWallet).toBeVisible();
  await expect(panel.getByText("رفته به کیف پول")).toBeVisible();
  await shot(panel, "7-payments", onWallet);
  await shot(panel, "8-payments-totals", panel.getByText("رفته به کیف پول"));

  await app.goto(siteURL);
  await app.getByRole("tab", { name: "پرداخت‌ها" }).click();
  await expect(app.getByText("پس دادن موجودی کیف پول")).toBeVisible();
  await shot(app, "9-app-given-back");

  await memberContext.close();
  await ownerContext.close();
});

test("PayPage_FromTheApp_ArrivesAtZarinpalFromTheGymsOwnDomain", async ({ page }) => {
  // Zarinpal refuses a member who arrives from any other domain than the gateway's (ADR 0012), so the
  // referrer is the whole point of the page. Nothing reaches Zarinpal here.
  const authority = "A0000000000000000000000000000wwOGYpd";
  const referrers: (string | undefined)[] = [];
  await page.route("https://payment.zarinpal.com/**", async (route) => {
    referrers.push((await route.request().allHeaders()).referer);
    await route.fulfill({ contentType: "text/html", body: "<h1>bank</h1>" });
  });

  await page.goto(siteURL);
  await page.evaluate(`window.location.assign("${publicURL}/pay/#${authority}")`);

  await expect(page).toHaveURL(`https://payment.zarinpal.com/pg/StartPay/${authority}`);
  expect(referrers).toEqual([`${publicURL}/`]);
  // «Back» at the bank leads to the app, not to the page that would send them to the bank again.
  await page.goBack();
  await expect(page).toHaveURL(new RegExp(`^${siteURL}/`));
});

test("PayPage_WithAnythingElse_LeadsNowhere", async ({ page }) => {
  for (const after of ["", "#//evil.example/", "#F0000000000000000000000000000wwOGYpd"]) {
    await page.goto("about:blank");
    await page.goto(`${publicURL}/pay/${after}`);
    await expect(page.getByRole("heading", { name: "خرید پلن در اپ باشگاه است" })).toBeVisible();
    expect(page.url()).toBe(`${publicURL}/pay/${after}`);
  }
});

test("PublicHost_OfBuying_ReachesTheReturnAlone", async ({ page }) => {
  await page.goto(`${publicURL}/pay/`);

  expect(await statusOf(page, "/api/site/payments/return")).toBe(404);
  expect(await statusOf(page, "/api/site/me/purchases/offer")).toBe(404);
  expect(await statusOf(page, "/api/site/fake-bank/F1")).toBe(404);
  expect(await statusOf(page, "/pay/return/more")).toBe(404);
});

// The last of this file: it uses up the minute's returns of this address.
test("PayReturn_AnErrorOfTheApi_IsTheGymsOwnPage", async ({ page, request }) => {
  const address = `${publicURL}/pay/return?Authority=F1&Status=OK`;
  // Sixty returns a minute are answered; the next one is an error (429) that the API words itself.
  await expect
    .poll(async () => (await request.get(address, { maxRedirects: 0 })).status(), {
      intervals: [1],
      timeout: 30_000,
    })
    .toBe(503);

  const answer = await page.goto(address);

  expect(answer?.status()).toBe(503);
  await expect(page.getByRole("heading", { name: "نتیجهٔ پرداخت را در اپ ببینید" })).toBeVisible();
});
