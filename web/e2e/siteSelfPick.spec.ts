import { expect, test, type Browser, type Page } from "@playwright/test";

import { seedTrainer } from "./seed";
import { signInCode, siteURL } from "./stack";

/**
 * The student picks their sessions (roadmap 15.6d) on two phones, against the production stack:
 * the trainer lets the student pick two a week, the student picks them from the grid and sends
 * them, and the trainer confirms them in «درخواست‌ها», which saves the student's program.
 * What the unit tests cannot show is the grid built by the API from the trainer's pattern, and the
 * pick saved as the trainer's own program, read the same way on both sides.
 */

const trainer = { fullName: "کاوه رستمی", typed: "09161114455", stored: "+989161114455" };
const member = { fullName: "مهسا نوروزی", typed: "09181114455", stored: "+989181114455" };

/** Next week's days: always after tomorrow, so the time of day the test runs at plays no part. */
const days = ["دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه"];

test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

test.beforeAll(async ({ request }) => {
  await seedTrainer(request, { fullName: trainer.fullName, phoneNumber: trainer.typed });
});

async function shot(page: Page, name: string) {
  const path = test.info().outputPath(`${name}.png`);
  await page.screenshot({ path, fullPage: true });
  await test.info().attach(name, { path, contentType: "image/png" });
}

