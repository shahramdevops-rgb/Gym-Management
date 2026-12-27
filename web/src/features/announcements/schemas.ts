import { z } from "zod";

import { parseWholeNumber } from "@/features/subscriptions/schemas";
import { errorMessages } from "@/lib/errors";
import { gymToday } from "@/lib/format";

import type { AnnouncementInput } from "./api";

/** The Persian text for a code. Throws at import if the catalogue lacks it, so a typo fails every test. */
function message(code: string): string {
  const text = errorMessages[code];
  if (text === undefined) {
    throw new Error(`No Persian message for ${code} in lib/errors.ts.`);
  }
  return text;
}

/** BUSINESS_RULES.md §19, mirroring Announcement. */
const titleMaxLength = 80;
const textMaxLength = 1000;
const maxEndedWithinDays = 3650;

/** A new announcement as typed. Only the box its audience names is asked for. */
export const announcementSchema = z
  .object({
    title: z
      .string()
      .trim()
      .min(1, message("Announcements.TitleRequired"))
      .max(titleMaxLength, message("Announcements.TitleTooLong")),
    text: z
      .string()
      .trim()
      .min(1, message("Announcements.TextRequired"))
      .max(textMaxLength, message("Announcements.TextTooLong")),
    audience: z.enum(["ActiveMembers", "PlanEnded", "OneMember"]),
    endedWithinDays: z.string(),
    /** Empty until one is chosen. */
    memberId: z.string(),
    lastDay: z
      .string()
      .min(1, "آخرین روز نمایش اعلان را انتخاب کنید.")
      .refine((iso) => iso === "" || iso >= gymToday(), message("Announcements.LastDayInPast")),
    /** Empty for one with no code. */
    discountCodeId: z.string(),
  })
  .superRefine((values, context) => {
    const days = parseWholeNumber(values.endedWithinDays);
    if (
      values.audience === "PlanEnded" &&
      (days === null || days < 1 || days > maxEndedWithinDays)
    ) {
      context.addIssue({
        code: "custom",
        path: ["endedWithinDays"],
        message: message("Announcements.EndedWithinDaysInvalid"),
      });
    }

    if (values.audience === "OneMember" && values.memberId === "") {
      context.addIssue({
        code: "custom",
        path: ["memberId"],
        message: message("Announcements.MemberRequired"),
      });
    }
  });

export type AnnouncementValues = z.infer<typeof announcementSchema>;

export const emptyAnnouncementValues: AnnouncementValues = {
  title: "",
  text: "",
  audience: "ActiveMembers",
  // The Owner may type another; older ones have mostly stopped opening the app (§19).
  endedWithinDays: "۹۰",
  memberId: "",
  lastDay: "",
  discountCodeId: "",
};

export function toInput(values: AnnouncementValues): AnnouncementInput {
  return {
    title: values.title,
    text: values.text,
    audience: values.audience,
    lastDay: values.lastDay,
    endedWithinDays:
      values.audience === "PlanEnded" ? parseWholeNumber(values.endedWithinDays) : null,
    memberId: values.audience === "OneMember" ? values.memberId : null,
    discountCodeId: values.discountCodeId === "" ? null : values.discountCodeId,
  };
}
