import { Plus } from "lucide-react";
import { useState } from "react";
import { useSearchParams } from "react-router";

import { PageHero } from "@/components/PageHero";
import { Pager } from "@/components/Pager";
import { EmptyState, LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import type { DiscountCode } from "@/features/discounts/api";
import type { Broadcast } from "@/features/sms/api";
import { BroadcastSentAlert } from "@/features/sms/components/BroadcastSentAlert";
import { SmsBroadcastDialog } from "@/features/sms/components/SmsBroadcastDialog";
import { toneAction } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { toPersianDigits } from "@/lib/format";
import { pageFromParams } from "@/lib/searchParams";

import { useAnnouncements, type Announcement } from "../api";
import { AnnouncementForm } from "../components/AnnouncementForm";
import { AnnouncementList } from "../components/AnnouncementList";
import { announcementSmsText } from "../smsText";

/**
 * «اعلان‌ها» (BUSINESS_RULES.md §19, roadmap 17.9): the Owner tells the members something in their app,
 * sees how many have read it, and takes one back. Owner only.
 */
export function AnnouncementsPage() {
  const [params, setParams] = useSearchParams();
  const page = pageFromParams(params);
  const [notice, setNotice] = useState<string | null>(null);
  const [adding, setAdding] = useState(false);
  // The one just made, while its SMS is being written (roadmap 17.10), and that SMS once sent.
  const [texting, setTexting] = useState<{
    announcement: Announcement;
    code: DiscountCode | null;
  } | null>(null);
  const [texted, setTexted] = useState<Broadcast | null>(null);
  const announcements = useAnnouncements(page);

  return (
    <div className="space-y-6">
      <PageHero
        title="اعلان‌ها"
        actions={
          !adding && (
            <Button
              variant="ghost"
              className={toneAction}
              onClick={() => {
                setNotice(null);
                setTexted(null);
                setAdding(true);
              }}
            >
              <Plus aria-hidden />
              اعلان جدید
            </Button>
          )
        }
      />

      {adding && (
        <Card edge>
          <CardHeader>
            <CardTitle>اعلان جدید</CardTitle>
          </CardHeader>
          <CardContent>
            <AnnouncementForm
              onDone={(announcement, sms) => {
                setAdding(false);
                setNotice(
                  `اعلان «${announcement.title}» گذاشته شد و از همین حالا در اپ باشگاه دیده می‌شود.`,
                );
                setTexting(sms === null ? null : { announcement, code: sms.code });
                setParams({}, { replace: true });
              }}
              onCancel={() => setAdding(false)}
            />
          </CardContent>
        </Card>
      )}

      <Card edge>
        <CardHeader>
          <CardTitle>
            فهرست اعلان‌ها
            {announcements.isSuccess && (
              <span className="ms-2 text-sm font-normal text-muted-foreground">
                ({toPersianDigits(announcements.data.totalCount)})
              </span>
            )}
          </CardTitle>
        </CardHeader>
        <CardContent className="space-y-4">
          {notice !== null && (
            <Alert variant="success" role="status">
              {notice}
            </Alert>
          )}
          {texted !== null && <BroadcastSentAlert broadcast={texted} />}
          {announcements.isPending && <LoadingState />}
          {announcements.isError && (
            <Alert variant="destructive">{errorMessage(announcements.error)}</Alert>
          )}
          {announcements.isSuccess && announcements.data.items.length === 0 && (
            <EmptyState>هنوز اعلانی گذاشته نشده است.</EmptyState>
          )}
          {announcements.isSuccess && announcements.data.items.length > 0 && (
            <>
              <AnnouncementList
                announcements={announcements.data.items}
                onDone={(message) => {
                  setNotice(message);
                  setTexted(null);
                }}
              />
              <Pager
                page={page}
                pageCount={announcements.data.pageCount}
                onPageChange={(next) => setParams(next > 1 ? { page: String(next) } : {})}
              />
            </>
          )}
        </CardContent>
      </Card>

      {texting !== null && (
        <SmsBroadcastDialog
          title={`پیامک اعلان «${texting.announcement.title}»`}
          description="اعلان گذاشته شد. این متن را به همان گروه بفرستید، یا پنجره را ببندید تا پیامکی نرود."
          text={announcementSmsText(texting.announcement, texting.code)}
          code={texting.code ?? undefined}
          group={{
            audience: texting.announcement.audience,
            endedWithinDays:
              texting.announcement.endedWithinDays === null
                ? null
                : Number(texting.announcement.endedWithinDays),
            memberId: texting.announcement.memberId,
          }}
          onClose={() => setTexting(null)}
          onSent={(broadcast) => {
            setTexting(null);
            setTexted(broadcast);
          }}
        />
      )}
    </div>
  );
}
