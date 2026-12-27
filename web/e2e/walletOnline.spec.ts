import { expect, test, type Page } from "@playwright/test";

import {
  ensurePrices,
  openWallets,
  ownerPassword,
  seedDiscountCode,
  seedMember,
  seedMemberWithWallet,
} from "./seed";
import { owner, publicURL, queryValue, signInCode, siteURL } from "./stack";

/**
 * A member charges their own wallet at the gateway (BUSINESS_RULES.md §18 *Charging it*, roadmap 18.6),
 * on a phone against the production stack with the pretend bank: paid and returned from twice, cancelled,
 * and charged with what a plan is missing to buy that plan. Then the Owner gives such a wallet's money
 * back. A discount code typed before leaving for the bank is there on the way back (17.8). Named to run after `wallet.spec.ts` and `walletInApp.spec.ts`, which know nothing of it.
 *
 * `WALLET_SCREENSHOTS` set to a folder also saves the screens there, light and dark.
 */

test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

const charger = {
  fullName: "نرگس کیف‌پولی",
  phoneNumber: "09181113333",
  stored: "+989181113333",
  birthDate: "1992-03-04",
};

const leaver = {
  fullName: "کامران کیف‌پولی",
  phoneNumber: "09181113344",
  stored: "+989181113344",
  birthDate: "1987-10-11",
};

const withCode = {
  fullName: "پریسا کیف‌پولی",
  phoneNumber: "09181113355",
  stored: "+989181113355",
  birthDate: "1995-05-06",
};

test.beforeAll(async ({ request }) => {
  // `siteBuying.spec.ts` ends by using up a minute's returns from the bank, which these tests need.
  test.setTimeout(90_000);
  await expect
    .poll(
      async () => (await request.get(`${publicURL}/pay/return`, { maxRedirects: 0 })).status(),
      { intervals: [2_000], timeout: 70_000 },
    )
    .toBe(302);

  await ensurePrices(request);
  await openWallets(request, { online: true });
  await seedMemberWithWallet(request, charger, 500_000);
  await seedMember(request, leaver);
  await seedMemberWithWallet(request, withCode, 500_000);
  await seedDiscountCode(request, "KIF20");
});

const screenshots = process.env.WALLET_SCREENSHOTS;

