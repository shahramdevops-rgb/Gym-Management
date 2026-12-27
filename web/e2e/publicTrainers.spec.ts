import { readFileSync } from "node:fs";

import { expect, test } from "@playwright/test";

import { rawStatus, statusOf } from "./hosts";
import { ownerPassword, seedMember, seedTrainerWithCard, stopTrainer } from "./seed";
import { baseURL, owner, publicURL, signInCode, siteURL } from "./stack";

/**
 * «مربیان» on the gym's public address (roadmap 14.1, BUSINESS_RULES.md §15 *A trainer's card*),
 * against the production stack: what the Owner writes in the panel reaches the page through the two
 * paths Caddy opens for it, «انتخاب این مربی» opens that trainer in the app, and the page keeps
 * its own cards when it gets no answer.
 */

const trainer = {
  fullName: "آرش دانا",
  phoneNumber: "09021112233",
  title: "مربی بدنسازی",
  specialty: "حجم و تفکیک\nتمرین با <b>وزنه</b> آزاد",
  experienceYears: 12,
  certificates: null,
};
const member = {
  fullName: "پویا رها",
  phoneNumber: "09011112233",
  stored: "+989011112233",
  birthDate: "1995-04-10",
};
let trainerId = "";

test.beforeAll(async ({ request }) => {
  const photo = readFileSync("public-site/img/coach-2.webp");
  trainerId = await seedTrainerWithCard(request, trainer, photo);
  await seedMember(request, member);
});

// The specs after this one share the stack, and one of them reads the page's own cards.
test.afterAll(async ({ request }) => {
  await stopTrainer(request, trainerId);
});

test("PublicTrainers_FromThePanel_TakeThePlaceOfThePagesCardsAndLeadToTheApp", async ({ page }) => {
  await page.goto(publicURL);
  const card = page.getByRole("article", { name: trainer.fullName });
  await card.scrollIntoViewIfNeeded();

  await expect(card.getByText("مربی بدنسازی")).toBeVisible();
  await expect(card.getByText("تخصص: حجم و تفکیک", { exact: true })).toBeVisible();
  await expect(card.getByText("۱۲", { exact: true })).toBeVisible();
  // Nobody trains with them yet, and a count of zero is not shown.
  await expect(card.getByText("شاگرد فعال")).toHaveCount(0);
  await expect(page.getByRole("article", { name: "علی شریفی پور" })).toHaveCount(0);
  // The photo itself came through Caddy, and is not a broken frame.
  await expect(card.locator("img")).not.toHaveJSProperty("naturalWidth", 0);

  // One trainer: no arrows to another one. What the Owner typed is text, never HTML.
  await expect(page.getByRole("button", { name: "مربی بعدی" })).toBeHidden();
  await card.click();
  await expect(card.getByText("تمرین با <b>وزنه</b> آزاد")).toBeVisible();
  await expect(card.getByText("مدرک‌ها")).toHaveCount(0);

  // Signed out: the phone and its code first, then this very trainer's page.
  await card.getByRole("link", { name: "انتخاب این مربی" }).click();
  await expect(page).toHaveURL(`${siteURL}/sign-in`);
  await page.getByLabel("شماره موبایل").fill(member.phoneNumber);
  await page.getByRole("button", { name: "دریافت کد" }).click();
  await expect(page.getByLabel("کد پنج‌رقمی")).toBeVisible();
  await page.getByLabel("کد پنج‌رقمی").fill(signInCode(member.stored));
  await expect(page).toHaveURL(`${siteURL}/trainers/${trainerId}`);
  await expect(page.getByRole("heading", { name: trainer.fullName })).toBeVisible();
});

test("PublicTrainers_InThePanel_TheNameHasTheActiveStudentsBesideIt", async ({ page }) => {
  await page.goto(`${baseURL}/login`);
  await page.getByLabel("نام کاربری").fill(owner.userName);
  await page.getByLabel("رمز عبور", { exact: true }).fill(ownerPassword);
  await page.getByRole("button", { name: "ورود" }).click();
  await expect(page).not.toHaveURL(`${baseURL}/login`);

  await page.goto(`${baseURL}/trainers`);

  const box = page.getByRole("article", { name: trainer.fullName });
  await expect(box.getByText("بدون شاگرد فعال")).toBeVisible();
});

