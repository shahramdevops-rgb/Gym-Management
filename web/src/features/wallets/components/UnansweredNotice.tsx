import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { formatDateTime, formatMoney } from "@/lib/format";

import type { UnansweredRequest } from "../requestId";

/**
 * Shown while nobody knows whether the last try was written (BUSINESS_RULES.md §18 *Charging it*):
 * pressing again is safe, since the same key is sent. Only the desk can say that this is another one,
 * for the member may really hand over money twice.
 */
export function UnansweredNotice({
  what,
  request,
  onStartNew,
}: {
  /** «شارژ» or «پس دادن». */
  what: string;
  request: UnansweredRequest;
  onStartNew: () => void;
}) {
  return (
    <Alert role="status" className="space-y-2">
      <p>
        پاسخ {what} {formatMoney(request.amount)} ({formatDateTime(request.sentAt)}) نرسید و معلوم
        نیست ثبت شده یا نه. اگر همان است دوباره تأیید کنید؛ دو بار ثبت نمی‌شود.
      </p>
      <Button type="button" size="sm" variant="outline" onClick={onStartNew}>
        این یکی جدا از آن است
      </Button>
    </Alert>
  );
}
