import { expect, test, type Page } from "@playwright/test";

import { ensurePrices, ownerPassword, seedMember } from "./seed";
import { owner, queryValue, signInCode, siteURL } from "./stack";

/**
 * An announcement from the Owner to the member's home (roadmap 17.9, BUSINESS_RULES.md §19), against the
 * production stack: written in the panel with a discount code, read on the home in the app, kept on
 * «اعلان‌ها» after «دیدم», its code taken to the buying page, counted in the panel, and gone from the app once
 * it is taken back.
 *
 * `ANNOUNCEMENT_SCREENSHOTS` set to a folder also saves the screens there, light and dark, on a phone and on
 * a computer.
 */

const reader = {
  fullName: "بهار نیکنام",
  phoneNumber: "09181112311",
  stored: "+989181112311",
  birthDate: "1994-06-21",
};

const title = "تخفیف شب یلدا";

const screenshots = process.env.ANNOUNCEMENT_SCREENSHOTS;

async function shot(page: Page, name: string, widths: number[]) {
  if (screenshots === undefined) {
    return;
  }
  for (const width of widths) {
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

/** The last day the date boxes offer, so it is ahead whenever this runs. */
async function chooseLastDay(panel: Page, name: string) {
  const boxes = panel.getByRole("group", { name });
  await boxes.getByRole("combobox", { name: "سال" }).click();
  await boxes.getByRole("option").first().click();
  for (const box of ["ماه", "روز"]) {
    await boxes.getByRole("combobox", { name: box }).click();
    await boxes.getByRole("option").last().click();
  }
}

test.beforeAll(async ({ request }) => {
  await ensurePrices(request);
  await seedMember(request, reader);
});

test("Announcement_WithACode_ReachesTheMemberAndLeavesWhenTakenBack", async ({ browser }) => {
  const panelContext = await browser.newContext();
  const panel = await panelContext.newPage();
  await panel.goto("/login");
  await panel.getByLabel("نام کاربری").fill(owner.userName);
  await panel.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await panel.getByRole("button", { name: "ورود" }).click();
  await expect(panel).not.toHaveURL(/\/login$/);

  await panel.goto("/discount-codes");
  await panel.getByRole("button", { name: "کد جدید" }).click();
  await panel.getByLabel("کد", { exact: true }).fill("NIGHT1405");
  await panel.getByLabel("چند درصد؟").fill("20");
  await chooseLastDay(panel, "آخرین روز");
  await panel.getByRole("button", { name: "ساختن کد" }).click();
  await expect(panel.getByRole("status")).toContainText("کد NIGHT1405 ساخته شد");

  await panel.goto("/announcements");
  await panel.getByRole("button", { name: "اعلان جدید" }).click();
  await panel.getByLabel("عنوان").fill(title);
  await panel.getByLabel("متن").fill("یلدایتان مبارک!\nپلن بعدی را ارزان‌تر بخرید.");
  const codes = panel.getByLabel("کد تخفیف (اختیاری)");
  const choice = codes.locator("option", { hasText: "NIGHT1405" });
  await codes.selectOption((await choice.getAttribute("value"))!);
  // The code's last day came with it, so there is nothing more to fill in.
  await shot(panel, "1-panel-form", [390, 1366]);
  await panel.getByRole("button", { name: "گذاشتن اعلان" }).click();
  await expect(panel.getByRole("status")).toContainText(`اعلان «${title}» گذاشته شد`);

  const appContext = await browser.newContext({
    viewport: { width: 390, height: 844 },
    permissions: ["clipboard-read", "clipboard-write"],
  });
  const app = await appContext.newPage();
  await app.goto(siteURL);
  await app.getByLabel("شماره موبایل").fill(reader.phoneNumber);
  await app.getByRole("button", { name: "دریافت کد" }).click();
  await expect(app.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await app.getByLabel("کد پنج‌رقمی").fill(signInCode(reader.stored));

  const announcement = app.getByRole("heading", { name: title });
  await expect(announcement).toBeVisible();
  await shot(app, "2-app-home", [390]);
  await app.getByRole("button", { name: `دیدم: ${title}` }).click();
  await expect(announcement).toBeHidden();
  await app.reload();
  await expect(app.getByRole("heading", { name: "اشتراک من" })).toBeVisible();
  await expect(announcement).toBeHidden();
  expect(queryValue("select count(*) from seen_announcements")).toBe("1");

  await app.getByRole("link", { name: "اعلان‌ها" }).click();
  await expect(announcement).toBeVisible();
  await expect(app.getByRole("button", { name: /^دیدم/ })).toBeHidden();
  await app.getByRole("button", { name: "کپی" }).click();
  await expect(app.getByText("کپی شد")).toBeVisible();
  expect(await app.evaluate("navigator.clipboard.readText()")).toBe("NIGHT1405");
  await shot(app, "3-app-page", [390]);

  await app.getByRole("link", { name: "خرید با این کد" }).click();
  await expect(app.getByText(/۲۱۶٬۰۰۰ تومان تخفیف/)).toBeVisible();
  await expect(app.getByRole("button", { name: "پرداخت ۸۶۴٬۰۰۰ تومان" })).toBeEnabled();

  await panel.reload();
  const box = panel.getByRole("listitem").filter({ hasText: title });
  await expect(box).toContainText("۱ نفر دیده‌اند");
  await shot(panel, "4-panel-list", [390, 1366]);
  await box.getByRole("button", { name: `برداشتن اعلان ${title}` }).click();
  await panel.getByRole("button", { name: "بله، برداشته شود" }).click();
  await expect(box).toContainText("برداشته‌شده");

  await app.goto(`${siteURL}/announcements`);
  await expect(app.getByText("فعلاً اعلانی ندارید.")).toBeVisible();

  await appContext.close();
  await panelContext.close();
});