async function shot(page: Page, name: string) {
  if (screenshots === undefined) {
    return;
  }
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

async function signIn(page: Page, member: typeof charger) {
  await page.goto(siteURL);
  await page.getByLabel("شماره موبایل").fill(member.phoneNumber);
  await page.getByRole("button", { name: "دریافت کد" }).click();
  await expect(page.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await page.getByLabel("کد پنج‌رقمی").fill(signInCode(member.stored));
  await expect(page.getByRole("heading", { name: `سلام ${member.fullName}` })).toBeVisible();
}

/** «online charges with no receiver | their sum | plans» of one member, from the database. */
function written(storedPhone: string): string {
  return queryValue(`
    select
      (select count(*) || '|' || coalesce(sum(p.amount), 0)::bigint from payments p
        where p.wallet_member_id = m.id and p.method = 'Online' and p.kind = 'Payment'
          and p.received_by_user_id is null) || '|' ||
      (select count(*) from subscriptions s where s.member_id = m.id)
    from members m where m.phone_number = '${storedPhone}'`);
}

/** The widest the page is drawn, the panel's own scrolling part included. */
const width = async (page: Page) =>
  Number(
    await page.evaluate(
      "Math.max(document.documentElement.scrollWidth, document.querySelector('main')?.parentElement?.scrollWidth ?? 0)",
    ),
  );

async function charge(page: Page, amount: string, label: RegExp) {
  const form = page.getByRole("form", { name: "شارژ آنلاین" });
  await form.getByLabel("مبلغ شارژ (تومان)").fill(amount);
  await form.getByRole("button", { name: label }).click();
  await expect(page.getByRole("heading", { name: "بانک آزمایشی" })).toBeVisible();
}

test("WalletOnline_ChargedReturnedTwiceAndCancelled_ThenBuysThePlanItWasShortOf", async ({
  page,
}) => {
  await signIn(page, charger);
  await page.getByRole("link", { name: /کیف پول من/ }).click();
  const balance = page.getByLabel("موجودی کیف پول");
  await expect(balance).toHaveText("۵۰۰٬۰۰۰ تومان");
  await page.getByLabel("مبلغ شارژ (تومان)").fill("300000");
  await expect(page.getByText("سیصد هزار تومان")).toBeVisible();
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "1-wallet");

  // Nothing is on the wallet until the bank has confirmed it.
  await charge(page, "300000", /^پرداخت ۳۰۰٬۰۰۰ تومان$/);
  expect(written(charger.stored)).toBe("0|0|0");
  const returned = page.waitForRequest((request) =>
    request.url().startsWith(`${publicURL}/pay/return?`),
  );
  await page.getByRole("link", { name: "پرداخت" }).click();
  const returnAddress = (await returned).url();
  await expect(page.getByRole("heading", { name: "کیف پولتان شارژ شد" })).toBeVisible();
  expect(page.url()).toMatch(new RegExp(`^${siteURL}/purchases/[0-9a-f-]{36}\\?charge=1$`));
  await expect(page.getByText("۸۰۰٬۰۰۰ تومان")).toBeVisible();
  expect(written(charger.stored)).toBe("1|300000|0");
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "2-charged");

  // The bank's return opened again: the same page, one charge.
  await page.goto(returnAddress);
  await expect(page.getByRole("heading", { name: "کیف پولتان شارژ شد" })).toBeVisible();
  expect(written(charger.stored)).toBe("1|300000|0");

  await page.getByRole("link", { name: "کیف پول من" }).click();
  await expect(page.getByRole("list", { name: "گردش کیف پول" })).toContainText("شارژ آنلاین");
  await charge(page, "300000", /^پرداخت/);
  await page.getByRole("link", { name: "انصراف" }).click();
  await expect(page.getByRole("heading", { name: "پرداخت انجام نشد" })).toBeVisible();
  expect(written(charger.stored)).toBe("1|300000|0");
  await shot(page, "3-cancelled");
  await page.getByRole("link", { name: "شارژ دوباره" }).click();
  await expect(balance).toHaveText("۸۰۰٬۰۰۰ تومان");

  // A plan of 16 sessions (1,440,000) needs 640,000 more: charged, and back to the same plan.
  await page.goto(`${siteURL}/buy`);
  await page.getByRole("button", { name: "۱۶ جلسه" }).click();
  await expect(page.getByText(/برای این پلن ۶۴۰٬۰۰۰ تومان کم دارد/)).toBeVisible();
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "4-short");
  await page.getByRole("button", { name: "شارژ کیف پول با ۶۴۰٬۰۰۰ تومان" }).click();
  await page.getByRole("link", { name: "پرداخت" }).click();
  await expect(page.getByRole("heading", { name: "کیف پولتان شارژ شد" })).toBeVisible();
  await shot(page, "5-charged-for-plan");
  await page.getByRole("link", { name: "ادامهٔ خرید پلن ۱۶ جلسه" }).click();
  await page.getByRole("button", { name: "پرداخت ۱٬۴۴۰٬۰۰۰ تومان از کیف پول" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "بله، بخر" }).click();
  await expect(page.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();
  await expect(page.getByText("۱۶ جلسه - ۴۵ روزه")).toBeVisible();
  expect(written(charger.stored)).toBe("2|940000|1");
});

