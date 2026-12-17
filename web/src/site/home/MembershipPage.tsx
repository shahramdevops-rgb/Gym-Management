import { ArrowRight } from "lucide-react";
import { Link, Navigate } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { errorMessage } from "@/lib/errors";

import { useSiteMe } from "../auth/api";
import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { MemberCards } from "./MemberCards";

/**
 * «اشتراک و سوابق من» (roadmap 15.7r): a trainer who is also a member, with one phone, finds their
 * member's area here, opened from the foot of their home, so the home is for coaching (the
 * developer, 1405/09/25: «اپ مربی بیشتر برای مربی کردن هستش نه برای دیدن اشتراک»). Anyone who is not
 * a member goes home.
 */
export function MembershipPage() {
  const me = useSiteMe();

  if (me.data !== undefined && me.data.member === null) {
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
        <h1 className="text-xl font-bold">اشتراک و سوابق من</h1>
      </div>

      {me.data === undefined ? (
        me.isError ? (
          <Alert variant="destructive">{errorMessage(me.error)}</Alert>
        ) : (
          <LoadingState />
        )
      ) : (
        me.data.member !== null && (
          <MemberCards isActive={me.data.member.isActive} isTrainer={me.data.trainer !== null} />
        )
      )}
    </SiteFrame>
  );
}
