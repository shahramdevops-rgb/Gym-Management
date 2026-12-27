import { paidByMemberLabel } from "./api";

// «ثبت توسط» of a payment no one at the desk took (BUSINESS_RULES.md §17 *In the panel*, §18 *By itself*).
describe("paidByMemberLabel", () => {
  it.each([
    ["Online", "Subscription", false, "خرید آنلاین"],
    ["Online", "Wallet", false, "شارژ آنلاین"],
    ["Wallet", "Subscription", false, "خرید در اپ"],
    // A debt that a charge at the gateway paid at once: nobody bought anything in the app.
    ["Wallet", "CafeOrder", true, "شارژ آنلاین"],
    ["Cash", "Subscription", false, null],
  ] as const)("PaidByMemberLabel_%s_%s_settlement %s_Is%s", (method, source, ofOne, label) => {
    expect(paidByMemberLabel(method, source, ofOne)).toBe(label);
  });
});
