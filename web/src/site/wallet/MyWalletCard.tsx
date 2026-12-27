import { formatMoney } from "@/lib/format";

import { LinkCard } from "../components/LinkCard";
import { sitePaths } from "../paths";
import { useMyWallet } from "./api";

/**
 * «کیف پول من» on the home (BUSINESS_RULES.md §18 *In the app*, roadmap 18.5), under «بدهی من», with
 * which it is never netted: the balance, and the way to everything that moved it. Nothing at all until
 * the server says the wallet is shown to this member: a card that came and went, or an error about a
 * wallet the gym does not have, would only raise questions.
 */
export function MyWalletCard() {
  const wallet = useMyWallet();

  if (wallet.data?.isShown !== true) {
    return null;
  }

  return (
    <LinkCard to={sitePaths.wallet} title="کیف پول من">
      <p className="flex items-baseline justify-between gap-2">
        <span className="text-sm text-muted-foreground">موجودی</span>
        <strong className="text-lg font-bold">{formatMoney(wallet.data.balance)}</strong>
      </p>
    </LinkCard>
  );
}
