import { Badge } from "@/components/ui/badge";

import { paymentMethodLabels, type PaymentHistoryItem } from "../api";

/** What the two lists of payments, a member's and the gym's, tell of a row besides its amount. */
type PaymentRowFacts = Pick<PaymentHistoryItem, "kind" | "method" | "arrivedBy"> & {
  /** On no item: the wallet itself, charged or given back. */
  onWallet: boolean;
};

/** Money a cancel or a void put on its member's wallet (BUSINESS_RULES.md §18): it left nobody's hand. */
function wentToWallet({ kind, method, onWallet }: PaymentRowFacts): boolean {
  return kind === "Refund" && method === "Wallet" && !onWallet;
}

/**
 * Solid like every state tag: green for money in, red for money given back, the wallet's violet for
 * what a cancel put on one.
 */
export function PaymentKindBadge(row: PaymentRowFacts) {
  if (wentToWallet(row)) {
    return <Badge variant="wallet">به کیف پول</Badge>;
  }

  return (
    <Badge variant={row.kind === "Refund" ? "destructive" : "success"}>
      {row.kind === "Refund" ? "استرداد" : "پرداخت"}
    </Badge>
  );
}

/** «کیف پول», and under it how the money had been paid when it had not come from there. */
export function PaymentMethodText({ method, arrivedBy }: PaymentRowFacts) {
  return (
    <div className="max-lg:text-end">
      {paymentMethodLabels[method]}
      {arrivedBy !== null && (
        <p className="text-xs whitespace-nowrap text-muted-foreground">
          پرداخت شده بود: {paymentMethodLabels[arrivedBy]}
        </p>
      )}
    </div>
  );
}
