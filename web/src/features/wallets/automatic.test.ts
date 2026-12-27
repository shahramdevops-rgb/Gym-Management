import { walletShare, walletTakenText } from "./automatic";

// BUSINESS_RULES.md §18 *By itself*: the same split as the API's AutomaticWallet.PayForAsync.
describe("walletShare", () => {
  it.each([
    ["900000", "1000000", "900000.00", "0.00", "100000.00"],
    ["900000", "900000", "900000.00", "0.00", "0.00"],
    ["900000", "300000.50", "300000.50", "599999.50", "0.00"],
    ["900000", "0", "0.00", "900000.00", "0.00"],
    ["0", "300000", "0.00", "0.00", "300000.00"],
  ])("WalletShare_%sWith%sOnIt_Takes%s", (amount, balance, taken, owed, left) => {
    expect(walletShare(amount, balance)).toEqual({ taken, owed, left });
  });
});

describe("walletTakenText", () => {
  it.each([
    [900000, 900000, "۹۰۰٬۰۰۰ تومان از کیف پول کم شد."],
    [900000, 300000, "۳۰۰٬۰۰۰ تومان از کیف پول کم شد و ۶۰۰٬۰۰۰ تومان بدهی ماند."],
    [900000, 0, null],
  ])("WalletTakenText_%sWith%sTaken_SaysSo", (amount, taken, text) => {
    expect(walletTakenText(amount, taken)).toBe(text);
  });
});
