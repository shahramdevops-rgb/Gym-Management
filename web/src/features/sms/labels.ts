import { toPersianDigits } from "@/lib/format";

import type {
  Broadcast,
  BroadcastAudience,
  BroadcastStatus,
  BroadcastStopReason,
  SmsMessage,
  SmsMessageKind,
  SmsMessageStatus,
} from "./api";

/** Each kind by the name the settings page gives it (BUSINESS_RULES.md §10 *The four kinds*, *The daily report*, *The subscription receipt*, *The welcome*, *The debt reminder*, *The absence SMS*, *The welcome back*, *The broadcast*; §15 *A member and their trainer*, *The coaching period*; §18 *The SMS for a charge*). */
export const smsKindLabels: Record<SmsMessageKind, string> = {
  SubscriptionExpiring: "پایان اشتراک",
  LowSessions: "جلسات رو به اتمام",
  Birthday: "تولد",
  PayableDue: "چک و قسط",
  DailyReport: "گزارش روزانه",
  SubscriptionReceipt: "رسید خرید اشتراک",
  Welcome: "خوش‌آمد",
  DebtReminder: "یادآوری بدهی",
  Absence: "پیامک غیبت",
  WelcomeBack: "خوش برگشتی",
  Broadcast: "پیامک گروهی",
  TrainerRequest: "انتخاب مربی",
  SessionCancelled: "لغو سانس",
  CoachingPeriodEnding: "پایان دورهٔ مربی‌گری",
  CoachingWelcome: "ثبت انتخاب مربی",
  RenewalWelcome: "ثبت درخواست تمدید",
  ScheduleRequest: "برنامه‌چینی شاگرد",
  TopStudent: "شاگرد برتر ماه",
  WalletCharge: "شارژ کیف پول",
};

export const smsStatusLabels: Record<SmsMessageStatus, string> = {
  Pending: "در حال ارسال",
  Sent: "ارسال شد",
  Failed: "ناموفق",
  Unknown: "نامعلوم",
};

/** Who a broadcast goes to (BUSINESS_RULES.md §10 *The broadcast*). */
export const broadcastAudienceLabels: Record<BroadcastAudience, string> = {
  ActiveMembers: "همه اعضای فعال",
  MembersWithUsablePlan: "اعضای دارای پلن",
  PlanEnded: "پلن تمام‌شده‌ها",
  OneMember: "یک عضو",
};

/** The group in words, with the days or the name it was chosen with. */
export function broadcastGroupText(
  group: Pick<Broadcast, "audience" | "endedWithinDays" | "memberFullName">,
): string {
  if (group.audience === "PlanEnded" && group.endedWithinDays !== null) {
    return `پلن تمام‌شده‌های ${toPersianDigits(group.endedWithinDays)} روز اخیر`;
  }

  return group.memberFullName ?? broadcastAudienceLabels[group.audience];
}

export const broadcastStatusLabels: Record<BroadcastStatus, string> = {
  Sending: "در حال ارسال",
  Finished: "فرستاده شد",
  Stopped: "متوقف شد",
};

/** Why a broadcast stopped before everyone was reached; the Owner can continue it. */
export const broadcastStopReasonLabels: Record<BroadcastStopReason, string> = {
  CreditExhausted: "اعتبار پنل تمام شد",
  OutsideSendingHours: "ساعت ارسال (۸ تا ۲۲) تمام شد",
  TurnedOff: "پیامک‌ها یا پیامک گروهی خاموش شد",
  Error: "خطای پیش‌بینی‌نشده",
  TooLong: "متن برای نام یکی از اعضای تازه از ۳ بخش بیشتر شد",
  CodeNotWorking: "کد تخفیفش دیگر کار نمی‌کند",
};

export const smsDeliveryLabels: Record<NonNullable<SmsMessage["delivery"]>, string> = {
  Delivered: "به گوشی رسید",
  NotDelivered: "به گوشی نرسید",
  BlockedByReceiver: "گیرنده مسدود کرده",
  Cancelled: "کاوه‌نگار لغو کرد",
};

/** Kavenegar gives the cost of these back, so the message costs nothing (BUSINESS_RULES.md §10 *Sending*). */
export function isRefunded(delivery: SmsMessage["delivery"]): boolean {
  return delivery === "BlockedByReceiver" || delivery === "Cancelled";
}

/**
 * What Kavenegar's codes mean, for the ones BUSINESS_RULES.md §10 *Sending* names (from Kavenegar's
 * documentation). Any other code is shown as a number: it is kept so it can be looked up there.
 */
const kavenegarCodeMeanings: Record<number, string> = {
  401: "حساب کاوه‌نگار غیرفعال است",
  403: "کلید API کاوه‌نگار نامعتبر است",
  407: "IP سرور در تنظیمات امنیتی کاوه‌نگار ثبت نشده",
  409: "کاوه‌نگار مشغول بود",
  411: "شماره نامعتبر است",
  412: "خط ارسال برای این حساب معتبر نیست",
  413: "متن پیامک خالی یا بیش از حد بلند است",
  416: "IP سرور با تنظیمات کاوه‌نگار نمی‌خواند",
  418: "اعتبار پنل تمام شده",
  420: "لینک در متن پیامک برای این حساب مجاز نیست",
  422: "نویسهٔ نامعتبر در متن",
  427: "این خط برای حساب دسترسی ندارد",
  429: "IP سرور در کاوه‌نگار محدود شده",
  451: "درخواست بیش از حد به کاوه‌نگار",
  501: "حساب فقط به شمارهٔ صاحب حساب پیامک آزمایشی می‌فرستد",
};

/** `۴۱۱ — شماره نامعتبر است`, or just the code when its meaning is not known here. */
export function describeSmsError(code: SmsMessage["errorCode"]): string | null {
  if (code === null) {
    return null;
  }

  const meaning = kavenegarCodeMeanings[Number(code)];

  return meaning === undefined
    ? `کد ${toPersianDigits(code)}`
    : `کد ${toPersianDigits(code)} — ${meaning}`;
}
