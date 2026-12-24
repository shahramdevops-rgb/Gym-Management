import { expect, test, type Page } from "@playwright/test";

import { statusOf } from "./hosts";
import { ensurePrices, seedMember } from "./seed";
import { publicURL, queryValue, signInCode, siteURL } from "./stack";

/**
 * A member buys a plan in the app (roadmap 17.3, BUSINESS_RULES.md §17), against the production stack
 * with the pretend bank: out to the bank and back through the gym's public host, paid, cancelled and
 * returned from twice. The way out through the real pay page is walked apart, up to Zarinpal's door.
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

test.beforeAll(async ({ request }) => {
  await ensurePrices(request);
  await seedMember(request, buyer);
  await seedMember(request, canceller);
  await seedMember(request, closer);
});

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
  await page.goto(`${publicURL}/app/buy`);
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
  await expect(plan.getByRole("link", { name: "تمدید" })).toBeVisible();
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
