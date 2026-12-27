import { Check, Copy } from "lucide-react";
import { useState } from "react";
import { Link } from "react-router";

import { Button } from "@/components/ui/button";
import { errorMessage } from "@/lib/errors";
import { formatDate, formatMoney, toPersianDigits } from "@/lib/format";

import { sitePaths } from "../paths";
import { usePlanOffer } from "../purchases/api";
import type { MyAnnouncementCode } from "./api";

/** What a code takes off: «۲۰٪» or «۱۰۰٬۰۰۰ تومان». */
function discountText(code: MyAnnouncementCode): string {
  return code.kind === "Percent" ? `${toPersianDigits(code.value)}٪` : formatMoney(code.value);
}

/**
 * An announcement's discount code (BUSINESS_RULES.md §19): the letters to copy, and the way to the buying
 * page with them typed while the member can buy there. One that no longer works for them says why instead.
 */
export function AnnouncementCode({ code }: { code: MyAnnouncementCode }) {
  if (code.refusal !== null) {
    return (
      <p className="rounded-lg border p-3 text-sm text-muted-foreground">
        {errorMessage({ code: code.refusal })}
      </p>
    );
  }

  return (
    <div className="space-y-3 rounded-lg border border-success/50 bg-success/10 p-3">
      <div className="flex items-center justify-between gap-3">
        <div className="min-w-0 space-y-1">
          <p className="text-sm">
            کد {discountText(code)} تخفیف، تا {formatDate(code.lastDay)}
          </p>
          {/* A long press takes the whole of it, where «کپی» cannot reach the clipboard. */}
          <p className="font-bold tracking-wider wrap-anywhere select-all">
            <bdi>{code.code}</bdi>
          </p>
        </div>
        <CopyButton text={code.code} />
      </div>
      <WhereToUseIt code={code.code} />
    </div>
  );
}

function CopyButton({ text }: { text: string }) {
  const [outcome, setOutcome] = useState<"copied" | "failed" | null>(null);

  async function copy() {
    try {
      // Missing on an insecure address, and refused by some browsers inside other apps.
      await navigator.clipboard.writeText(text);
      setOutcome("copied");
    } catch {
      setOutcome("failed");
    }
  }

  return (
    <div className="shrink-0 space-y-1 text-center">
      <Button variant="outline" size="sm" onClick={() => void copy()}>
        {outcome === "copied" ? <Check aria-hidden /> : <Copy aria-hidden />}
        کپی
      </Button>
      <p role="status" className="text-xs text-muted-foreground">
        {outcome === "copied" && "کپی شد"}
        {outcome === "failed" && "کپی نشد"}
      </p>
    </div>
  );
}

/** Nothing until the gym has said whether this member can buy here. */
function WhereToUseIt({ code }: { code: string }) {
  const offer = usePlanOffer();

  if (offer.data?.refusal === null) {
    return (
      <Button asChild className="w-full">
        <Link to={sitePaths.buyWithCode(code)}>خرید با این کد</Link>
      </Button>
    );
  }

  return (
    !offer.isPending && (
      <p className="text-sm text-muted-foreground">
        برای استفاده از این کد، هنگام خرید پلن آن را به پذیرش باشگاه بگویید.
      </p>
    )
  );
}
