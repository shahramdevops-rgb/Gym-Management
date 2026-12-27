import { useState } from "react";
import { useForm, useWatch } from "react-hook-form";

import { FormField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { DiscountBox, DiscountedPriceLine } from "@/features/discounts/components/DiscountBox";
import { useDiscount } from "@/features/discounts/useDiscount";
import { usePrices } from "@/features/settings/api";
import { useAutomaticWallet } from "@/features/wallets/automatic";
import { AutomaticWalletNote } from "@/features/wallets/components/AutomaticWalletNote";
import { errorMessage } from "@/lib/errors";
import { formatMoney, toPersianDigits } from "@/lib/format";
import { applyServerErrors, withPersianDigits, zodResolver } from "@/lib/forms";
import { multiplyMoney } from "@/lib/money";

import {
  assignSubscriptionSchema,
  emptyAssignSubscriptionValues,
  parseWholeNumber,
  planDaysFor,
} from "../schemas";

const codeFields = {
  "Subscriptions.SessionCountTooLow": "sessionCount",
  "Subscriptions.SessionCountTooHigh": "sessionCount",
} as const;

/** The plan the desk built: so many sessions; the days follow from them (BUSINESS_RULES.md §3). */
export interface PlanChoice {
  sessionCount: number;
  /** A discount code whose price was on the screen (§3 *Discount codes*); left out without one. */
  discountCode?: string;
  /** «این بار از کیف پول کم نشود» (§18 *By itself*). */
  leaveWallet: boolean;
}

interface PlanFormProps {
  /**
   * Who it is sold to: a discount code may be one member's, and works once for each; and it comes off
   * their wallet by itself when there is money on it (§18).
   */
  memberId: string;
  /** What the button says: selling from the profile, or selling and letting the member in. */
  submitLabel: string;
  /** Sends the sale. A rejection is a problem from the API; the form shows it where it belongs. */
  onSubmit: (plan: PlanChoice) => Promise<void>;
  onCancel: () => void;
}

/**
 * Sessions, with the days and the price shown before the desk confirms. Neither is typed: the days
 * follow from the sessions (5–10 → 30, 11–20 → 45, 21–30 → 70) and the price is the sessions
 * times the session price the Owner set (BUSINESS_RULES.md §3, task 6.5.18). The days box fills
 * itself in as the sessions are typed and is locked.
 *
 * The price shown is a preview. The server works the price out again when it sells, from the price
 * list as it is at that moment.
 *
 * Used under the profile's subscription card, and in the check-in box on the locker map, where the
 * same press also lets the member in (roadmap 6.5.7).
 */
export function PlanForm({ memberId, submitLabel, onSubmit, onCancel }: PlanFormProps) {
  const prices = usePrices();

  const form = useForm({
    resolver: zodResolver(assignSubscriptionSchema),
    defaultValues: emptyAssignSubscriptionValues,
  });
  const sessionsText = useWatch({ control: form.control, name: "sessionCount" });
  const [leaveWallet, setLeaveWallet] = useState(false);
  const wallet = useAutomaticWallet(memberId, form.formState.isSubmitting);

  const { errors, isSubmitting } = form.formState;
  const sessionPrice = prices.data?.sessionPrice ?? null;
  const priceNotSet = prices.isSuccess && sessionPrice === null;
  const sessions = parseWholeNumber(sessionsText);
  const days = sessions === null ? null : planDaysFor(sessions);
  const discount = useDiscount(memberId, days === null ? null : sessions);

  const submit = form.handleSubmit(async (values) => {
    try {
      // The schema has already checked it parses.
      const sessionCount = parseWholeNumber(values.sessionCount)!;
      await onSubmit({ sessionCount, discountCode: discount.code, leaveWallet });
    } catch (problem) {
      discount.askAgain();
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  return (
    <form className="space-y-3" onSubmit={submit} noValidate>
      {errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}
      {prices.isError && <Alert variant="destructive">{errorMessage(prices.error)}</Alert>}
      {priceNotSet && <Alert>{errorMessage({ code: "Pricing.SessionPriceNotSet" })}</Alert>}

      <div className="flex flex-wrap items-start gap-3">
        <div className="w-40">
          <FormField
            label="تعداد جلسات"
            dir="ltr"
            inputMode="numeric"
            autoComplete="off"
            placeholder="۱۲"
            error={errors.sessionCount?.message}
            {...withPersianDigits(form.register("sessionCount"))}
          />
        </div>
        <div className="w-40">
          {/* Not registered with the form: nothing here is sent, the server works the days out. */}
          <FormField
            label="تعداد روز"
            dir="ltr"
            placeholder="خودکار"
            disabled
            value={days === null ? "" : toPersianDigits(days)}
          />
        </div>
        <DiscountBox discount={discount} />
      </div>

      {sessionPrice !== null && (
        <p className="text-sm" aria-live="polite">
          <span className="text-muted-foreground">قیمت: </span>
          {sessions === null || days === null ? (
            <span className="text-muted-foreground">هر جلسه {formatMoney(sessionPrice)}</span>
          ) : (
            <span className="font-medium">
              {toPersianDigits(sessions)} جلسه × {formatMoney(sessionPrice)} ={" "}
              {formatMoney(multiplyMoney(sessionPrice, sessions))}
            </span>
          )}
        </p>
      )}
      <DiscountedPriceLine discount={discount} />

      <AutomaticWalletNote
        balance={wallet}
        amount={
          discount.price !== null
            ? String(discount.price.price)
            : sessionPrice === null || sessions === null || days === null
              ? null
              : multiplyMoney(sessionPrice, sessions)
        }
        leave={leaveWallet}
        onLeaveChange={setLeaveWallet}
      />

      <div className="flex gap-2">
        <Button
          type="submit"
          size="sm"
          disabled={isSubmitting || !prices.isSuccess || priceNotSet || !discount.isSettled}
        >
          {isSubmitting ? "در حال ثبت…" : submitLabel}
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </form>
  );
}
