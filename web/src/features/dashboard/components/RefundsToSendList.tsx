import { CreditCard } from "lucide-react";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { Link } from "react-router";

import { paths } from "@/app/paths";
import { FormField } from "@/components/FormField";
import { NewBadge } from "@/components/NewBadge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { onlinePlansNewUntil } from "@/features/payments/onlinePlans";
import { toneButton } from "@/lib/edges";
import { formatMoney, formatNumber, formatPhone, toPersianDigits } from "@/lib/format";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { normalizeDigits } from "@/lib/normalize";

import { useRecordRefundSent, type RefundToSend } from "../api";
import { refundSentSchema } from "../schemas";
import { Initial } from "./Initial";
import { ListFrame } from "./ListFrame";

const codeFields = {
  "OnlinePayments.RefundTrackingNumberRequired": "trackingNumber",
  "OnlinePayments.RefundTrackingNumberTooLong": "trackingNumber",
} as const;

/**
 * «پول برگشتی پرداخت آنلاین» (BUSINESS_RULES.md §17 *Cancelling*, roadmap 17.4, 17.7): what a member
 * paid online, a plan or a debt, and the gym cancelled, whose money the Owner still has to send to the
 * member's card, the oldest cancel first. The gateway gives nothing back by itself, so a forgotten row is a member without
 * their money: it comes first in «نیاز به اقدام», and only while there is one.
 */
