import { expect, test, type Locator, type Page } from "@playwright/test";

import { openWallets, ownerPassword, seedMemberWithDebt } from "./seed";
import { owner, publicURL, queryValue, signInCode, siteURL } from "./stack";

/**
 * A member pays what they owe in the app (BUSINESS_RULES.md §17 *Paying a debt*, roadmap 17.7), on a
 * phone against the production stack with the pretend bank: one item from their wallet, the other at the
 * bank, cancelled first, then paid and returned from twice. Then a cafe order paid at the bank is
 * cancelled in the panel, and the Owner sends its money back to the card. Named to run after the other
 * wallet specs, which know nothing of it.
 *
 * `DEBT_SCREENSHOTS` set to a folder also saves the screens there, light and dark.
 */

test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

const debtor = {
  fullName: "بهنام بدهکار",
  phoneNumber: "09181114433",
  stored: "+989181114433",
  birthDate: "1991-02-03",
};

const refunded = {
  fullName: "شیما بدهکار",
  phoneNumber: "09181114444",
  stored: "+989181114444",
  birthDate: "1996-07-08",
};

test.beforeAll(async ({ request }) => {
  // The specs before this one use up a minute's returns from the bank, which these tests need.
  test.setTimeout(90_000);
  await expect
    .poll(
      async () => (await request.get(`${publicURL}/pay/return`, { maxRedirects: 0 })).status(),
      { intervals: [2_000], timeout: 70_000 },
    )
    .toBe(302);

  await openWallets(request, { online: true });
  await seedMemberWithDebt(request, debtor, 200_000);
  await seedMemberWithDebt(request, refunded, null);
});

const screenshots = process.env.DEBT_SCREENSHOTS;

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

/** The widest the page is drawn, the panel's own scrolling part included. */
const width = async (page: Page) =>
  Number(
    await page.evaluate(
      "Math.max(document.documentElement.scrollWidth, document.querySelector('main')?.parentElement?.scrollWidth ?? 0)",
    ),
  );

async function signIn(page: Page, member: typeof debtor) {
  await page.goto(siteURL);
  await page.getByLabel("شماره موبایل").fill(member.phoneNumber);
  await page.getByRole("button", { name: "دریافت کد" }).click();
  await expect(page.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await page.getByLabel("کد پنج‌رقمی").fill(signInCode(member.stored));
  await expect(page.getByRole("heading", { name: `سلام ${member.fullName}` })).toBeVisible();
}

/** «from the wallet | at the gateway» paid for the member's things with nobody receiving it. */
function paidInTheApp(storedPhone: string): string {
  return queryValue(`
    select coalesce(sum(p.amount) filter (where p.method = 'Wallet'), 0)::bigint || '|' ||
      coalesce(sum(p.amount) filter (where p.method = 'Online'), 0)::bigint
    from payments p
    left join subscriptions s on s.id = p.subscription_id
    left join cafe_orders o on o.id = p.cafe_order_id
    join members m on m.id = coalesce(s.member_id, o.member_id)
    where m.phone_number = '${storedPhone}' and p.kind = 'Payment' and p.received_by_user_id is null`);
}

test("PayDebt_OneFromTheWalletAndOneAtTheBank_LeavesNothingOwed", async ({ page }) => {
  await signIn(page, debtor);
  await expect(page.getByText("۷۲۰٬۰۰۰ تومان").first()).toBeVisible();
  const payDebt = page.getByRole("link", { name: "پرداخت بدهی" });
  await expect(payDebt).toBeVisible();
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "1-home", payDebt);
  await payDebt.click();

  // Both ticked: the wallet does not hold them, the bank takes them.
  await expect(page.getByText(/۵۲۰٬۰۰۰ تومان کم دارد/)).toBeVisible();
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "2-both");
  await page.getByLabel(/اشتراک ۱۲ جلسه/).uncheck();
  await shot(page, "3-one");
  await page.getByRole("button", { name: "پرداخت ۱۴۰٬۰۰۰ تومان از کیف پول" }).click();
  const question = page.getByRole("dialog", { name: "از کیف پول کم شود؟" });
  await expect(question).toContainText("۶۰٬۰۰۰ تومان در آن می‌ماند");
  await shot(page, "4-question");
  await question.getByRole("button", { name: "بله، پرداخت کن" }).click();
  await expect(page.getByRole("heading", { name: "بدهی‌تان پرداخت شد" })).toBeVisible();
  await expect(page.getByText("۵۸۰٬۰۰۰ تومان")).toBeVisible();
  await shot(page, "5-from-wallet");
  expect(paidInTheApp(debtor.stored)).toBe("140000|0");

  // The plan's rest at the bank: given up first, and it is owed as before.
  await page.goto(`${siteURL}/debt`);
  await page.getByRole("button", { name: "پرداخت ۵۸۰٬۰۰۰ تومان در درگاه بانکی" }).click();
  await expect(page.getByRole("heading", { name: "بانک آزمایشی" })).toBeVisible();
  await page.getByRole("link", { name: "انصراف" }).click();
  await expect(page.getByText("پرداخت انجام نشد")).toBeVisible();
  await expect(page.getByText(/بدهی‌تان مثل قبل است/)).toBeVisible();
  await shot(page, "6-cancelled");
  expect(paidInTheApp(debtor.stored)).toBe("140000|0");

  await page.getByRole("link", { name: "پرداخت دوباره" }).click();
  await page.getByRole("button", { name: "پرداخت ۵۸۰٬۰۰۰ تومان در درگاه بانکی" }).click();
  const returned = page.waitForRequest((request) =>
    request.url().startsWith(`${publicURL}/pay/return?`),
  );
  await page.getByRole("link", { name: "پرداخت" }).click();
  const returnAddress = (await returned).url();
  await expect(page.getByRole("heading", { name: "بدهی‌تان پرداخت شد" })).toBeVisible();
  expect(page.url()).toMatch(new RegExp(`^${siteURL}/purchases/[0-9a-f-]{36}\\?debt=1$`));
  await expect(page.getByText("بدهی مانده")).toHaveCount(0);
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "7-paid");
  expect(paidInTheApp(debtor.stored)).toBe("140000|580000");

  // The bank's return opened again: the same page, one payment.
  await page.goto(returnAddress);
  await expect(page.getByRole("heading", { name: "بدهی‌تان پرداخت شد" })).toBeVisible();
  expect(paidInTheApp(debtor.stored)).toBe("140000|580000");

  await page.goto(siteURL);
  await expect(page.getByText("بدهی ندارید.")).toBeVisible();
  await expect(payDebt).toHaveCount(0);
});

