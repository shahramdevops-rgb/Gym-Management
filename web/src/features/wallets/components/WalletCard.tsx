import { useState } from "react";

import { NewBadge } from "@/components/NewBadge";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { hasRole, useCurrentUser } from "@/features/auth/api";
import { errorMessage } from "@/lib/errors";
import { formatMoney } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";

import { useMemberWallet, useWalletSettings, walletNewUntil } from "../api";
import { ChargeWalletForm } from "./ChargeWalletForm";
import { WalletMovements } from "./WalletMovements";
import { WithdrawFromWalletForm } from "./WithdrawFromWalletForm";

interface WalletCardProps {
  memberId: string;
  /** An inactive member's wallet is not charged; what is on it can still be given back. */
  isActive: boolean;
}

/**
 * The member's wallet on their profile (BUSINESS_RULES.md §18): the balance, «شارژ», what moved it,
 * and for the Owner «پس دادن موجودی».
 *
 * Nothing at all until the Owner switches the wallet on. Switched off again, only a member who still
 * has money on theirs keeps the card, without «شارژ».
 */
export function WalletCard({ memberId, isActive }: WalletCardProps) {
  const currentUser = useCurrentUser();
  const settings = useWalletSettings();
  const wallet = useMemberWallet(memberId);
  const [open, setOpen] = useState<"charge" | "withdraw" | null>(null);
  const [showMovements, setShowMovements] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  if (settings.data === undefined || (!settings.data.isEnabled && !settings.data.isUsed)) {
    return null;
  }

  const isOn = settings.data.isEnabled;
  const balance = wallet.data?.balance;
  const hasMoney = isPositiveMoney(balance);
  // The notice stays to be read, even when it says that the last of the balance was given back; an open
  // form stays too, for its answer may have been lost after the money left the balance.
  if (!isOn && !hasMoney && notice === null && open === null) {
    return null;
  }

  function start(form: "charge" | "withdraw") {
    setNotice(null);
    setOpen(form);
  }

  function done(text: string) {
    setOpen(null);
    setNotice(text);
  }

  return (
    <Card edge>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          کیف پول
          <NewBadge until={walletNewUntil} />
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        {wallet.isError && <Alert variant="destructive">{errorMessage(wallet.error)}</Alert>}
        {wallet.isPending && <LoadingState />}
        {balance !== undefined && (
          <>
            {/* The buttons right beside the amount, like the debt's above it. */}
            <div className="flex flex-wrap items-center gap-3">
              <p aria-label="موجودی کیف پول" className="text-lg font-medium">
                {formatMoney(balance)}
              </p>
              <div className="flex flex-wrap gap-2">
                {isOn && isActive && open === null && (
                  <Button size="sm" variant="outline" onClick={() => start("charge")}>
                    شارژ
                  </Button>
                )}
                <Button
                  size="sm"
                  variant="outline"
                  aria-expanded={showMovements}
                  onClick={() => setShowMovements((shown) => !shown)}
                >
                  {showMovements ? "بستن گردش" : "گردش"}
                </Button>
                {hasMoney && open === null && hasRole(currentUser.data, "Owner") && (
                  <Button size="sm" variant="outline" onClick={() => start("withdraw")}>
                    پس دادن موجودی
                  </Button>
                )}
              </div>
            </div>
            {!isOn && (
              <p className="text-xs text-muted-foreground">
                شارژ کیف پول خاموش است؛ این موجودی همچنان خرج می‌شود.
              </p>
            )}

            {notice !== null && (
              <Alert variant="success" role="status">
                {notice}
              </Alert>
            )}
            {open === "charge" && (
              <ChargeWalletForm
                memberId={memberId}
                balance={balance}
                payableDebt={wallet.data?.payableDebt ?? "0"}
                settings={settings.data}
                onDone={done}
                onCancel={() => setOpen(null)}
              />
            )}
            {open === "withdraw" && (
              <WithdrawFromWalletForm
                // A first online charge changes how it may be given back, so the form starts again.
                key={String(wallet.data?.wasChargedOnline)}
                memberId={memberId}
                balance={balance}
                wasChargedOnline={wallet.data?.wasChargedOnline ?? false}
                onDone={done}
                onCancel={() => setOpen(null)}
              />
            )}
            {showMovements && <WalletMovements memberId={memberId} />}
          </>
        )}
      </CardContent>
    </Card>
  );
}
