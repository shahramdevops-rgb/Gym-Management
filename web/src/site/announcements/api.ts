import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import type { components } from "@/lib/api/schema";

import { siteApi } from "../api/client";

export type MyAnnouncement = components["schemas"]["MyAnnouncementResponse"];
export type MyAnnouncementCode = components["schemas"]["MyAnnouncementCode"];

export const announcementsQueryKey = ["site", "me", "announcements"] as const;

/** What the gym tells this member now, the newest first (BUSINESS_RULES.md §19). */
export function useMyAnnouncements() {
  return useQuery({
    queryKey: announcementsQueryKey,
    // Nothing else tells an app left open that there is a new one: no SMS, no sound.
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/me/announcements");
      if (error !== undefined) {
        throw error;
      }
      return data.items;
    },
  });
}

/** Beyond this many, a member back after weeks would scroll past them all to reach their plan. */
const mostOnHome = 3;

/** The new ones the home shows whole, the newest first; the rest wait behind the bell. */
export function shownOnHome(announcements: MyAnnouncement[] | undefined): MyAnnouncement[] {
  return (announcements ?? []).filter((announcement) => announcement.isNew).slice(0, mostOnHome);
}

/** «دیدم»: these are new no more; the answer is the list as it is after. */
export function useSeeMyAnnouncements() {
  const queryClient = useQueryClient();

  return useMutation({
    // One after another, or the late answer of the first press would bring back the second.
    scope: { id: "see-announcements" },
    mutationFn: async (ids: string[]) => {
      const { data, error } = await siteApi.POST("/api/site/me/announcements/seen", {
        body: { ids },
      });
      if (error !== undefined) {
        throw error;
      }
      return data.items;
    },
    onSuccess: (items) => queryClient.setQueryData(announcementsQueryKey, items),
  });
}