test("WalletOnline_ShortEvenWithADiscountCode_ComesBackToTheCodeAndPaysWhatIsLeft", async ({
  page,
}) => {
  await signIn(page, withCode);
  await page.goto(`${siteURL}/buy`);
  await page.getByRole("button", { name: "کد تخفیف دارم" }).click();
  await page.getByLabel("کد تخفیف").fill("kif20");
  await page.getByRole("button", { name: "اعمال" }).click();
  // 1,080,000 less 20% is 864,000, of which the wallet holds 500,000.
  await expect(page.getByText(/برای این پلن ۳۶۴٬۰۰۰ تومان کم دارد/)).toBeVisible();
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "8-short-with-code");
  await page.getByRole("button", { name: "شارژ کیف پول با ۳۶۴٬۰۰۰ تومان" }).click();
  await page.getByRole("link", { name: "پرداخت" }).click();
  await page.getByRole("link", { name: "ادامهٔ خرید پلن ۱۲ جلسه" }).click();

  await expect(page.getByText(/۲۱۶٬۰۰۰ تومان تخفیف/)).toBeVisible();
  await shot(page, "9-back-with-code");
  await page.getByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان از کیف پول" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "بله، بخر" }).click();
  await expect(page.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();
  await expect(page.getByText("۲۱۶٬۰۰۰ تومان")).toBeVisible();
  expect(await width(page)).toBeLessThanOrEqual(390);
  await shot(page, "10-bought-with-code");
  // The three figures on the plan, and the wallet empty again.
  expect(
    queryValue(`
      select s.price::bigint || '|' || s.discount_amount::bigint || '|' || p.amount::bigint
      from subscriptions s
      join members m on m.id = s.member_id
      join payments p on p.subscription_id = s.id
      where m.phone_number = '${withCode.stored}'`),
  ).toBe("864000|216000|864000");
  await page.goto(`${siteURL}/wallet`);
  await expect(page.getByLabel("موجودی کیف پول")).toHaveText("۰ تومان");
});

test("WalletOnline_GivenBack_IsByBankTransferWithItsNumber", async ({ page }) => {
  await signIn(page, leaver);
  await page.getByRole("link", { name: /کیف پول من/ }).click();
  await charge(page, "200000", /^پرداخت/);
  await page.getByRole("link", { name: "پرداخت" }).click();
  await expect(page.getByRole("heading", { name: "کیف پولتان شارژ شد" })).toBeVisible();

  await page.goto("/login");
  await page.getByLabel("نام کاربری").fill(owner.userName);
  await page.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await page.getByRole("button", { name: "ورود" }).click();
  await expect(page).not.toHaveURL(/\/login$/);

  await page.goto("/settings");
  const settings = page.getByRole("region", { name: /^کیف پول/ });
  await expect(settings.getByLabel("عضو خودش هم آنلاین شارژ کند")).toBeChecked();
  expect(await width(page)).toBeLessThanOrEqual(390);
  if (screenshots !== undefined) {
    await settings.screenshot({ path: `${screenshots}/6-settings-light.png` });
  }

  await page.goto("/history?tab=payments&source=Wallet&method=Online");
  await expect(page.getByRole("row").filter({ hasText: leaver.fullName })).toContainText(
    "شارژ آنلاین",
  );

  await page.goto("/members");
  await page.getByRole("link", { name: leaver.fullName }).click();
  await expect(page.getByLabel("موجودی کیف پول")).toHaveText("۲۰۰٬۰۰۰ تومان");
  await page.getByRole("button", { name: "پس دادن موجودی" }).click();
  const giveBack = page.getByRole("form", { name: "پس دادن موجودی" });
  await expect(giveBack.getByLabel("روش پرداخت")).toHaveCount(0);
  await giveBack.getByLabel("دلیل").fill("درخواست عضو");
  await giveBack.getByRole("button", { name: "تأیید پس دادن" }).click();
  await expect(giveBack.getByText("شماره پیگیری انتقال بانکی را وارد کنید.")).toBeVisible();
  expect(await width(page)).toBeLessThanOrEqual(390);
  if (screenshots !== undefined) {
    await giveBack.screenshot({ path: `${screenshots}/7-give-back-light.png` });
  }
  await giveBack.getByLabel("شماره پیگیری انتقال").fill("998877");
  await giveBack.getByRole("button", { name: "تأیید پس دادن" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "بله، پس داده شد" }).click();
  await expect(page.getByLabel("موجودی کیف پول")).toHaveText("۰ تومان");
});
