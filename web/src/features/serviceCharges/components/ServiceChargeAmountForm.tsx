import { useState } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";

import { MoneyField } from "@/components/FormField";
import { SaveRow, type SaveNotice } from "@/components/SaveRow";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { useAutomaticWallet } from "@/features/wallets/automatic";
import { AutomaticWalletNote } from "@/features/wallets/components/AutomaticWalletNote";
import { applyServerErrors, useUnchanged, zodResolver } from "@/lib/forms";
import { isPositiveMoney, normalizeMoney } from "@/lib/money";

import {
  useChangeServiceChargeAmount,
  useRecordServiceCharge,
  type ServiceChargeKind,
} from "../api";
import { emptyServiceChargeAmountValues, serviceChargeAmountSchema } from "../schemas";

const codeFields = {
  "ServiceCharges.AmountNotPositive": "amount",
  "ServiceCharges.AmountTooLarge": "amount",
  "ServiceCharges.AmountTooManyDecimals": "amount",
} as const;

/**
 * Either the visit a new charge is recorded against, or the charge whose amount is being
 * corrected. One shape or the other, never both: recording and correcting are different
 * endpoints, and this is the one place that has to know which it is doing.
 */
export type ServiceChargeAmountTarget =
  { attendanceId: string; kind: ServiceChargeKind } | { id: string };

interface ServiceChargeAmountFormProps {
  label: string;
  target: ServiceChargeAmountTarget;
  initialAmount?: string;
  /**
   * Whose wallet a charge recorded now comes off by itself (BUSINESS_RULES.md §18): the visit's member,
   * for هوازی. Left out for what a wallet never pays for, for a guest, and for a correction.
   */
  walletMemberId?: string | null;
  /**
   * Called with the amount that was saved and what of it the wallet paid, so the caller can say both
   * back to the desk.
   */
  onDone: (amount: string, fromWallet: string) => void;
  onCancel: () => void;
}

/**
 * Types the amount for a gym service (BUSINESS_RULES.md §7). The gym's rate is not in the system
 * on purpose — staff work the figure out at the desk and this takes what they type — so the guard
 * against a miscounted zero is the shared `MoneyField` and the amount in words underneath it.
 *
 * Correcting an amount is an edit (roadmap 13.2c): the same amount again sends nothing and says so,
 * and a refusal is shown beside the button.
 */
export function ServiceChargeAmountForm({
  label,
  target,
  initialAmount,
  walletMemberId = null,
  onDone,
  onCancel,
}: ServiceChargeAmountFormProps) {
  const record = useRecordServiceCharge();
  const changeAmount = useChangeServiceChargeAmount();

  const editing = "id" in target;
  const isUnchanged = useUnchanged(() => normalizeMoney(initialAmount ?? ""));
  const [notice, setNotice] = useState<SaveNotice>(null);
  const [leaveWallet, setLeaveWallet] = useState(false);

  const form = useForm({
    resolver: zodResolver(serviceChargeAmountSchema),
    defaultValues:
      initialAmount === undefined ? emptyServiceChargeAmountValues : { amount: initialAmount },
  });

  const onSubmit = form.handleSubmit(async (values) => {
    const amount = normalizeMoney(values.amount);
    if (editing && isUnchanged(amount)) {
      setNotice("unchanged");
      return;
    }

    setNotice(null);
    try {
      if ("id" in target) {
        await changeAmount.mutateAsync({ id: target.id, amount });
        onDone(amount, "0");
      } else {
        const charge = await record.mutateAsync({ ...target, amount, leaveWallet });
        onDone(amount, String(charge.netPaid));
      }
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;
  const wallet = useAutomaticWallet(walletMemberId, isSubmitting);
  const typed = normalizeMoney(useWatch({ control: form.control, name: "amount" }));

  return (
    // The amount box is a native input, and its change events bubble up to here.
    <form
      className="flex flex-wrap items-end gap-3"
      onSubmit={onSubmit}
      onChange={() => setNotice(null)}
      noValidate
    >
      {!editing && errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}

      <div className="w-40 max-lg:w-full">
        <Controller
          control={form.control}
          name="amount"
          render={({ field }) => (
            <MoneyField
              label={label}
              placeholder="۱۰٬۰۰۰"
              error={errors.amount?.message}
              name={field.name}
              value={field.value}
              onChange={field.onChange}
              onBlur={field.onBlur}
            />
          )}
        />
      </div>
      {wallet !== null && (
        <div className="w-full">
          <AutomaticWalletNote
            balance={wallet}
            amount={isPositiveMoney(typed) ? typed : null}
            leave={leaveWallet}
            onLeaveChange={setLeaveWallet}
          />
        </div>
      )}
      <SaveRow error={editing ? errors.root?.server?.message : undefined} notice={notice}>
        <Button type="submit" size="sm" disabled={isSubmitting}>
          ثبت
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </SaveRow>
    </form>
  );
}
