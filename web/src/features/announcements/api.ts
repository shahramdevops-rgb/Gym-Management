import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { discountKeys } from "@/features/discounts/api";
import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";
import { toPersianDigits } from "@/lib/format";

export type Announcement = components["schemas"]["AnnouncementResponse"];
export type AnnouncementAudience = components["schemas"]["AnnouncementAudience"];
export type AnnouncementInput = components["schemas"]["CreateAnnouncementCommand"];

/**
 * «جدید» on «اعلان‌ها» in the menu: one week after the release that brings it (`NewBadge`, roadmap 17.9);
 * set it again on the day of the release.
 */
export const announcementsNewUntil = "2027-01-15";

export const announcementsPageSize = 20;

export const announcementKeys = {
  all: ["announcements"] as const,
  list: (page: number) => [...announcementKeys.all, "list", page] as const,
};

export const announcementAudienceLabels: Record<AnnouncementAudience, string> = {
  ActiveMembers: "همهٔ اعضای فعال",
  PlanEnded: "پلن تمام‌شده‌ها",
  OneMember: "یک عضو",
};

export const announcementStateLabels: Record<Announcement["state"], string> = {
  Shown: "در حال نمایش",
  Ended: "تمام‌شده",
  TakenBack: "برداشته‌شده",
};

/** Who one is for, in words; one member's own is their name, which the page links. */
export function audienceText(
  announcement: Pick<Announcement, "audience" | "endedWithinDays">,
): string {
  return announcement.audience === "PlanEnded" && announcement.endedWithinDays !== null
    ? `پلن تمام‌شده‌های ${toPersianDigits(announcement.endedWithinDays)} روز اخیر`
    : announcementAudienceLabels[announcement.audience];
}

/** What the Owner has told the members, the newest first (BUSINESS_RULES.md §19). */
export function useAnnouncements(page: number) {
  return useQuery({
    queryKey: announcementKeys.list(page),
    placeholderData: keepPreviousData,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/announcements", {
        params: { query: { Page: page, PageSize: announcementsPageSize } },
      });
      if (error !== undefined) {
        throw error;
      }
      return {
        items: data.items,
        totalCount: Number(data.totalCount),
        pageCount: Math.max(1, Math.ceil(Number(data.totalCount) / announcementsPageSize)),
      };
    },
  });
}

/** The API's largest page. The codes that work now are the newest ones, far fewer than this. */
const codeChoices = 100;

/** The discount codes an announcement may carry: those that work now. */
export function useWorkingDiscountCodes() {
  return useQuery({
    // Under the codes' own key, so one made or stopped on their page is not offered from here.
    queryKey: [...discountKeys.all, "working"],
    queryFn: async () => {
      const { data, error } = await api.GET("/api/discount-codes", {
        params: { query: { Page: 1, PageSize: codeChoices } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data.items.filter((code) => code.state === "Active");
    },
  });
}

export function useCreateAnnouncement() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (body: AnnouncementInput) => {
      const { data, error } = await api.POST("/api/announcements", { body });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: announcementKeys.all }),
  });
}

/** «برداشتن». Asked twice, the second changes nothing, so no version is sent. */
export function useTakeBackAnnouncement() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (id: string) => {
      const { data, error } = await api.POST("/api/announcements/{id}/take-back", {
        params: { path: { id } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: announcementKeys.all }),
  });
}
