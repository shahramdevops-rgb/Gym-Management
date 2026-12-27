import { useState } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";

import { FormField, JalaliDateField, MoneyField, SelectField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { MemberFilter } from "@/features/history/components/MemberFilter";
import { toneButton } from "@/lib/edges";
import { applyServerErrors, withPersianDigits, zodResolver } from "@/lib/forms";

import { useCreateDiscountCode, type DiscountCode } from "../api";
import { discountCodeSchema, emptyDiscountCodeValues, toInput } from "../schemas";

const codeFields = {
  "Discounts.CodeAlreadyExists": "code",
  "Discounts.CodeInvalid": "code",
  "Discounts.LastDayInPast": "lastDay",
  "Discounts.MaxUsesInvalid": "maxUses",
  "Discounts.PercentInvalid": "percent",
  "Discounts.AmountInvalid": "amount",
} as const;

interface DiscountCodeFormProps {
  onDone: (code: DiscountCode) => void;
  onCancel: () => void;
}

/**
 * A new discount code (BUSINESS_RULES.md §3 *Discount codes*). Nothing of it is changed afterwards, since
 * someone may already have it; it is stopped, and another is made.
 */
export function DiscountCodeForm({ onDone, onCancel }: DiscountCodeFormProps) {
  const create = useCreateDiscountCode();
  const [memberId, setMemberId] = useState<string | undefined>(undefined);
  const form = useForm({
    resolver: zodResolver(discountCodeSchema),
    defaultValues: emptyDiscountCodeValues,
  });
  const kind = useWatch({ control: form.control, name: "kind" });

  const submit = form.handleSubmit(async (values) => {
    try {
      onDone(await create.mutateAsync(toInput(values, memberId)));
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;

  return (
    <form className="space-y-4" onSubmit={submit} noValidate>
      {errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}

      <div className="flex flex-wrap items-start gap-3">
        <div className="w-full sm:w-48">
          <FormField
            label="کد"
            dir="ltr"
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            placeholder="YALDA1405"
            error={errors.code?.message}
            {...form.register("code")}
          />
        </div>
        <div className="w-full sm:w-32">
          <SelectField label="نوع تخفیف" {...form.register("kind")}>
            <option value="Percent">درصد</option>
            <option value="Amount">مبلغ</option>
          </SelectField>
        </div>
        {kind === "Percent" ? (
          <div className="w-full sm:w-32">
            <FormField
              label="چند درصد؟"
              dir="ltr"
              inputMode="numeric"
              autoComplete="off"
              placeholder="۲۰"
              error={errors.percent?.message}
              {...withPersianDigits(form.register("percent"))}
            />
          </div>
        ) : (
          <div className="w-full sm:w-48">
            <Controller
              control={form.control}
              name="amount"
              render={({ field }) => (
                <MoneyField
                  label="چقدر؟ (تومان)"
                  placeholder="۱۰۰٬۰۰۰"
                  error={errors.amount?.message}
                  name={field.name}
                  value={field.value}
                  onChange={field.onChange}
                  onBlur={field.onBlur}
                />
              )}
            />
          </div>
        )}
        <div className="w-full sm:w-72">
          <Controller
            control={form.control}
            name="lastDay"
            render={({ field }) => (
              <JalaliDateField
                label="آخرین روز"
                error={errors.lastDay?.message}
                value={field.value}
                onChange={field.onChange}
                onBlur={field.onBlur}
              />
            )}
          />
        </div>
        <div className="w-full sm:w-44">
          <FormField
            label="چند نفر؟ (اختیاری)"
            dir="ltr"
            inputMode="numeric"
            autoComplete="off"
            placeholder="بدون محدودیت"
            error={errors.maxUses?.message}
            {...withPersianDigits(form.register("maxUses"))}
          />
        </div>
        <div className="w-full sm:w-72">
          <MemberFilter label="فقط برای (اختیاری)" memberId={memberId} onChange={setMemberId} />
        </div>
      </div>

      <p className="text-xs leading-6 text-muted-foreground">
        کد فقط برای پلن است و هر عضو یک بار از آن استفاده می‌کند. بعد از ساختن عوض نمی‌شود؛ هر وقت
        بخواهید متوقفش می‌کنید.
      </p>

      <div className="flex gap-2">
        <Button
          type="submit"
          size="sm"
          variant="ghost"
          className={toneButton}
          disabled={isSubmitting}
        >
          ساختن کد
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </form>
  );
}
