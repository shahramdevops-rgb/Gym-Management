import { expect, test, type Page } from "@playwright/test";

import { ensureOwnerSignedInOnce, ownerPassword, seedMemberWithRecords } from "./seed";
import { owner } from "./stack";

/**
 * A member's wallet at the desk (BUSINESS_RULES.md §18, roadmap 18.4), in a real browser against the
 * production stack: nothing of it shows until the Owner switches it on; then a member's charge pays
 * the rest of their plan by itself (18.8), a debt left on purpose is settled from it by hand, and the
 * Owner gives back what is left. On a phone, the next plan comes off it by itself.
 */
const parvin = { fullName: "پروین کیف‌پولی", phoneNumber: "09125550181", birthDate: "1991-02-03" };
const omid = { fullName: "امید کیف‌پولی", phoneNumber: "09125550182", birthDate: "1988-05-06" };

test.beforeAll(async ({ request }) => {
  await ensureOwnerSignedInOnce(request);
  // Each owes 580,000 of a plan of 1,080,000.
  await seedMemberWithRecords(request, parvin);
  await seedMemberWithRecords(request, omid);
});

async function signInAsOwner(page: Page) {
  await page.goto("/login");
  await page.getByLabel("نام کاربری").fill(owner.userName);
  await page.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await page.getByRole("button", { name: "ورود" }).click();
  await expect(page).not.toHaveURL(/\/login$/);
}

async function openProfile(page: Page, fullName: string) {
  await page.goto("/members");
  await page.getByRole("link", { name: fullName }).click();
  await expect(page.getByRole("button", { name: "تسویه یکجا" })).toBeVisible();
}

/** «شارژ» on the open profile: the amount in cash, and "yes" to the question about the money. */
async function charge(page: Page, amount: string) {
  await page.getByRole("button", { name: "شارژ", exact: true }).click();
  const form = page.getByRole("form", { name: "شارژ کیف پول" });
  await form.getByLabel("مبلغ شارژ (تومان)").fill(amount);
  await form.getByLabel("روش پرداخت").selectOption("Cash");
  await form.getByRole("button", { name: "تأیید شارژ" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "بله، پول دریافت شد" }).click();
}

/** «تمدید» on the open profile: 12 more sessions, 1,080,000, with the wallet used or left alone. */
async function renew(page: Page, { leaveWallet = false } = {}) {
  await page.getByRole("button", { name: "تمدید", exact: true }).click();
  const note = page.getByRole("group", { name: "کیف پول" });
  await expect(note).toBeVisible();
  if (leaveWallet) {
    await note.getByLabel("این بار از کیف پول کم نشود").check();
    await expect(note).toContainText("کیف پول دست نمی‌خورد");
  } else {
    await expect(note).toContainText(
      "۴۲۰٬۰۰۰ تومان از کیف پول کم می‌شود و ۶۶۰٬۰۰۰ تومان بدهی می‌ماند.",
    );
  }
  expect(await pageWidth(page)).toBeLessThanOrEqual(page.viewportSize()!.width);
  await page.getByRole("button", { name: "تأیید تمدید" }).click();
}

/** «تسویه یکجا» for all of the debt, from the wallet. */
async function settleFromWallet(page: Page, left: string) {
  await page.getByRole("button", { name: "تسویه یکجا" }).click();
  const form = page.getByRole("form", { name: "تسویه یکجا" });
  await form.getByLabel("روش پرداخت").selectOption("Wallet");
  await form.getByRole("button", { name: "تأیید تسویه" }).click();
  const question = page.getByRole("dialog", { name: "از کیف پول کم شود؟" });
  await expect(question).toContainText(`${left} در آن می‌ماند`);
  await question.getByRole("button", { name: "بله، از کیف پول کم شود" }).click();
}

/** The widest the page is drawn, the panel's own scrolling part included. */
async function pageWidth(page: Page): Promise<number> {
  return Number(
    await page.evaluate(
      "Math.max(document.documentElement.scrollWidth, document.querySelector('main').parentElement.scrollWidth)",
    ),
  );
}

