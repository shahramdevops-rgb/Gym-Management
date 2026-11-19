import { useForm, useWatch } from "react-hook-form";

import { FormField, TextareaField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { toPersianDigits } from "@/lib/format";
import { applyServerErrors, withPersianDigits, zodResolver } from "@/lib/forms";
import { normalizePersianText } from "@/lib/normalize";

import { useSellFreeSubscription, type Subscription } from "../api";
import { emptyFreePlanValues, freePlanSchema, parseWholeNumber, planDaysFor } from "../schemas";

const codeFields = {
  "Subscriptions.SessionCountTooLow": "sessionCount",
  "Subscriptions.SessionCountTooHigh": "sessionCount",
  "Subscriptions.FreeReasonRequired": "reason",
  "Subscriptions.FreeReasonTooLong": "reason",
} as const;

interface FreePlanFormProps {
  memberId: string;
  onDone: (plan: Subscription) => void;
  onCancel: () => void;
}

/**
 * Opens under the current subscription card, for the Owner only: a plan given free
 * (BUSINESS_RULES.md §4 *Free plan*, task 6.5.39). The sessions as for any plan, the days following
 * from them; no price, and the reason it is free, which is required. It starts today or waits
 * behind what the member holds, like any sale.
 */
export function FreePlanForm({ memberId, onDone, onCancel }: FreePlanFormProps) {
  const sellFree = useSellFreeSubscription();

  const form = useForm({
    resolver: zodResolver(freePlanSchema),
    defaultValues: emptyFreePlanValues,
  });
  const sessionsText = useWatch({ control: form.control, name: "sessionCount" });

  const submit = form.handleSubmit(async (values) => {
    try {
      const plan = await sellFree.mutateAsync({
        memberId,
        // The schema has already checked it parses.
        sessionCount: parseWholeNumber(values.sessionCount)!,
        reason: normalizePersianText(values.reason),
      });
      onDone(plan);
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;
  const sessions = parseWholeNumber(sessionsText);
  const days = sessions === null ? null : planDaysFor(sessions);

  return (
    <form className="space-y-3" onSubmit={submit} noValidate>
      {errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}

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
      </div>

      <p className="text-sm">
        <span className="text-muted-foreground">قیمت: </span>
        <span className="font-medium">رایگان</span>
      </p>

      <div className="max-w-md">
        <TextareaField
          label="دلیل رایگان بودن"
          placeholder="مثلاً بستگان درجه یک"
          rows={2}
          error={errors.reason?.message}
          {...form.register("reason")}
        />
      </div>

      <div className="flex gap-2">
        <Button type="submit" size="sm" disabled={isSubmitting}>
          {isSubmitting ? "در حال ثبت…" : "ثبت پلن رایگان"}
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </form>
  );
}
