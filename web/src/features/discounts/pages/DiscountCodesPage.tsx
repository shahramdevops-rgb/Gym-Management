import { Plus } from "lucide-react";
import { useState } from "react";
import { useSearchParams } from "react-router";

import { PageHero } from "@/components/PageHero";
import { Pager } from "@/components/Pager";
import { EmptyState, LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import type { Broadcast } from "@/features/sms/api";
import { BroadcastSentAlert } from "@/features/sms/components/BroadcastSentAlert";
import { toneAction } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { toPersianDigits } from "@/lib/format";
import { pageFromParams } from "@/lib/searchParams";

import { useDiscountCodes } from "../api";
import { DiscountCodeForm } from "../components/DiscountCodeForm";
import { DiscountCodesTable } from "../components/DiscountCodesTable";

/**
 * «کدهای تخفیف» (BUSINESS_RULES.md §3 *Discount codes*, roadmap 17.8): the Owner makes a code, sees what
 * became of each, and stops one. Owner only: the desk types a code and never sees the list.
 */
export function DiscountCodesPage() {
  const [params, setParams] = useSearchParams();
  const page = pageFromParams(params);
  const [notice, setNotice] = useState<string | null>(null);
  const [texted, setTexted] = useState<Broadcast | null>(null);
  const [adding, setAdding] = useState(false);
  const codes = useDiscountCodes(page);

  /** One answer at a time: what was done last. */
  function say(message: string | null, broadcast: Broadcast | null = null) {
    setNotice(message);
    setTexted(broadcast);
  }

  return (
    <div className="space-y-6">
      <PageHero
        title="کدهای تخفیف"
        actions={
          !adding && (
            <Button
              variant="ghost"
              className={toneAction}
              onClick={() => {
                say(null);
                setAdding(true);
              }}
            >
              <Plus aria-hidden />
              کد جدید
            </Button>
          )
        }
      />

      {adding && (
        <Card edge>
          <CardHeader>
            <CardTitle>کد جدید</CardTitle>
          </CardHeader>
          <CardContent>
            <DiscountCodeForm
              onDone={(code) => {
                setAdding(false);
                say(
                  `کد ${code.code} ساخته شد و از همین حالا کار می‌کند. با «ارسال پیامک» خبرش را به اعضا بدهید.`,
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
            فهرست کدها
            {codes.isSuccess && (
              <span className="ms-2 text-sm font-normal text-muted-foreground">
                ({toPersianDigits(codes.data.totalCount)})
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
          {codes.isPending && <LoadingState />}
          {codes.isError && <Alert variant="destructive">{errorMessage(codes.error)}</Alert>}
          {codes.isSuccess && codes.data.items.length === 0 && (
            <EmptyState>هنوز کد تخفیفی ساخته نشده است.</EmptyState>
          )}
          {codes.isSuccess && codes.data.items.length > 0 && (
            <>
              <DiscountCodesTable
                codes={codes.data.items}
                onDone={say}
                onTexted={(broadcast) => say(null, broadcast)}
              />
              <Pager
                page={page}
                pageCount={codes.data.pageCount}
                onPageChange={(next) => setParams(next > 1 ? { page: String(next) } : {})}
              />
            </>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