test("PublicTrainers_SeveralWithHours_AreTheDeckAndSayTheirWeek", async ({ page }) => {
  const photo = { id: "0199a000-0000-7000-8000-0000000000f1", width: 1086, height: 1448 };
  const stretch = (start: string, end: string) => ({ start: `${start}:00`, end: `${end}:00` });
  const even = [stretch("10:00", "12:00"), stretch("17:00", "20:00")];
  const answer = [
    {
      ...trainer,
      // As long as «مربیان» lets them be (TrainerProfile), longer than the card.
      specialty: "تخصص بلند ".repeat(30).trim(),
      certificates: "مدرک بلند ".repeat(50).trim(),
      trainerId: "0199a000-0000-7000-8000-0000000000e1",
      photo,
      activeStudents: 28,
      hours: [
        { day: "Saturday", stretches: even },
        { day: "Monday", stretches: even },
        { day: "Tuesday", stretches: [stretch("19:00", "21:30")] },
        { day: "Wednesday", stretches: even },
      ],
    },
    {
      ...trainer,
      trainerId: "0199a000-0000-7000-8000-0000000000e2",
      fullName: "کیوان دانا",
      photo,
      activeStudents: 0,
      hours: [],
    },
  ];
  await page.route("**/api/site/trainers", (route) => route.fulfill({ json: answer }));
  await page.route("**/trainers/photos/**", (route) =>
    route.fulfill({ path: "public-site/img/coach-2.webp" }),
  );
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(publicURL);

  const first = page.getByRole("article", { name: trainer.fullName });
  await first.scrollIntoViewIfNeeded();
  await expect(first.getByText("۲۸", { exact: true })).toBeVisible();
  await first.click();
  await expect(first.getByText("روزهای زوج: ۱۰ تا ۱۲ و ۱۷ تا ۲۰")).toBeVisible();
  await expect(first.getByText("سه‌شنبه: ۱۹ تا ۲۱:۳۰")).toBeVisible();
  // The button is on the card however long its text is, once the card has stopped turning.
  await expect(async () => {
    const box = (await first.boundingBox())!;
    const button = (await first.getByRole("link", { name: "انتخاب این مربی" }).boundingBox())!;
    expect(button.y + button.height).toBeLessThan(box.y + box.height);
  }).toPass({ timeout: 5_000 });

  // The same answer again turns no card back; a changed one is shown at once.
  await page.evaluate("document.dispatchEvent(new Event('visibilitychange'))");
  await expect(first).toHaveClass(/is-flipped/);
  answer[0].activeStudents = 29;
  await page.evaluate("document.dispatchEvent(new Event('visibilitychange'))");
  await expect(first.getByText("۲۹", { exact: true })).toBeVisible();

  await page.getByRole("button", { name: "مربی بعدی" }).click();
  await expect(page.getByRole("article", { name: "کیوان دانا" })).toHaveClass(/is-active/);
  expect(await page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")).toBe(
    true,
  );
});

test("PublicTrainers_TheApiDoesNotAnswer_ThePageKeepsItsOwnCards", async ({ page }) => {
  await page.route("**/api/site/trainers", (route) => route.abort());

  await page.goto(publicURL);

  const card = page.getByRole("article", { name: "علی شریفی پور" });
  await card.scrollIntoViewIfNeeded();
  await expect(card.getByText("مربی بادی‌کراس")).toBeVisible();
  await expect(card.getByText("تخصص: حجم، تفکیک و کاهش وزن", { exact: true })).toBeVisible();
  // Nothing that changes by itself: a number typed here would be an old one one day.
  await expect(page.locator("#coaches").getByText("شاگرد فعال")).toHaveCount(0);
  await card.click();
  await expect(card.getByText("بدنسازی نچرال + فیزیکال فیتنس + اصلاحی و سلامتی")).toBeVisible();
  await expect(card.getByRole("link", { name: "انتخاب این مربی" })).toHaveAttribute(
    "href",
    "/app/trainers",
  );
});

test("PublicHost_OfTheTrainers_ReachesTheirCardsAndPhotosOnly", async ({ page }) => {
  await page.goto(`${publicURL}/plans/`);

  expect(await statusOf(page, "/api/site/trainers")).toBe(200);
  expect(await statusOf(page, `/api/site/trainers/${trainerId}`)).toBe(404);
  expect(await statusOf(page, "/api/trainers")).toBe(404);
  expect(await statusOf(page, "/api/site/coaching/trainers")).toBe(404);
  expect(await statusOf(page, "/api/site/coaching/my-trainer")).toBe(404);
  // Nor by climbing out of the photos' folder: signed out, the API itself would say 401 to these.
  const publicHost = new URL(publicURL).host;
  const photos = "/api/site/coaching/trainers/photos";
  expect(await rawStatus(publicHost, `${photos}/../../my-trainer`)).toBe(404);
  expect(await rawStatus(publicHost, `${photos}/../../../../trainers`)).toBe(404);
  expect(await rawStatus(publicHost, `${photos}/%2e%2e/%2e%2e/my-trainer`)).toBe(404);
  expect(await rawStatus(publicHost, `${photos}/..%2f..%2fmy-trainer`)).toBe(404);
  // Caddy reads this one inside the folder and hands it on, the API outside it; the API refuses it.
  expect(await rawStatus(publicHost, `${photos}/a%2fb%2fc/../../../my-trainer`)).toBe(400);
  // Only an id goes on to the app.
  expect(await rawStatus(publicHost, `/app/trainers/${trainerId}`)).toBe(302);
  expect(await rawStatus(publicHost, "/app/trainers/..%5cexample.com")).toBe(404);
  expect(await rawStatus(publicHost, "/app/trainers/someone")).toBe(404);
});
