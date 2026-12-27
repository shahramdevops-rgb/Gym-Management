import { Bell } from "lucide-react";
import { Link } from "react-router";

import { Button } from "@/components/ui/button";
import { toPersianDigits } from "@/lib/format";
import { cn } from "@/lib/utils";

import { sitePaths } from "../paths";
import { shownOnHome, useMyAnnouncements } from "./api";

/**
 * The bell at the top of the member's home (BUSINESS_RULES.md §19, roadmap 17.9), the way to «اعلان‌ها»,
 * where the ones already seen are. The new ones are on the home themselves, so it is quiet unless there are
 * more of them than fit there. When the list cannot be read it stays quiet, and the page behind it says why.
 */
export function AnnouncementBell() {
  const { data } = useMyAnnouncements();
  const waiting = (data ?? []).filter((item) => item.isNew).length - shownOnHome(data).length;

  return (
    <div className="flex justify-end">
      <Button
        asChild
        size="sm"
        variant={waiting > 0 ? "default" : "ghost"}
        className={cn("rounded-full", waiting === 0 && "text-muted-foreground")}
      >
        <Link to={sitePaths.announcements}>
          <Bell aria-hidden />
          {waiting > 0 ? `${toPersianDigits(waiting)} اعلان تازهٔ دیگر` : "اعلان‌ها"}
        </Link>
      </Button>
    </div>
  );
}
