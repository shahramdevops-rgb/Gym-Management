import { expect, test, type Page } from "@playwright/test";

import { ensurePrices, openWallets, ownerPassword, seedMember, seedMemberWithWallet } from "./seed";
import { owner, queryValue, signInCode, siteURL } from "./stack";

/**
 * «کیف پول من» in the app (BUSINESS_RULES.md §18 *In the app*, roadmap 18.5), on a phone against the
 * production stack: the balance and its movements, a plan bought from it, once however its answer
 * fares, and what the panel says of that plan. Named to run after `wallet.spec.ts`, which starts from
 * a gym whose wallet was never opened.
 */

test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

const holder = {
  fullName: "سیمین کیف‌پولی",
  phoneNumber: "09181113311",
  stored: "+989181113311",
  birthDate: "1994-07-08",
};

const newcomer = {
  fullName: "بهرام کیف‌پولی",
  phoneNumber: "09181113322",
  stored: "+989181113322",
  birthDate: "1989-12-01",
};

test.beforeAll(async ({ request }) => {
  await ensurePrices(request);
  await openWallets(request);
  await seedMemberWithWallet(request, holder, 1_500_000);
  await seedMember(request, newcomer);
});

async function signIn(page: Page, member: typeof holder) {
  await page.goto(siteURL);
  await page.getByLabel("شماره موبایل").fill(member.phoneNumber);
  await page.getByRole("button", { name: "دریافت کد" }).click();
  await expect(page.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await page.getByLabel("کد پنج‌رقمی").fill(signInCode(member.stored));
  await expect(page.getByRole("heading", { name: `سلام ${member.fullName}` })).toBeVisible();
}

/** «plans | what was paid for them from the wallet with no receiver» of one member, from the database. */
function written(storedPhone: string): string {
  return queryValue(`
    select
      (select count(*) from subscriptions s where s.member_id = m.id) || '|' ||
      (select coalesce(sum(p.amount), 0)::bigint from payments p
        join subscriptions s on s.id = p.subscription_id
        where s.member_id = m.id and p.method = 'Wallet' and p.received_by_user_id is null)
    from members m where m.phone_number = '${storedPhone}'`);
}

const width = async (page: Page) =>
  Number(await page.evaluate("document.documentElement.scrollWidth"));

test("WalletInApp_PlanBoughtWhoseAnswerWasLost_IsWrittenOnceAndReadEverywhere", async ({
  page,
}) => {
  await signIn(page, holder);
  const card = page.getByRole("link", { name: /کیف پول من/ });
  await expect(card).toContainText("۱٬۵۰۰٬۰۰۰ تومان");
  expect(await width(page)).toBeLessThanOrEqual(390);

  await page.getByRole("link", { name: "خرید پلن" }).click();
  await page.getByRole("button", { name: "پرداخت ۱٬۰۸۰٬۰۰۰ تومان از کیف پول" }).click();
  const question = page.getByRole("dialog", { name: "از کیف پول کم شود؟" });
  await expect(question).toContainText("۴۲۰٬۰۰۰ تومان در آن می‌ماند");
  expect(written(holder.stored)).toBe("0|0");

  // The gym writes the plan and the answer never reaches the phone, as on a bad connection.
  await page.route(
    "**/api/site/me/purchases/from-wallet",
    async (route) => {
      await route.fetch();
      await route.abort();
    },
    { times: 1 },
  );
  await question.getByRole("button", { name: "بله، بخر" }).click();
  await expect(page.getByRole("heading", { name: "نتیجهٔ خرید به گوشی شما نرسید" })).toBeVisible();
  expect(written(holder.stored)).toBe("1|1080000");

  // Reloaded, it still asks about that purchase and not for the plan after it.
  await page.reload();
  await page.getByRole("button", { name: "دوباره بفرست" }).click();
  await expect(page.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();
  await expect(page.getByText("۴۲۰٬۰۰۰ تومان")).toBeVisible();
  expect(written(holder.stored)).toBe("1|1080000");

  await page.getByRole("link", { name: "صفحهٔ اول" }).click();
  await expect(page.getByText("۱۲ جلسه - ۴۵ روزه")).toBeVisible();
  await expect(card).toContainText("۴۲۰٬۰۰۰ تومان");
  await card.click();
  const movements = page.getByRole("list", { name: "گردش کیف پول" }).getByRole("listitem");
  await expect(movements).toHaveCount(2);
  await expect(movements.first()).toContainText("پرداخت اشتراک ۱۲ جلسه - ۴۵ روزه");
  await expect(movements.first()).toContainText("مانده: ۴۲۰٬۰۰۰ تومان");
  expect(await width(page)).toBeLessThanOrEqual(390);

  // The next plan costs more than what is left: the wallet's button is gone, the bank's is there.
  await page.goto(`${siteURL}/buy`);
  await expect(page.getByText(/برای این پلن ۶۶۰٬۰۰۰ تومان کم دارد/)).toBeVisible();
  await expect(page.getByRole("button", { name: /از کیف پول$/ })).toHaveCount(0);
  await expect(page.getByRole("button", { name: /در درگاه بانکی$/ })).toBeEnabled();

  // In the panel nobody at the desk sold it, and it is not called an online purchase.
  await page.goto("/login");
  await page.getByLabel("نام کاربری").fill(owner.userName);
  await page.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await page.getByRole("button", { name: "ورود" }).click();
  await expect(page).not.toHaveURL(/\/login$/);
  await page.goto("/history?tab=payments&method=Wallet");
  await expect(
    page.getByRole("row").filter({ hasText: holder.fullName }).filter({ hasText: "خرید در اپ" }),
  ).toHaveCount(1);
});

test("WalletInApp_NothingOnIt_IsShownWhileOpenAndSaysWhereToChargeIt", async ({ page }) => {
  await signIn(page, newcomer);

  await page.getByRole("link", { name: /کیف پول من/ }).click();

  await expect(page.getByLabel("موجودی کیف پول")).toHaveText("۰ تومان");
  await expect(page.getByText("برای شارژ به پذیرش باشگاه بیایید.")).toBeVisible();
  await expect(page.getByText("هنوز گردشی ندارد.")).toBeVisible();
});
