import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { formatDateTime, formatMoney } from "@/lib/format";
import type { UnansweredRequest } from "@/lib/useRequestId";

/**
 * Shown while nobody knows whether the last try was written (BUSINESS_RULES.md §8, §18):
 * pressing again is safe, since the same key is sent. Only the desk can say that this is another one,
 * for a member may really hand over money twice, or buy the same thing again.
 */
export function UnansweredNotice({
  what,
  request,
  onStartNew,
}: {
  /** «شارژ», «پس دادن» or «سفارش». */
  what: string;
  request: UnansweredRequest;
  onStartNew: () => void;
}) {
  return (
    <Alert role="status">
      <p>
        پاسخ {what} {request.items !== undefined && `«${request.items}» `}
        {formatMoney(request.amount)} ({formatDateTime(request.sentAt)}) نرسید و معلوم نیست ثبت شده
        یا نه. اگر همان است دوباره ثبتش کنید؛ دو بار ثبت نمی‌شود.
      </p>
      <Button type="button" size="sm" variant="outline" className="mt-2" onClick={onStartNew}>
        این یکی جدا از آن است
      </Button>
    </Alert>
  );
}
