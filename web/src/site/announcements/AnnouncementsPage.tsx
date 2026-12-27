import { ArrowRight, Bell } from "lucide-react";
import { Link, Navigate } from "react-router";

import { EmptyState, LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { errorMessage } from "@/lib/errors";

import { useSiteMe } from "../auth/api";
import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { AnnouncementCard } from "./AnnouncementCard";
import { useMyAnnouncements } from "./api";

/**
 * «اعلان‌ها» (BUSINESS_RULES.md §19, roadmap 17.9), opened from the bell: everything the gym tells the member
 * now, seen or not. A new one is on the home too, and has its «دیدم» here as well.
 */
export function AnnouncementsPage() {
  const me = useSiteMe();
  const announcements = useMyAnnouncements();

  // The home tells a deactivated member what to do; a trainer who is no member has no announcements.
  if (me.data !== undefined && me.data.member?.isActive !== true) {
    return <Navigate to={sitePaths.home} replace />;
  }

  return (
    <SiteFrame>
      <div className="flex items-center gap-2">
        <Button asChild variant="ghost" size="sm">
          <Link to={sitePaths.home} aria-label="بازگشت">
            <ArrowRight aria-hidden />
          </Link>
        </Button>
        <h1 className="text-xl font-bold">اعلان‌ها</h1>
      </div>

      {announcements.data === undefined ? (
        announcements.isError ? (
          <Alert variant="destructive">{errorMessage(announcements.error)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : (
        <>
          {announcements.data.length === 0 && (
            <EmptyState icon={Bell}>فعلاً اعلانی ندارید.</EmptyState>
          )}
          {announcements.data.map((announcement) => (
            <AnnouncementCard key={announcement.id} announcement={announcement} />
          ))}
        </>
      )}
    </SiteFrame>
  );
}
