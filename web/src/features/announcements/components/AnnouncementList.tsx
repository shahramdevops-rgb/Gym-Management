import { Eye } from "lucide-react";
import { useState } from "react";
import { Link } from "react-router";

import { paths } from "@/app/paths";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { stateEdge } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { formatDate, toPersianDigits } from "@/lib/format";
import { cn } from "@/lib/utils";

import {
  announcementStateLabels,
  audienceText,
  useTakeBackAnnouncement,
  type Announcement,
} from "../api";
import { TakeBackDialog } from "./TakeBackDialog";

interface AnnouncementListProps {
  announcements: Announcement[];
  onDone: (message: string) => void;
}

/** Every announcement in a box of its own, with who it is for and how many have seen it (§19). */
export function AnnouncementList({ announcements, onDone }: AnnouncementListProps) {
  const takeBack = useTakeBackAnnouncement();
  const [asked, setAsked] = useState<Announcement | null>(null);

  async function confirm(announcement: Announcement) {
    try {
      await takeBack.mutateAsync(announcement.id);
      setAsked(null);
      onDone(`اعلان «${announcement.title}» برداشته شد.`);
    } catch {
      // The box stays open and says why.
    }
  }

  return (
    <>
      <ul className="grid gap-3 md:grid-cols-2 xl:grid-cols-3" aria-label="فهرست اعلان‌ها">
        {announcements.map((announcement) => (
          <li
            key={announcement.id}
            className="flex min-w-0 flex-col gap-2 rounded-lg border border-s-[3px] tone-edge p-3"
          >
            <div className="flex items-start justify-between gap-2">
              <h3 className="min-w-0 font-bold wrap-anywhere">{announcement.title}</h3>
              <Badge variant={badgeVariants[announcement.state]} className="shrink-0">
                {announcementStateLabels[announcement.state]}
              </Badge>
            </div>
            <p className="text-sm leading-6 wrap-anywhere whitespace-pre-line">
              {announcement.text}
            </p>
            <dl className="mt-auto flex flex-wrap gap-x-4 gap-y-1 text-sm text-muted-foreground">
              <Fact label="برای">
                {announcement.memberId === null ? (
                  audienceText(announcement)
                ) : (
                  <Link
                    to={paths.member(announcement.memberId)}
                    className="underline underline-offset-4"
                  >
                    {announcement.memberFullName}
                  </Link>
                )}
              </Fact>
              <Fact label="آخرین روز">{formatDate(announcement.lastDay)}</Fact>
              {announcement.discountCode !== null && (
                <Fact label="کد تخفیف">
                  <bdi className="font-bold">{announcement.discountCode}</bdi>
                </Fact>
              )}
            </dl>
            <div className="flex min-h-8 items-center justify-between gap-2">
              <span className="flex items-center gap-1.5 text-sm">
                <Eye aria-hidden className="size-4 text-muted-foreground" />
                {Number(announcement.seenCount) === 0
                  ? "هنوز کسی ندیده است"
                  : `${toPersianDigits(announcement.seenCount)} نفر دیده‌اند`}
              </span>
              {announcement.state === "Shown" && (
                <Button
                  size="sm"
                  variant="ghost"
                  className={cn(
                    stateEdge.destructive,
                    "hover:bg-destructive/10 hover:text-destructive",
                  )}
                  aria-label={`برداشتن اعلان ${announcement.title}`}
                  onClick={() => {
                    takeBack.reset();
                    setAsked(announcement);
                  }}
                >
                  برداشتن
                </Button>
              )}
            </div>
          </li>
        ))}
      </ul>
      <TakeBackDialog
        announcement={asked}
        pending={takeBack.isPending}
        error={takeBack.isError ? errorMessage(takeBack.error) : null}
        onConfirm={() => asked !== null && void confirm(asked)}
        onCancel={() => setAsked(null)}
      />
    </>
  );
}

function Fact({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex gap-1">
      <dt>{label}:</dt>
      <dd className="text-foreground">{children}</dd>
    </div>
  );
}

const badgeVariants = {
  Shown: "success",
  Ended: "secondary",
  TakenBack: "destructive",
} as const satisfies Record<Announcement["state"], string>;