test("PayDebt_AnOrderPaidAtTheBankAndCancelled_IsSentBackToTheCardByTheOwner", async ({ page }) => {
  await signIn(page, refunded);
  await page.getByRole("link", { name: "پرداخت بدهی" }).click();
  await page.getByRole("button", { name: "پرداخت ۱۴۰٬۰۰۰ تومان در درگاه بانکی" }).click();
  await page.getByRole("link", { name: "پرداخت" }).click();
  await expect(page.getByRole("heading", { name: "بدهی‌تان پرداخت شد" })).toBeVisible();

  await page.goto("/login");
  await page.getByLabel("نام کاربری").fill(owner.userName);
  await page.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await page.getByRole("button", { name: "ورود" }).click();
  await expect(page).not.toHaveURL(/\/login$/);

  await page.goto("/history?tab=payments&method=Online");
  await expect(page.getByRole("row").filter({ hasText: refunded.fullName })).toContainText(
    "پرداخت در اپ",
  );

  const memberId = queryValue(`select id from members where phone_number = '${refunded.stored}'`);
  await page.goto(`/members/${memberId}`);
  await page.getByRole("tab", { name: "خریدهای بوفه" }).click();
  await page.getByRole("button", { name: /^لغو سفارش/ }).click();
  // Handed over at the desk as well, it would be given back twice.
  await expect(page.getByText(/عضو آنلاین پرداخت کرده است؛ آن را به عضو ندهید/)).toBeVisible();
  await page.getByLabel("دلیل لغو").fill("اشتباه ثبت شد");
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "8-cancel-order", page.getByLabel("دلیل لغو"));
  await page.getByRole("button", { name: "تأیید لغو" }).click();
  await expect(page.getByText(/مدیر باید به کارت عضو واریز کند/)).toBeVisible();

  await page.goto("/dashboard");
  const waiting = page
    .getByRole("region", { name: "پول برگشتی پرداخت آنلاین" })
    .getByRole("listitem")
    .filter({ hasText: refunded.fullName });
  await expect(waiting).toContainText("۱۴۰٬۰۰۰ تومان");
  await expect(waiting).toContainText("بوفه، امروز لغو شد");
  await waiting.getByRole("button", { name: `ثبت واریز به ${refunded.fullName}` }).click();
  await waiting.getByLabel("شماره پیگیری واریز").fill("۱۴۰۵۱۰۰۶");
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "9-to-send", waiting);
  await waiting.getByRole("button", { name: "ثبت واریز" }).click();
  await page.getByRole("button", { name: "بله، واریز کردم" }).click();
  await expect(page.getByText(new RegExp(`به کارت ${refunded.fullName} ثبت شد`))).toBeVisible();
  expect(queryValue("select count(*) from online_refunds where tracking_number = '14051006'")).toBe(
    "1",
  );
});