async function askForCode(page: Page, phone: { typed: string; stored: string }) {
  await page.goto(siteURL);
  await page.getByLabel("شماره موبایل").fill(phone.typed);
  await page.getByRole("button", { name: "دریافت کد" }).click();
  // The code screen first: the code is read from the database only once its request has saved it.
  await expect(page.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await page.getByLabel("کد پنج‌رقمی").fill(signInCode(phone.stored));
}

async function phone(browser: Browser) {
  const context = await browser.newContext({
    ignoreHTTPSErrors: true,
    locale: "fa-IR",
    timezoneId: "Asia/Tehran",
    viewport: { width: 390, height: 844 },
    hasTouch: true,
  });
  return context.newPage();
}

/** The member signs up, asks for the trainer, and the trainer accepts on their own phone (15.4). */
async function linkThem(memberPage: Page, trainerPage: Page) {
  await askForCode(memberPage, member);
  await memberPage.getByLabel("نام و نام خانوادگی").fill(member.fullName);
  await memberPage.getByRole("combobox", { name: "روز" }).click();
  await memberPage.getByRole("option", { name: "۵", exact: true }).click();
  await memberPage.getByRole("combobox", { name: "ماه" }).click();
  await memberPage.getByRole("option", { name: "خرداد", exact: true }).click();
  await memberPage.getByRole("combobox", { name: "سال" }).click();
  await memberPage.getByRole("option", { name: "۱۳۷۵", exact: true }).click();
  await memberPage.getByRole("button", { name: "ثبت‌نام" }).click();
  await memberPage.getByRole("link", { name: "انتخاب مربی" }).click();
  await memberPage
    .getByRole("listitem")
    .filter({ hasText: trainer.fullName })
    .getByRole("button", { name: "انتخاب این مربی" })
    .click();
  await expect(memberPage.getByText(/در انتظار پاسخ است/)).toBeVisible();

  await askForCode(trainerPage, trainer);
  const requests = trainerPage.getByRole("list", { name: "درخواست‌ها" });
  // «پذیرفتن», then the coaching period's 30 days as they are (15.7h).
  await requests.getByRole("button", { name: "پذیرفتن" }).click();
  await requests.getByRole("button", { name: "پذیرفتن" }).click();
  await expect(trainerPage.getByRole("link", { name: "شاگردان من (۱)" })).toBeVisible();
}

/** Two sessions on each of `days`: 13:00 to 14:00, then 14:00 to 15:00, from tomorrow. */
async function buildPattern(page: Page) {
  await page.getByRole("link", { name: "تمام سانس‌های من" }).click();
  await page.getByRole("button", { name: "ساختن الگو" }).click();
  for (const day of days) {
    const region = page.getByRole("region", { name: day });
    await region.getByRole("button", { name: `افزودن سانس به ${day}` }).click();
    await region.getByRole("combobox", { name: "ساعت شروع" }).selectOption("13");
    await region.getByRole("combobox", { name: "ساعت پایان" }).selectOption("14");
    await region.getByRole("button", { name: `افزودن سانس به ${day}` }).click();
  }
  await page.getByRole("button", { name: "ذخیره الگو" }).click();
  await expect(page.getByRole("list", { name: "الگوی هفتگی" })).toBeVisible();
  await page.getByRole("link", { name: "بازگشت" }).click();
}

function card(page: Page, heading: string) {
  return page.locator('[data-slot="card"]', {
    has: page.getByRole("heading", { name: heading }),
  });
}

test("SiteSelfPick_TrainerAllows_StudentPicksAndTrainerConfirms", async ({ page, browser }) => {
  const trainerPage = await phone(browser);
  await linkThem(page, trainerPage);
  await buildPattern(trainerPage);

  // The trainer lets the student pick two sessions a week.
  await trainerPage.getByRole("link", { name: "شاگردان من (۱)" }).click();
  await trainerPage.getByRole("link", { name: `برنامهٔ ثابت ${member.fullName}` }).click();
  const allow = card(trainerPage, "برنامه‌چینی شاگرد");
  await allow.getByRole("button", { name: "اجازه دادن" }).click();
  await allow.getByRole("button", { name: "۲", exact: true }).click();
  await shot(trainerPage, "1-trainer-allows");
  await allow.getByRole("button", { name: "ذخیره" }).click();
  await expect(allow).toContainText("تا ۲ سانس در هفته");

  // The student: the line on the home, then the grid.
  await page.reload();
  await expect(page.getByText("مربی‌تان اجازه داده سانس‌هایتان را خودتان بچینید.")).toBeVisible();
  await shot(page, "2-member-home");
  await page.getByRole("link", { name: "چیدن برنامه" }).click();
  const grid = card(page, "برنامه‌تان را بچینید");
  await expect(grid.getByRole("table")).toBeVisible();
  await shot(page, "3-grid");
  await grid.getByRole("button", { name: "دوشنبه ۱۳:۰۰ تا ۱۴:۰۰" }).click();
  await grid.getByRole("button", { name: "چهارشنبه ۱۴:۰۰ تا ۱۵:۰۰" }).click();
  await expect(grid.getByRole("button", { name: "سه‌شنبه ۱۳:۰۰ تا ۱۴:۰۰" })).toBeDisabled();
  await expect(grid).toContainText("۲ از ۲ سانس در هفته");
  await shot(page, "4-grid-picked");
  await grid.getByRole("button", { name: "ارسال برای مربی" }).click();
  await expect(grid).toContainText("در انتظار تأیید مربی");
  await expect(grid).toContainText("جایتان در این سانس‌ها تا پاسخ مربی نگه داشته می‌شود.");
  await shot(page, "5-waiting");

  // Its places are held while it waits (15.6g): the trainer sees them on the session's date.
  // Next week's: the pattern starts tomorrow, so on a Monday this week has no Monday with a session.
  await trainerPage.goto(new URL("/timetable", trainerPage.url()).toString());
  await trainerPage.getByRole("button", { name: "هفتهٔ بعد" }).click();
  const held = trainerPage.getByRole("button", { name: /^دوشنبه.*۱ در انتظار تأیید/ }).first();
  await expect(held).toContainText("۰ از ۱۰ نفر، ۱ در انتظار تأیید");
  await shot(trainerPage, "5b-trainer-timetable");
  await held.click();
  await expect(
    trainerPage.getByRole("list", { name: "در انتظار تأیید ۱۳:۰۰ تا ۱۴:۰۰" }),
  ).toContainText(member.fullName);
  await shot(trainerPage, "5c-trainer-day");
  await trainerPage.keyboard.press("Escape");

  // The trainer: «درخواست‌ها (۱)» on the home, «تأیید».
  await trainerPage.goto(new URL("/", trainerPage.url()).toString());
  const requests = card(trainerPage, "درخواست‌ها (۱)");
  await expect(requests).toContainText(member.fullName);
  await expect(requests.getByRole("list", { name: "سانس‌های انتخاب‌شده" })).toContainText(
    "دوشنبه ۱۳:۰۰ تا ۱۴:۰۰",
  );
  await shot(trainerPage, "6-trainer-requests");
  await requests.getByRole("button", { name: "تأیید" }).click();
  await expect(requests).toBeHidden();

  // Saved as the student's program, on both sides.
  await trainerPage.getByRole("link", { name: "شاگردان من (۱)" }).click();
  await trainerPage.getByRole("link", { name: `برنامهٔ ثابت ${member.fullName}` }).click();
  const weekly = trainerPage.getByRole("list", { name: "سانس‌های هفتگی" });
  await expect(weekly).toContainText("دوشنبه ۱۳:۰۰ تا ۱۴:۰۰");
  await expect(weekly).toContainText("چهارشنبه ۱۴:۰۰ تا ۱۵:۰۰");
  await shot(trainerPage, "7-trainer-program");

  await page.reload();
  await expect(page.getByRole("list", { name: "سانس‌های هفتگی" })).toContainText(
    "دوشنبه ۱۳:۰۰ تا ۱۴:۰۰",
  );
  await expect(grid.getByRole("button", { name: "دوشنبه ۱۳:۰۰ تا ۱۴:۰۰" })).toHaveAttribute(
    "aria-pressed",
    "true",
  );
  await shot(page, "8-member-program");
});
