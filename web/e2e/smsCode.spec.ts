import { expect, test, type Locator, type Page } from "@playwright/test";

import { ensurePrices, ownerPassword, seedDiscountCode, seedMember } from "./seed";
import { owner, queryValue } from "./stack";

/**
 * A discount code told to the members by SMS (roadmap 17.10, BUSINESS_RULES.md §10 *The broadcast*), against
 * the production stack with its fake sender: the switches turned on, the ready text sent from «کدهای
 * تخفیف», and the same form opened by a new announcement's tick.
 *
 * `SMS_CODE_SCREENSHOTS` set to a folder also saves the screens there, light and dark, on a phone and on a
 * computer.
 */

const reader = {
  fullName: "شهاب نوری",
  phoneNumber: "09181116611",
  birthDate: "1994-06-21",
};

const screenshots = process.env.SMS_CODE_SCREENSHOTS;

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

/** The hour at the gym: an SMS goes out between 8:00 and 22:00 only, and this may run at night. */
function gymHour(): number {
  const hour = new Intl.DateTimeFormat("en-US", {
    timeZone: "Asia/Tehran",
    hour: "2-digit",
    hourCycle: "h23",
  });
  return Number(hour.format(new Date()));
}

test("SmsCode_FromTheCodeAndFromAnAnnouncement_ShowsTheFiguresFirst", async ({
  browser,
  request,
}) => {
  test.setTimeout(120_000);
  await ensurePrices(request);
  await seedMember(request, reader);
  await seedDiscountCode(request, "SMS1405");

  const context = await browser.newContext();
  const panel = await context.newPage();
  await signIn(panel, owner.userName, ownerPassword);

  // Off until the Owner turns it on, and the button says where.
  await panel.goto("/discount-codes");
  await panel.getByRole("button", { name: "ارسال پیامک کد SMS1405" }).click();
  await expect(panel.getByRole("dialog").getByText(/پیامک گروهی خاموش است/)).toBeVisible();
  await shot(panel, "1-off");
  await panel.getByRole("dialog").getByRole("link", { name: "تنظیمات پیامک" }).click();
  await panel.getByLabel("ارسال پیامک روشن باشد").check();
  const card = panel.getByRole("group", { name: "پیامک گروهی", exact: true });
  await card.getByRole("checkbox", { name: "روشن" }).check();
  await panel.getByRole("button", { name: "ذخیره" }).click();
  await expect(card.getByText(/پیامک گروهی خاموش است/)).toBeHidden();

  // The two new groups, on the broadcast's own card.
  await card.getByRole("radio", { name: /پلن تمام‌شده‌ها/ }).check();
  await expect(card.getByLabel("در چند روز اخیر؟")).toHaveValue("۹۰");
  await shot(panel, "2-card-plan-ended", card.getByLabel("متن پیامک"));
  await card.getByRole("radio", { name: /یک عضو/ }).check();
  await card.getByLabel("کدام عضو؟").fill("شهاب");
  await card.getByRole("button", { name: new RegExp(reader.fullName) }).click();
  await expect(card.getByText("(۱ نفر)")).toBeVisible();
  await shot(panel, "3-card-one-member", card.getByLabel("متن پیامک"));

  await panel.goto("/discount-codes");
  await panel.getByRole("button", { name: "ارسال پیامک کد SMS1405" }).click();
  const dialog = panel.getByRole("dialog", { name: "پیامک کد SMS1405" });
  await expect(dialog.getByLabel("متن پیامک")).toHaveValue(/^کد تخفیف SMS1405 برای شما: ۲۰٪/);
  await dialog.getByRole("radio", { name: /یک عضو/ }).check();
  await dialog.getByLabel("کدام عضو؟").fill("شهاب");
  await dialog.getByRole("button", { name: new RegExp(reader.fullName) }).click();
  await expect(dialog.getByText("(۱ نفر)")).toBeVisible();
  await shot(panel, "4-dialog");
  await dialog.getByRole("button", { name: "بررسی و ارسال" }).click();
  const confirm = panel.getByRole("dialog", { name: "فرستادن پیامک گروهی" });
  await expect(confirm.getByLabel("نمونهٔ پیامک")).toContainText("شهاب عزیز، کد تخفیف SMS1405");
  await shot(panel, "5-confirm");
  await confirm.getByRole("button", { name: "بله، بفرست" }).click();
  if (gymHour() >= 8 && gymHour() < 22) {
    await expect(panel.getByText(/پیامک گروهی در حال ارسال است/)).toBeVisible();
    await expect
      .poll(() => queryValue("select status from sms_broadcasts"), { timeout: 20_000 })
      .toBe("Finished");
    expect(queryValue("select count(*) from notifications where broadcast_id is not null")).toBe(
      "1",
    );
    await shot(panel, "6-sent");
  } else {
    await expect(confirm.getByText(/فقط بین ساعت ۸:۰۰ تا ۲۲:۰۰/)).toBeVisible();
    await shot(panel, "6-refused-at-night");
  }

  // The tick follows the browser's clock, so noon is set there; nothing is sent from here.
  const noon = new Date();
  noon.setUTCHours(8, 30, 0, 0);
  await panel.clock.setFixedTime(noon);
  await panel.goto("/announcements");
  await panel.getByRole("button", { name: "اعلان جدید" }).click();
  await panel.getByLabel("عنوان").fill("تخفیف این هفته");
  await panel.getByLabel("متن").fill("پلن بعدی را ارزان‌تر بخرید.");
  const codes = panel.getByLabel("کد تخفیف (اختیاری)");
  const choice = codes.locator("option", { hasText: "SMS1405" });
  await codes.selectOption((await choice.getAttribute("value"))!);
  await panel.getByRole("checkbox", { name: "با پیامک هم خبر بده" }).check();
  await shot(panel, "7-announcement-tick", panel.getByText("با پیامک هم خبر بده"));
  await panel.getByRole("button", { name: "گذاشتن اعلان" }).click();
  const announced = panel.getByRole("dialog", { name: "پیامک اعلان «تخفیف این هفته»" });
  await expect(announced.getByLabel("متن پیامک")).toHaveValue(
    /^تخفیف این هفته\nپلن بعدی را ارزان‌تر بخرید\.\nکد تخفیف SMS1405 تا /,
  );
  await shot(panel, "8-announcement-dialog");
  await panel.keyboard.press("Escape");
  await expect(announced).toBeHidden();
  await expect(panel.getByRole("status")).toContainText("اعلان «تخفیف این هفته» گذاشته شد");

  await context.close();
});
