import { Plus } from "lucide-react";
import { useState } from "react";
import { useSearchParams } from "react-router";

import { PageHero } from "@/components/PageHero";
import { Pager } from "@/components/Pager";
import { EmptyState, LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { toneAction } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { toPersianDigits } from "@/lib/format";
import { pageFromParams } from "@/lib/searchParams";

import { useAnnouncements } from "../api";
import { AnnouncementForm } from "../components/AnnouncementForm";
import { AnnouncementList } from "../components/AnnouncementList";

/**
 * «اعلان‌ها» (BUSINESS_RULES.md §19, roadmap 17.9): the Owner tells the members something in their app,
 * sees how many have read it, and takes one back. Owner only.
 */
export function AnnouncementsPage() {
  const [params, setParams] = useSearchParams();
  const page = pageFromParams(params);
  const [notice, setNotice] = useState<string | null>(null);
  const [adding, setAdding] = useState(false);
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
              onDone={(announcement) => {
                setAdding(false);
                setNotice(
                  `اعلان «${announcement.title}» گذاشته شد و از همین حالا در اپ باشگاه دیده می‌شود.`,
                );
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
          {announcements.isPending && <LoadingState />}
          {announcements.isError && (
            <Alert variant="destructive">{errorMessage(announcements.error)}</Alert>
          )}
          {announcements.isSuccess && announcements.data.items.length === 0 && (
            <EmptyState>هنوز اعلانی گذاشته نشده است.</EmptyState>
          )}
          {announcements.isSuccess && announcements.data.items.length > 0 && (
            <>
              <AnnouncementList announcements={announcements.data.items} onDone={setNotice} />
              <Pager
                page={page}
                pageCount={announcements.data.pageCount}
                onPageChange={(next) => setParams(next > 1 ? { page: String(next) } : {})}
              />
            </>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
