import { expect, test, type Page } from "@playwright/test";

import { ensurePrices, ownerPassword, seedMember } from "./seed";
import { owner, publicURL, queryValue, signInCode } from "./stack";

/**
 * A discount code from the Owner to the bank (roadmap 17.8, BUSINESS_RULES.md §3 *Discount codes*), against
 * the production stack: made in the panel, typed by a member in the app, paid at the pretend bank for
 * what is left, refused the second time, and counted beside the code.
 *
 * `DISCOUNT_SCREENSHOTS` set to a folder also saves the screens there, light and dark, on a phone and on
 * a computer.
 */

const buyer = {
  fullName: "سینا مرادی",
  phoneNumber: "09181112299",
  stored: "+989181112299",
  birthDate: "1992-03-14",
};

/** Comes to the desk without a plan and buys one there. */
const walkIn = {
  fullName: "نسرین فرهادی",
  phoneNumber: "09181112300",
  stored: "+989181112300",
  birthDate: "1989-09-02",
};

const screenshots = process.env.DISCOUNT_SCREENSHOTS;

async function shot(page: Page, name: string) {
  if (screenshots === undefined) {
    return;
  }
  for (const width of [390, 1366]) {
    // Tall, since the panel scrolls inside its own frame.
    await page.setViewportSize({ width, height: width === 390 ? 1500 : 900 });
    for (const colorScheme of ["light", "dark"] as const) {
      await page.emulateMedia({ colorScheme });
      await page.evaluate(
        `document.documentElement.classList.toggle("dark", ${colorScheme === "dark"})`,
      );
      expect(
        await page.evaluate("document.documentElement.scrollWidth <= window.innerWidth"),
        `${name} at ${width}`,
      ).toBe(true);
      await page.screenshot({
        path: `${screenshots}/${name}-${width}-${colorScheme}.png`,
        animations: "disabled",
      });
    }
  }
  await page.emulateMedia({ colorScheme: "light" });
  await page.evaluate(`document.documentElement.classList.remove("dark")`);
}

test.beforeAll(async ({ request }) => {
  await ensurePrices(request);
  await seedMember(request, buyer);
  await seedMember(request, walkIn);
});

