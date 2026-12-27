import { TicketPercent } from "lucide-react";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { formatMoney } from "@/lib/format";

import type { useDiscountCode } from "./useDiscountCode";

interface DiscountCodeProps {
  discount: ReturnType<typeof useDiscountCode>;
  /** A purchase is under way, or the browser is on its way to the bank. */
  disabled: boolean;
}

/**
 * «کد تخفیف دارم», and once pressed the box for it. Most who buy have none, so it is one quiet line until
 * then. The price before and after is read here, and the button under it asks for what is left.
 */
export function DiscountCode({ discount, disabled }: DiscountCodeProps) {
  const [isOpen, setOpen] = useState(discount.typed !== "");

  if (!isOpen) {
    return (
      <Button variant="ghost" className="w-full" disabled={disabled} onClick={() => setOpen(true)}>
        <TicketPercent aria-hidden />
        کد تخفیف دارم
      </Button>
    );
  }

  if (discount.price !== null) {
    const { code, fullPrice, discountAmount } = discount.price;
    return (
      <div className="flex items-center justify-between gap-3 rounded-lg border border-success/50 bg-success/10 p-3">
        <div role="status" className="space-y-1 text-sm">
          <p className="font-medium">
            کد <bdi>{code}</bdi>: {formatMoney(discountAmount)} تخفیف
          </p>
          <p className="text-muted-foreground">
            قیمت بدون کد: <s>{formatMoney(fullPrice)}</s>
          </p>
        </div>
        <Button variant="ghost" size="sm" disabled={disabled} onClick={discount.clear}>
          برداشتن
        </Button>
      </div>
    );
  }

  const isTyped = discount.typed.trim() !== "";

  return (
    <form
      className="space-y-2"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        discount.apply();
      }}
    >
      <Label htmlFor="discount-code">کد تخفیف</Label>
      <div className="flex gap-2">
        <Input
          id="discount-code"
          dir="ltr"
          autoComplete="off"
          autoCapitalize="characters"
          spellCheck={false}
          autoFocus
          maxLength={40}
          className="h-11"
          value={discount.typed}
          disabled={disabled}
          aria-invalid={discount.error !== undefined}
          aria-describedby="discount-code-note"
          onChange={(event) => discount.type(event.target.value)}
        />
        <Button
          type="submit"
          variant="outline"
          className="h-11 shrink-0 max-lg:h-11"
          disabled={disabled || !isTyped || discount.isAsking}
        >
          {discount.isAsking ? "…" : "اعمال"}
        </Button>
      </div>
      <p
        id="discount-code-note"
        role={discount.error === undefined ? undefined : "alert"}
        className={
          discount.error === undefined
            ? "text-sm text-muted-foreground"
            : "text-sm text-destructive"
        }
      >
        {discount.error ??
          (isTyped ? "«اعمال» را بزنید تا قیمت با کد بیاید." : "کدی را که باشگاه داده بنویسید.")}
      </p>
      {discount.error !== undefined && (
        <p className="text-sm text-muted-foreground">برای خرید بدون کد، آن را پاک کنید.</p>
      )}
    </form>
  );
}
