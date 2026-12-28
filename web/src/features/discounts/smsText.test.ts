import { codeSmsLine, codeSmsText } from "./smsText";

const yalda = { code: "YALDA", kind: "Percent", value: 20, lastDay: "2027-01-10" } as const;

describe("codeSmsText", () => {
  it("codeSmsText_APercentage_SaysTheCodeWhatItTakesOffAndItsLastDay", () => {
    expect(codeSmsText(yalda)).toBe(
      "کد تخفیف YALDA برای شما: ۲۰٪ تخفیف پلن باشگاه تا ۱۴۰۵/۱۰/۲۰. کد را موقع خرید بگویید یا در اپ بزنید.",
    );
  });

  it("codeSmsText_AnAmount_SaysItInToman", () => {
    expect(codeSmsText({ ...yalda, kind: "Amount", value: 100000 })).toContain(
      "۱۰۰٬۰۰۰ تومان تخفیف پلن باشگاه",
    );
  });

  it("codeSmsLine_IsTheCodeAndItsLastDay", () => {
    expect(codeSmsLine(yalda)).toBe("کد تخفیف YALDA تا ۱۴۰۵/۱۰/۲۰");
  });
});
