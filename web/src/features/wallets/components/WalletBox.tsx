import { useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { formatMoney } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";

import { useMemberWallet, useWalletSettings } from "../api";
import { ChargeWalletForm } from "./ChargeWalletForm";

/**
 * The wallet of the member standing at the desk, in one line of their locker's box
 * (BUSINESS_RULES.md §18): the balance and «شارژ», under the debt it may pay. Giving money back is on
 * the profile only. Shown by the same rule as the profile's card, and silent while it loads or if it
 * fails, so the box the desk works in never waits for it.
 */
export function WalletBox({
  memberId,
  refetchInterval,
}: {
  memberId: string;
  /** The box stays open while the till on another computer may spend from the wallet. */
  refetchInterval?: number;
}) {
  const settings = useWalletSettings();
  const wallet = useMemberWallet(memberId, { refetchInterval });
  const [charging, setCharging] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  if (settings.data === undefined || wallet.data === undefined) {
    return null;
  }

  const { balance, payableDebt } = wallet.data;
  if (!settings.data.isEnabled && !isPositiveMoney(balance) && !charging) {
    return null;
  }

  return (
    <section aria-label="کیف پول" className="space-y-2 rounded-lg border p-3 text-sm">
      <div className="flex items-center justify-between gap-3">
        <p>
          کیف پول: <strong className="font-medium">{formatMoney(balance)}</strong>
        </p>
        {settings.data.isEnabled && !charging && (
          <Button
            size="sm"
            variant="outline"
            onClick={() => {
              setNotice(null);
              setCharging(true);
            }}
          >
            شارژ
          </Button>
        )}
      </div>
      {notice !== null && (
        <Alert variant="success" role="status">
          {notice}
        </Alert>
      )}
      {charging && (
        <ChargeWalletForm
          memberId={memberId}
          balance={balance}
          payableDebt={payableDebt}
          settings={settings.data}
          onDone={(text) => {
            setCharging(false);
            setNotice(text);
          }}
          onCancel={() => setCharging(false)}
        />
      )}
    </section>
  );
}