export function RefundsToSendList({ rows }: { rows: RefundToSend[] }) {
  const [openId, setOpenId] = useState<string | null>(null);
  const [recorded, setRecorded] = useState<string | null>(null);

  if (rows.length === 0 && recorded === null) {
    return null;
  }

  return (
    <ListFrame
      headingId="attention-refunds"
      title="پول برگشتی پرداخت آنلاین"
      badge={<NewBadge until={onlinePlansNewUntil} />}
      icon={CreditCard}
      tone="red"
      className="lg:col-span-2"
      count={`${formatNumber(rows.length)} مورد`}
      rule="پلن یا بدهی‌ای که آنلاین پرداخت شده و بعد لغو شده است. درگاه پول را خودش برنمی‌گرداند: مبلغ را حداکثر تا ۷ روز کاری به کارت عضو واریز کنید و شماره پیگیری‌اش را این‌جا بنویسید."
    >
      {recorded !== null && (
        <Alert variant="success" role="status">
          {recorded}
        </Alert>
      )}
      {rows.length > 0 && (
        <ul className="divide-y">
          {rows.map((row) => (
            <li key={row.onlineRefundId} className="space-y-3 py-2 text-sm">
              <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-2">
                <div className="flex items-center gap-2.5">
                  <Initial name={row.fullName} tone="red" />
                  <div className="space-y-0.5">
                    <Link to={paths.member(row.memberId)} className="font-medium hover:underline">
                      {row.fullName}
                    </Link>
                    <p className="text-xs text-muted-foreground">
                      <span dir="ltr">{formatPhone(row.phoneNumber)}</span>
                    </p>
                  </div>
                </div>
                {/* On a phone this wraps under the name, so it starts where the line does. */}
                <div className="space-y-0.5 text-xs max-sm:w-full sm:text-end">
                  <p className="text-sm font-bold">{formatMoney(row.amount)}</p>
                  <p className="text-muted-foreground">
                    {row.cardNumber === null ? (
                      "شمارهٔ کارت نامعلوم"
                    ) : (
                      <>
                        کارت <span dir="ltr">{toPersianDigits(row.cardNumber)}</span>
                      </>
                    )}
                    {" · "}
                    {sourceLabels[row.source]}، {cancelledLabel(Number(row.daysSince))}
                  </p>
                  {/* To find the purchase in the gateway's own panel. */}
                  {row.referenceNumber !== null && (
                    <p className="text-muted-foreground">
                      پیگیری پرداخت {toPersianDigits(row.referenceNumber)}
                    </p>
                  )}
                </div>
              </div>
              {openId === row.onlineRefundId ? (
                <RefundSentForm
                  refund={row}
                  onDone={() => {
                    setOpenId(null);
                    setRecorded(`واریز ${formatMoney(row.amount)} به کارت ${row.fullName} ثبت شد.`);
                  }}
                  onCancel={() => setOpenId(null)}
                />
              ) : (
                <Button
                  type="button"
                  size="sm"
                  variant="ghost"
                  className={toneButton}
                  aria-label={`ثبت واریز به ${row.fullName}`}
                  onClick={() => {
                    setRecorded(null);
                    setOpenId(row.onlineRefundId);
                  }}
                >
                  واریز کردم
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}
    </ListFrame>
  );
}

/** What was cancelled, in a word; the member's profile has the rest. A wallet is never cancelled. */
const sourceLabels: Record<RefundToSend["source"], string> = {
  Subscription: "پلن",
  ServiceCharge: "هوازی",
  CafeOrder: "بوفه",
  Wallet: "کیف پول",
};

function cancelledLabel(daysSince: number): string {
  return daysSince === 0 ? "امروز لغو شد" : `${formatNumber(daysSince)} روز از لغو گذشته`;
}

/**
 * The transfer's tracking number, then one more question: a recorded transfer cannot be changed
 * (§17), and the member reads the number in the app.
 */
function RefundSentForm({
  refund,
  onDone,
  onCancel,
}: {
  refund: RefundToSend;
  onDone: () => void;
  onCancel: () => void;
}) {
  const recordRefundSent = useRecordRefundSent();
  const [toConfirm, setToConfirm] = useState<string | null>(null);
  const form = useForm({
    resolver: zodResolver(refundSentSchema),
    defaultValues: { trackingNumber: "" },
  });
  const { errors } = form.formState;

  const onSubmit = form.handleSubmit((values) =>
    setToConfirm(normalizeDigits(values.trackingNumber)),
  );

  async function send(trackingNumber: string) {
    try {
      await recordRefundSent.mutateAsync({ id: refund.onlineRefundId, trackingNumber });
      onDone();
    } catch (problem) {
      setToConfirm(null);
      applyServerErrors(problem, form.setError, codeFields);
    }
  }

  return (
    <>
      <form className="flex flex-wrap items-end gap-3" onSubmit={onSubmit} noValidate>
        {errors.root?.server !== undefined && (
          <Alert variant="destructive">{errors.root.server.message}</Alert>
        )}
        <div className="w-full sm:w-64">
          <FormField
            label="شماره پیگیری واریز"
            dir="ltr"
            autoComplete="off"
            error={errors.trackingNumber?.message}
            {...form.register("trackingNumber")}
          />
        </div>
        <Button type="submit" size="sm" variant="ghost" className={toneButton}>
          ثبت واریز
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </form>

      <Dialog
        open={toConfirm !== null}
        onOpenChange={(open) => {
          if (!open && !recordRefundSent.isPending) {
            setToConfirm(null);
          }
        }}
      >
        <DialogContent>
          {toConfirm !== null && (
            <>
              <DialogHeader>
                <DialogTitle>آیا پول را واریز کردید؟</DialogTitle>
                <DialogDescription>
                  واریز <strong className="text-foreground">{formatMoney(refund.amount)}</strong> به
                  کارت <strong className="text-foreground">{refund.fullName}</strong> با شماره
                  پیگیری{" "}
                  <strong className="text-foreground" dir="ltr">
                    {toPersianDigits(toConfirm)}
                  </strong>{" "}
                  ثبت می‌شود و خود عضو هم آن را در اپ می‌بیند. بعد از ثبت دیگر عوض نمی‌شود.
                </DialogDescription>
              </DialogHeader>
              <div className="flex flex-wrap gap-2">
                <Button
                  type="button"
                  disabled={recordRefundSent.isPending}
                  onClick={() => void send(toConfirm)}
                >
                  {recordRefundSent.isPending ? "در حال ثبت…" : "بله، واریز کردم"}
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  disabled={recordRefundSent.isPending}
                  onClick={() => setToConfirm(null)}
                >
                  خیر، برگرد
                </Button>
              </div>
            </>
          )}
        </DialogContent>
      </Dialog>
    </>
  );
}
