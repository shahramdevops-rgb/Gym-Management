import { expect, test } from "@playwright/test";

import { rawStatus, statusOf } from "./hosts";
import { ensurePrices } from "./seed";
import { publicURL, siteURL } from "./stack";

/**
 * «قیمت‌ها» on the gym's public address (roadmap 17.1, BUSINESS_RULES.md §17), against the
 * production stack: the price on the panel's settings screen reaches the page and /plans/ through
 * the one path Caddy opens for it, and the page reads whole without it. The seeded price of a
 * session is 90,000 Toman.
 */
test.beforeAll(async ({ request }) => {
  await ensurePrices(request);
});

test("Prices_OnThePublicPage_AreThePanelsAndLeadToThePlansPage", async ({ page }) => {
  await page.goto(publicURL);
  const section = page.locator("#prices");
  await section.scrollIntoViewIfNeeded();
  await expect(section.getByText("۹۰٬۰۰۰ تومان", { exact: true })).toBeVisible();
  const boxes = section.getByRole("listitem");
  await expect(boxes).toHaveCount(3);
  await expect(boxes.nth(1)).toContainText("۴۵ روز مهلت");
  await expect(boxes.nth(1)).toContainText("۱٬۴۴۰٬۰۰۰ تومان");

  await section.getByRole("link", { name: "همهٔ قیمت‌ها و شرایط" }).click();
  await expect(page).toHaveURL(`${publicURL}/plans/`);
  const rows = page.getByRole("table").getByRole("row");
  await expect(rows.filter({ hasText: "۱۲ جلسه" })).toContainText("۱٬۰۸۰٬۰۰۰ تومان");
  await expect(page.getByText("قیمت‌ها الان بارگذاری نشد")).toBeHidden();

  // On a phone nothing is wider than the screen.
  await page.setViewportSize({ width: 390, height: 844 });
  expect(await page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")).toBe(
    true,
  );
});

test("Prices_TheApiDoesNotAnswer_ThePageReadsWholeWithoutNumbers", async ({ page }) => {
  await page.route("**/api/site/prices", (route) => route.abort());

  await page.goto(`${publicURL}/plans/`);

  await expect(page.getByText("قیمت‌ها الان بارگذاری نشد")).toBeVisible();
  await expect(page.getByRole("row", { name: /۱۲ جلسه/ })).toContainText("۴۵ روز");
  await expect(page.getByText("تومان")).toHaveCount(0);
});

test("Prices_ChangedWhileThePageIsOpen_AreTheNewOnesWhenItsReaderComesBack", async ({ page }) => {
  let sessionPrice = 90_000;
  await page.route("**/api/site/prices", (route) => route.fulfill({ json: { sessionPrice } }));
  await page.goto(`${publicURL}/plans/`);
  const row = page.getByRole("row", { name: /۱۲ جلسه/ });
  await expect(row).toContainText("۱٬۰۸۰٬۰۰۰ تومان");

  sessionPrice = 100_000;
  await page.evaluate("document.dispatchEvent(new Event('visibilitychange'))");

  await expect(row).toContainText("۱٬۲۰۰٬۰۰۰ تومان");
});

test("PublicHost_OfTheApi_ReachesThePriceAndNothingOfTheStaffs", async ({ page }) => {
  await page.goto(`${publicURL}/plans/`);

  expect(await statusOf(page, "/api/site/prices")).toBe(200);
  expect(await statusOf(page, "/api/pricing")).toBe(404);
  expect(await statusOf(page, "/api/site/me")).toBe(404);
  expect(await statusOf(page, "/api/site/prices/more")).toBe(404);
  expect(await statusOf(page, "/api/auth/refresh")).toBe(404);
  // Nor by a path Caddy and the API would read differently (16.4's review): an encoded slash is
  // refused before anything routes it, on every host.
  const publicHost = new URL(publicURL).host;
  expect(await rawStatus(publicHost, "/api/site/prices")).toBe(200);
  expect(await rawStatus(publicHost, "/api/site/prices/../../auth/refresh")).toBe(404);
  // Caddy reads this one as the price's address and hands it on; the API is what refuses it.
  expect(await rawStatus(publicHost, "/api/site/a%2fb/../../prices")).toBe(400);
  expect(await rawStatus(new URL(siteURL).host, "/api/site/a%2fb/../../members")).toBe(400);
});
