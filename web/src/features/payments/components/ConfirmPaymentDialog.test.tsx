import { render, screen } from "@testing-library/react";

import { ConfirmPaymentDialog } from "./ConfirmPaymentDialog";

describe("ConfirmPaymentDialog from a wallet", () => {
  function question(walletBalance: string | null) {
    return (
      <ConfirmPaymentDialog
        payment={{ amount: "60000", method: "Wallet" }}
        walletBalance={walletBalance}
        pending={false}
        onConfirm={() => {}}
        onCancel={() => {}}
      />
    );
  }

  it("Question_PaymentEmptiesTheWallet_KeepsSayingWhatIsLeftUntilItCloses", () => {
    const { rerender } = render(question("60000"));
    expect(screen.getByRole("dialog")).toHaveTextContent("۰ تومان در آن می‌ماند");

    // The balance is asked again as soon as the payment is written, and an empty wallet is none.
    rerender(question(null));

    expect(screen.getByRole("dialog")).toHaveTextContent("۰ تومان در آن می‌ماند");
  });

  it("Question_BalanceNotKnown_SaysNothingOfWhatIsLeft", () => {
    render(question(null));

    const dialog = screen.getByRole("dialog");
    expect(dialog).toHaveTextContent("مبلغ ۶۰٬۰۰۰ تومان از کیف پول این عضو کم می‌شود. پولی");
    expect(dialog).not.toHaveTextContent("می‌ماند");
  });
});
