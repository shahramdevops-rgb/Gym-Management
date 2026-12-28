import { expect, test, type Locator, type Page } from "@playwright/test";

import {
  ownerPassword,
  seedMemberSettledTogether,
  seedMemberWithUnusedPlan,
  seedStaff,
  staff,
} from "./seed";
import { owner, queryValue } from "./stack";

/**
 * Money that was written down and never came (roadmap 18.11, BUSINESS_RULES.md §18 *What is cancelled
 * goes to the wallet first*), against the production stack: Staff are told not to cancel, the Owner undoes
 * a card swipe that had settled two debts, and cancels a plan nobody paid for with nothing put on a wallet.
 *
 * `NEVER_RECEIVED_SCREENSHOTS` set to a folder also saves the screens there, light and dark, on a phone and
 * on a computer.
 */

const settled = {
  fullName: "پیمان شریفی",
  phoneNumber: "09181115511",
  birthDate: "1990-04-11",
};

const mistaken = {
  fullName: "الهام توکلی",
  phoneNumber: "09181115522",
  birthDate: "1993-08-01",
};

const desk = { ...staff, userName: "desk1811", fullName: "میزبان نوبت عصر" };

const screenshots = process.env.NEVER_RECEIVED_SCREENSHOTS;

async function shot(page: Page, name: string, at?: Locator) {
  if (screenshots === undefined) {
    return;
  }
  for (const width of [390, 1366]) {
    // Tall, since the panel scrolls inside its own frame.
    await page.setViewportSize({ width, height: width === 390 ? 1500 : 900 });
    await at?.scrollIntoViewIfNeeded();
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

async function signIn(panel: Page, userName: string, password: string) {
  await panel.goto("/login");
  await panel.getByLabel("نام کاربری").fill(userName);
  await panel.getByLabel("رمز عبور", { exact: true }).fill(password);
  await panel.getByRole("button", { name: "ورود" }).click();
  await expect(panel).not.toHaveURL(/\/login$/);
}

test("NeverReceived_StaffAreToldToAskAndTheOwnerUndoesTheWholeSwipe", async ({
  browser,
  request,
}) => {
  test.setTimeout(120_000);
  const settledId = await seedMemberSettledTogether(request, settled);
  const mistakenId = await seedMemberWithUnusedPlan(request, mistaken);
  await seedStaff(request, desk);

  // The desk may cancel an order, and is told not to when the money never came.
  const deskContext = await browser.newContext();
  const deskPage = await deskContext.newPage();
  await signIn(deskPage, desk.userName, desk.password);
  await deskPage.goto("/cafe/orders");
  await deskPage
    .getByRole("row")
    .filter({ hasText: settled.fullName })
    .getByRole("button", { name: /^لغو سفارش/ })
    .click();
  await expect(
    deskPage.getByText("اگر این پول را از این عضو نگرفته‌اید، لغو نکنید و به مدیر بگویید."),
  ).toBeVisible();
  await expect(deskPage.getByLabel(/این پول دریافت نشده بود/)).toHaveCount(0);
  await shot(deskPage, "1-staff-cancel", deskPage.getByLabel("دلیل لغو"));
  await deskContext.close();

  const ownerContext = await browser.newContext();
  const panel = await ownerContext.newPage();
  await signIn(panel, owner.userName, ownerPassword);

  // One of the two rows is enough: the card was swiped once.
  await panel.goto(`/history?tab=payments&member=${settledId}`);
  await panel.getByRole("button", { name: "این پول دریافت نشده بود" }).first().click();
  const undo = panel.getByRole("dialog");
  await expect(undo.getByText("۱٬۲۲۰٬۰۰۰ تومان")).toBeVisible();
  await expect(
    undo.getByRole("list", { name: "دوباره بدهی می‌شود" }).getByRole("listitem"),
  ).toHaveCount(2);
  await undo.getByLabel("دلیل").fill("کارت‌خوان رد کرده بود");
  await shot(panel, "2-undo-swipe");
  await undo.getByRole("button", { name: "بله، دریافت نشده بود" }).click();
  await expect(undo).toBeHidden();
  await expect(panel.getByText("دریافت نشده بود", { exact: true }).first()).toBeVisible();
  await expect(panel.getByRole("button", { name: "این پول دریافت نشده بود" })).toHaveCount(0);
  await shot(panel, "3-payments");
  await panel.goto(`/members/${settledId}`);
  await expect(panel.getByText("۱٬۲۲۰٬۰۰۰ تومان").first()).toBeVisible();
  await shot(panel, "4-owes-again");

  // The plan itself was a mistake: cancelled, with its 500,000 taken out of today and on no wallet.
  await panel.goto(`/members/${mistakenId}`);
  await panel.getByRole("button", { name: /^لغو اشتراک / }).click();
  await expect(panel.getByText(/به کیف پول عضو می‌رود؛ چیزی به او ندهید/)).toBeVisible();
  await shot(panel, "5-owner-cancel", panel.getByLabel("دلیل لغو"));
  await panel.getByLabel(/این پول دریافت نشده بود/).check();
  await expect(panel.getByText(/از «دریافتی» امروز کم می‌شود و به کیف پول نمی‌رود/)).toBeVisible();
  await panel.getByLabel("دلیل لغو").fill("به اشتباه برای این عضو ثبت شد");
  await shot(panel, "6-owner-cancel-ticked", panel.getByLabel("دلیل لغو"));
  await panel.getByRole("button", { name: "تأیید لغو" }).click();
  await expect(panel.getByRole("button", { name: "تأیید لغو" })).toHaveCount(0);
  await shot(panel, "7-cancelled");
  expect(
    queryValue(`
      select count(*) filter (where undoes_payment_id is not null) || '|' ||
             count(*) filter (where wallet_member_id = '${mistakenId}')
      from payments
      where subscription_id in (select id from subscriptions where member_id = '${mistakenId}')
         or wallet_member_id = '${mistakenId}'`),
  ).toBe("1|0");

  await ownerContext.close();
});
