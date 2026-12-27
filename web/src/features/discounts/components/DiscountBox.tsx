import { useId } from "react";

import { NewBadge } from "@/components/NewBadge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { formatMoney } from "@/lib/format";

import { discountCodesNewUntil } from "../api";
import type { Discount } from "../useDiscount";

/**
 * The box a discount code is typed into, beside a plan's sessions and days or under a renewal (§3
 * *Discount codes*). «اعمال» asks the server; the answer is on the screen before anything is sold.
 */
export function DiscountBox({ discount }: { discount: Discount }) {
  const id = useId();
  const noteId = `${id}-note`;
  const isTyped = discount.typed.trim() !== "";
  const note =
    discount.error ??
    (discount.isSettled || discount.isAsking ? undefined : "«اعمال» را بزنید تا قیمت با کد بیاید.");

  return (
    <div className="w-64 space-y-2">
      <div className="flex items-center gap-1.5">
        <Label htmlFor={id}>کد تخفیف (اختیاری)</Label>
        <NewBadge until={discountCodesNewUntil} />
      </div>
      <div className="flex gap-2">
        <Input
          id={id}
          dir="ltr"
          autoComplete="off"
          autoCapitalize="characters"
          spellCheck={false}
          maxLength={40}
          value={discount.typed}
          aria-invalid={discount.error !== undefined}
          aria-describedby={note === undefined ? undefined : noteId}
          onChange={(event) => discount.type(event.target.value)}
          onKeyDown={(event) => {
            // Enter in this box asks about the code. Left alone it would sell the plan.
            if (event.key === "Enter") {
              event.preventDefault();
              discount.apply();
            }
          }}
        />
        {discount.price === null ? (
          <Button
            type="button"
            variant="outline"
            className="shrink-0"
            disabled={!isTyped || discount.isAsking}
            onClick={discount.apply}
          >
            {discount.isAsking ? "…" : "اعمال"}
          </Button>
        ) : (
          <Button type="button" variant="ghost" className="shrink-0" onClick={discount.clear}>
            برداشتن
          </Button>
        )}
      </div>
      {note !== undefined && (
        <p
          id={noteId}
          className={
            discount.error === undefined
              ? "text-sm text-muted-foreground"
              : "text-sm text-destructive"
          }
        >
          {note}
        </p>
      )}
      {discount.error !== undefined && (
        <p className="text-sm text-muted-foreground">برای فروش بدون کد، آن را پاک کنید.</p>
      )}
    </div>
  );
}

/** Before and after, in the line the desk reads out. */
export function DiscountedPriceLine({ discount }: { discount: Discount }) {
  if (discount.price === null) {
    return null;
  }

  const { code, discountAmount, price } = discount.price;

  return (
    <p className="text-sm" role="status">
      <span className="text-muted-foreground">
        با کد <bdi>{code}</bdi>، {formatMoney(discountAmount)} تخفیف:{" "}
      </span>
      <span className="font-bold">{formatMoney(price)}</span>
    </p>
  );
}
