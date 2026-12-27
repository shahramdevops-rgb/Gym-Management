import { walletOn } from "@/test/wallets";

import { newRequestId } from "@/lib/useRequestId";
import { chargeProblem, maxBalanceNow } from "./schemas";

// BUSINESS_RULES.md §18 *The limits*: the same answers as the API's WalletSettings.CheckCharge.
describe("chargeProblem", () => {
  it.each([
    ["100000", "0"],
    ["3000000", "0"],
    ["۳٬۰۰۰٬۰۰۰", "2000000"],
  ])("ChargeProblem_%sOver%s_IsAllowedUpToTheLimitItself", (amount, balance) => {
    expect(chargeProblem(amount, { balance, payableDebt: "0" }, walletOn)).toBeNull();
  });

  it.each([
    ["99999", "0", /کمترین شارژی/],
    ["3000001", "0", /بیشترین شارژی/],
    ["3000000", "2000000.01", /سقفی که باشگاه گذاشته/],
  ])("ChargeProblem_%sOver%s_NamesTheLimit", (amount, balance, message) => {
    expect(chargeProblem(amount, { balance, payableDebt: "0" }, walletOn)).toMatch(message);
  });

  it("ChargeProblem_MemberWithADebt_CountsOnlyWhatWouldStayOnTheWallet", () => {
    const wallet = { balance: "2500000", payableDebt: "500000" };

    expect(chargeProblem("3000000", wallet, walletOn)).toBeNull();
    expect(chargeProblem("3000000", { ...wallet, balance: "2500001" }, walletOn)).toMatch(
      /سقفی که باشگاه گذاشته/,
    );
    // A debt larger than the charge takes all of it, and nothing stays.
    expect(chargeProblem("3000000", { balance: "0", payableDebt: "9000000" }, walletOn)).toBeNull();
  });

  it("MaxBalanceNow_PricesWentPastTheOwnersLimit_IsTheLargestPlansPrice", () => {
    // Or the largest plan could no longer be paid from a wallet (§18).
    expect(maxBalanceNow({ ...walletOn, largestPlanPrice: 6000000 })).toBe("6000000");
    expect(
      chargeProblem(
        "3000000",
        { balance: "3000000", payableDebt: "0" },
        { ...walletOn, largestPlanPrice: 6000000 },
      ),
    ).toBeNull();
  });
});

describe("newRequestId", () => {
  it("NewRequestId_Always_IsAUuidOfItsOwn", () => {
    const ids = Array.from({ length: 50 }, newRequestId);

    expect(new Set(ids).size).toBe(50);
    for (const id of ids) {
      expect(id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    }
  });
});
