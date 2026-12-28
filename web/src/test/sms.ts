import type { Broadcast, SmsSettings } from "@/features/sms/api";

const off = { enabled: false, threshold: null, sendTime: null };

/** All SMS and the broadcast on; every other kind off. */
export const smsSettingsOn: SmsSettings = {
  enabled: true,
  subscriptionExpiring: off,
  lowSessions: {
    enabled: false,
    smallPlanMax: 8,
    mediumPlanMax: 15,
    smallThreshold: null,
    mediumThreshold: null,
    largeThreshold: null,
    sendTime: null,
  },
  birthday: off,
  payableDue: off,
  ownerPhone: null,
  dailyReport: { enabled: false, phone: null, sendTime: "22:45:00" },
  subscriptionReceipt: { enabled: false, morningSendTime: "10:00:00" },
  welcome: { enabled: false, morningSendTime: "10:00:00" },
  welcomeBack: { enabled: false, delayMinutes: 30 },
  debtReminder: { enabled: false, daysAfter: null, sendTime: null, minAmount: null },
  absence: off,
  broadcast: { enabled: true },
  trainerRequest: { enabled: false, morningSendTime: "10:00:00" },
  sessionCancelled: { enabled: false, openingSendTime: "08:00:00", daysAhead: 7 },
  coachingPeriodEnding: { enabled: false, threshold: 7, sendTime: null },
  coachingWelcome: { enabled: false, morningSendTime: "10:00:00" },
  renewalWelcome: { enabled: false, morningSendTime: "10:00:00" },
  scheduleRequest: { enabled: false, morningSendTime: "10:00:00" },
  topStudent: { enabled: false, morningSendTime: "10:00:00" },
  walletCharge: { enabled: false, morningSendTime: "10:00:00" },
  version: 7,
};

/** One whose credit ran out after 41 of its messages. */
export const stoppedBroadcast: Broadcast = {
  id: "01990000-0000-7000-8000-0000000000c1",
  text: "باشگاه فردا تا ساعت ۱۶ تعطیل است.",
  audience: "ActiveMembers",
  endedWithinDays: null,
  memberFullName: null,
  discountCode: null,
  status: "Stopped",
  stopReason: "CreditExhausted",
  createdAt: "2026-10-19T06:30:00Z",
  endedAt: "2026-10-19T06:35:00Z",
  sent: 40,
  failed: 1,
  unknown: 0,
  pending: 0,
  costToman: 5400,
};

/** The same one, taken by the job runner and on its way. */
export const sendingBroadcast: Broadcast = {
  ...stoppedBroadcast,
  status: "Sending",
  stopReason: null,
  endedAt: null,
};