test("Wallet_SwitchedOnChargedSpentAndGivenBack_MovesTheBalanceEachTime", async ({ page }) => {
  await signInAsOwner(page);
  const balance = page.getByLabel("موجودی کیف پول");

  // Off, as it is released: the profile says nothing of a wallet.
  await openProfile(page, parvin.fullName);
  await expect(page.getByText("کیف پول")).toHaveCount(0);

  await page.goto("/settings");
  const settings = page.getByRole("region", { name: /^کیف پول/ });
  await settings.getByLabel("شارژ کیف پول روشن باشد").check();
  await settings.getByLabel("کمترین شارژ (تومان)").fill("50000");
  await settings.getByLabel("بیشترین شارژ در هر بار (تومان)").fill("3000000");
  await settings.getByLabel("سقف موجودی (تومان)").fill("5000000");
  await settings.getByRole("button", { name: "ذخیره" }).click();
  await expect(settings.getByText("تغییرها ثبت شد.")).toBeVisible();

  await openProfile(page, parvin.fullName);
  await expect(balance).toHaveText("۰ تومان");
  // The 580,000 they owe is paid as it is charged, with nobody pressing anything for it.
  await charge(page, "2080000");
  await expect(
    page.getByText("۵۸۰٬۰۰۰ تومان بدهی از آن تسویه شد و موجودی ۱٬۵۰۰٬۰۰۰ تومان است."),
  ).toBeVisible();
  await expect(balance).toHaveText("۱٬۵۰۰٬۰۰۰ تومان");
  await expect(page.getByRole("button", { name: "تسویه یکجا" })).toHaveCount(0);

  // A plan recorded with the wallet left alone is a debt, and may still be settled from it by hand:
  // nobody is asked whether money was received.
  await renew(page, { leaveWallet: true });
  await expect(page.getByText(/^اشتراک تمدید شد/)).toBeVisible();
  await expect(balance).toHaveText("۱٬۵۰۰٬۰۰۰ تومان");
  await settleFromWallet(page, "۴۲۰٬۰۰۰ تومان");
  await expect(balance).toHaveText("۴۲۰٬۰۰۰ تومان");
  await expect(page.getByRole("button", { name: "تسویه یکجا" })).toHaveCount(0);

  await page.getByRole("button", { name: "گردش" }).click();
  const movements = page.getByRole("list", { name: "گردش کیف پول" }).getByRole("listitem");
  await expect(movements).toHaveCount(3);
  await expect(movements.first()).toContainText("موجودی: ۴۲۰٬۰۰۰ تومان");

  // What is left goes back to the member, all of it unless another amount is typed.
  await page.getByRole("button", { name: "پس دادن موجودی" }).click();
  const giveBack = page.getByRole("form", { name: "پس دادن موجودی" });
  await expect(giveBack.getByLabel("مبلغ (تومان)")).toHaveValue("۴۲۰٬۰۰۰");
  await giveBack.getByLabel("روش پرداخت").selectOption("Cash");
  await giveBack.getByLabel("دلیل").fill("درخواست عضو");
  await giveBack.getByRole("button", { name: "تأیید پس دادن" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "بله، پس داده شد" }).click();
  await expect(balance).toHaveText("۰ تومان");
  await expect(movements).toHaveCount(4);

  // The reports have it now, each kind of money in its own place.
  await page.goto("/history?tab=payments&source=Wallet");
  await expect(page.getByLabel("بابت")).toHaveValue("Wallet");
  await expect(page.getByRole("row").filter({ hasText: parvin.fullName })).toHaveCount(2);
  await page.goto("/dashboard");
  await expect(page.getByText("موجودی کیف پول اعضا")).toBeVisible();
});

test.describe("on a phone", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true });

  test("Wallet_Phone_ANewPlanComesOffItWithNothingWiderThanTheScreen", async ({ page }) => {
    await signInAsOwner(page);
    await page.goto("/settings");
    await expect(page.getByRole("region", { name: /^کیف پول/ })).toBeVisible();
    expect(await pageWidth(page)).toBeLessThanOrEqual(390);

    await openProfile(page, omid.fullName);
    const balance = page.getByLabel("موجودی کیف پول");
    await charge(page, "1000000");
    await expect(balance).toHaveText("۴۲۰٬۰۰۰ تومان");

    await renew(page);
    await expect(
      page.getByText(/۴۲۰٬۰۰۰ تومان از کیف پول کم شد و ۶۶۰٬۰۰۰ تومان بدهی ماند\.$/),
    ).toBeVisible();
    await expect(balance).toHaveText("۰ تومان");
    await expect(page.getByRole("button", { name: "تسویه یکجا" })).toBeVisible();
    await page.getByRole("button", { name: "گردش" }).click();
    await expect(page.getByRole("list", { name: "گردش کیف پول" })).toBeVisible();
    expect(await pageWidth(page)).toBeLessThanOrEqual(390);
  });
});
