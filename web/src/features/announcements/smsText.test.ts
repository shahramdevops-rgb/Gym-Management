import type { DiscountCode } from "@/features/discounts/api";

import { announcementSmsText } from "./smsText";

const yalda = { code: "YALDA", lastDay: "2027-01-10" } as DiscountCode;

describe("announcementSmsText", () => {
  it("announcementSmsText_AShortOne_IsTheWholeOfIt", () => {
    expect(announcementSmsText({ title: "تعطیلی", text: "جمعه بسته‌ایم." }, null)).toBe(
      "تعطیلی\nجمعه بسته‌ایم.",
    );
  });

  it("announcementSmsText_ACodeItDoesNotName_IsAdded", () => {
    expect(announcementSmsText({ title: "یلدا", text: "تخفیف داریم." }, yalda)).toBe(
      "یلدا\nتخفیف داریم.\nکد تخفیف YALDA تا ۱۴۰۵/۱۰/۲۰",
    );
    expect(announcementSmsText({ title: "یلدا", text: "با کد YALDA بیایید." }, yalda)).toBe(
      "یلدا\nبا کد YALDA بیایید.",
    );
  });

  it("announcementSmsText_ALongOne_IsItsTitleTheCodeAndWhereToReadTheRest", () => {
    const text = `با کد YALDA ${"ب".repeat(300)}`;

    expect(announcementSmsText({ title: "یلدا", text }, yalda)).toBe(
      "یلدا\nکد تخفیف YALDA تا ۱۴۰۵/۱۰/۲۰\nادامه‌اش در اپ باشگاه.",
    );
  });
});
