import { useState } from "react";

import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { formatDate, formatMoney, gymToday, toPersianDigits } from "@/lib/format";

import type { WalletPurchase } from "./walletPurchase";

/**
 * «پرداخت … از کیف پول» (BUSINESS_RULES.md §18 *Paying from it*, roadmap 18.5). There is no bank to say
 * yes at, so the question comes first: how much comes off, how much is left, and from which day the plan
 * runs, which is what tells a member who already has one that this is another.
 */
export function PayFromWallet({
  purchase,
  balance,
  disabled,
  onConfirm,
}: {
  purchase: WalletPurchase & { amount: number };
  balance: number;
  disabled: boolean;
  onConfirm: () => void;
}) {
  const [open, setOpen] = useState(false);
  const price = formatMoney(purchase.amount);

  return (
    <>
      <Button
        className="h-12 w-full text-base max-lg:h-12"
        disabled={disabled}
        onClick={() => setOpen(true)}
      >
        {`پرداخت ${price} از کیف پول`}
      </Button>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>از کیف پول کم شود؟</DialogTitle>
            <DialogDescription className="leading-7">
              {price} از کیف پول شما کم می‌شود و {formatMoney(balance - purchase.amount)} در آن
              می‌ماند. پلن {toPersianDigits(purchase.sessionCount)} جلسه از{" "}
              {purchase.startDate > gymToday()
                ? `${formatDate(purchase.startDate)}، بعد از پلنی که دارید،`
                : "امروز"}{" "}
              شروع می‌شود.
            </DialogDescription>
          </DialogHeader>
          <div className="flex flex-wrap gap-2">
            <Button
              onClick={() => {
                setOpen(false);
                onConfirm();
              }}
            >
              بله، بخر
            </Button>
            <Button variant="outline" onClick={() => setOpen(false)}>
              انصراف
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </>
  );
}
