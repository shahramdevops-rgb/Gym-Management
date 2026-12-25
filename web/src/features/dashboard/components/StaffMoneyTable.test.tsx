import { render, screen, within } from "@testing-library/react";

import { StaffMoneyTable } from "./StaffMoneyTable";

describe("StaffMoneyTable", () => {
  it("Rows_MoneyNoStaffUserTook_ReadsOnlinePurchase", () => {
    render(
      <StaffMoneyTable
        rows={[
          {
            userId: null,
            fullName: "",
            money: { received: 1800000, refunded: 0, net: 1800000 },
          },
          {
            userId: "0199a000-0000-7000-8000-000000000002",
            fullName: "سارا رضایی",
            money: { received: 1000000, refunded: 0, net: 1000000 },
          },
        ]}
      />,
    );

    const online = screen.getByText("پرداخت آنلاین").closest("tr")!;
    expect(within(online).getAllByText("۱٬۸۰۰٬۰۰۰ تومان")).toHaveLength(2);
    expect(screen.getByText("سارا رضایی")).toBeInTheDocument();
  });
});