test("DiscountCode_MadeInThePanel_IsPaidWithOnceInTheApp", async ({ browser }) => {
  const panelContext = await browser.newContext();
  const panel = await panelContext.newPage();
  await panel.goto("/login");
  await panel.getByLabel("نام کاربری").fill(owner.userName);
  await panel.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await panel.getByRole("button", { name: "ورود" }).click();
  await expect(panel).not.toHaveURL(/\/login$/);

  await panel.goto("/discount-codes");
  await panel.getByRole("button", { name: "کد جدید" }).click();
  await panel.getByLabel("کد", { exact: true }).fill("yalda1405");
  await panel.getByLabel("چند درصد؟").fill("20");
  await panel.getByLabel("چند نفر؟ (اختیاری)").fill("10");
  const lastDay = panel.getByRole("group", { name: "آخرین روز" });
  // The last year of the list, so the day is ahead whenever this runs.
  await lastDay.getByRole("combobox", { name: "سال" }).click();
  await lastDay.getByRole("option").first().click();
  for (const box of ["ماه", "روز"]) {
    await lastDay.getByRole("combobox", { name: box }).click();
    await lastDay.getByRole("option").last().click();
  }
  await shot(panel, "1-panel-form");
  await panel.getByRole("button", { name: "ساختن کد" }).click();
  await expect(panel.getByRole("status")).toContainText("کد YALDA1405 ساخته شد");

  const appContext = await browser.newContext({ viewport: { width: 390, height: 844 } });
  const app = await appContext.newPage();
  await app.goto(`${publicURL}/app/buy`);
  await app.getByLabel("شماره موبایل").fill(buyer.phoneNumber);
  await app.getByRole("button", { name: "دریافت کد" }).click();
  await expect(app.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await app.getByLabel("کد پنج‌رقمی").fill(signInCode(buyer.stored));
  await expect(app.getByRole("button", { name: "پرداخت ۱٬۰۸۰٬۰۰۰ تومان" })).toBeEnabled();

  await app.getByRole("button", { name: "کد تخفیف دارم" }).click();
  await app.getByLabel("کد تخفیف").fill("YALDA");
  await app.getByRole("button", { name: "اعمال" }).click();
  await expect(app.getByText(/چنین کد تخفیفی نیست/)).toBeVisible();
  await shot(app, "2-app-wrong-code");
  await app.getByLabel("کد تخفیف").fill("yalda1405");
  await app.getByRole("button", { name: "اعمال" }).click();
  await expect(app.getByText(/۲۱۶٬۰۰۰ تومان تخفیف/)).toBeVisible();
  await shot(app, "3-app-with-code");
  await app.getByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان" }).click();

  await expect(app.getByRole("heading", { name: "بانک آزمایشی" })).toBeVisible();
  await app.getByRole("link", { name: "پرداخت" }).click();
  await expect(app.getByRole("heading", { name: "پلن شما ثبت شد" })).toBeVisible();
  await expect(app.getByText("۸۶۴٬۰۰۰ تومان")).toBeVisible();
  await shot(app, "4-app-bought");
  // The three figures on the plan, and only what was paid as money.
  expect(
    queryValue(`
      select s.price::bigint || '|' || s.discount_amount::bigint || '|' || p.amount::bigint
      from subscriptions s
      join members m on m.id = s.member_id
      join payments p on p.subscription_id = s.id
      where m.phone_number = '${buyer.stored}'`),
  ).toBe("864000|216000|864000");

  // The next plan: one member uses a code once.
  await app.goto(`${publicURL}/app/buy`);
  await app.getByRole("button", { name: "کد تخفیف دارم" }).click();
  await app.getByLabel("کد تخفیف").fill("YALDA1405");
  await app.getByRole("button", { name: "اعمال" }).click();
  await expect(app.getByText(/قبلاً استفاده شده است/)).toBeVisible();
  await expect(app.getByRole("button", { name: /^پرداخت/ })).toBeDisabled();

  await panel.reload();
  const row = panel.getByRole("row", { name: /YALDA1405/ });
  await expect(row).toContainText("۱ از ۱۰");
  await expect(row).toContainText("۲۱۶٬۰۰۰ تومان");
  await shot(panel, "5-panel-list");

  const memberId = queryValue(`select id from members where phone_number = '${buyer.stored}'`);
  await panel.goto(`/members/${memberId}`);
  await expect(panel.getByText("(۲۱۶٬۰۰۰ تومان تخفیف)")).toBeVisible();
  await panel.getByRole("button", { name: "فروش اشتراک" }).click();
  await panel.getByLabel("تعداد جلسات").fill("16");
  await panel.getByLabel("کد تخفیف (اختیاری)").fill("YALDA1405");
  await panel.getByRole("button", { name: "اعمال" }).click();
  await expect(panel.getByText(/قبلاً استفاده شده است/)).toBeVisible();
  await expect(panel.getByRole("button", { name: "تأیید فروش" })).toBeDisabled();
  await shot(panel, "6-panel-sale");

  // Sold without it, the 16 sessions wait in the line: they, not the 12 on the card, are what renewing sells.
  await panel.getByLabel("کد تخفیف (اختیاری)").fill("");
  await panel.getByRole("button", { name: "تأیید فروش" }).click();
  await expect(panel.getByRole("status")).toContainText("اشتراک");
  await panel.getByRole("button", { name: "تمدید" }).click();
  await expect(panel.getByText(/همان پلن «۱۶ جلسه/)).toBeVisible();
  await expect(panel.getByText("۱٬۴۴۰٬۰۰۰ تومان", { exact: true }).first()).toBeVisible();
  await shot(panel, "6b-panel-renew");

  await panel.goto("/history?tab=sales");
  await expect(panel.getByText(/۲۱۶٬۰۰۰ تومان تخفیف با کد/)).toBeVisible();
  await shot(panel, "7-panel-sales");

  // At the locker, where the same press sells the plan and lets the member in.
  await panel.goto("/");
  await panel.getByRole("button", { name: /^کمد ۲۰، آزاد/ }).click();
  const checkIn = panel.getByRole("dialog");
  await checkIn.getByRole("searchbox", { name: "نام یا شماره موبایل" }).fill("نسرین");
  await checkIn.getByRole("button", { name: new RegExp(walkIn.fullName) }).click();
  await checkIn.getByRole("button", { name: "بله، ورود ثبت شود" }).click();
  await checkIn.getByRole("button", { name: "فروش اشتراک" }).click();
  await checkIn.getByLabel("تعداد جلسات").fill("16");
  await checkIn.getByLabel("کد تخفیف (اختیاری)").fill("yalda1405");
  await checkIn.getByRole("button", { name: "اعمال" }).click();
  await expect(checkIn.getByText("۱٬۱۵۲٬۰۰۰ تومان")).toBeVisible();
  await shot(panel, "8-panel-locker");
  await checkIn.getByRole("button", { name: "فروش و ثبت ورود" }).click();
  await expect(checkIn.getByText("اشتراک فروخته شد و ورود ثبت شد")).toBeVisible();
  expect(
    queryValue(`
      select s.price::bigint || '|' || s.discount_amount::bigint || '|' || s.used_sessions
      from subscriptions s
      join members m on m.id = s.member_id
      where m.phone_number = '${walkIn.stored}'`),
  ).toBe("1152000|288000|1");

  await appContext.close();
  await panelContext.close();
});
