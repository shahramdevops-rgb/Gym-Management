import { useState } from "react";
import { Link } from "react-router";

import { paths } from "@/app/paths";
import { Alert } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { stateEdge } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { formatDate, formatMoney, toPersianDigits } from "@/lib/format";
import { cn } from "@/lib/utils";

import {
  discountStateLabels,
  discountText,
  useSetDiscountCodeStopped,
  type DiscountCode,
} from "../api";

interface DiscountCodesTableProps {
  codes: DiscountCode[];
  onDone: (message: string) => void;
}

/** Every code the Owner made, with how often it was used and what it has taken off (§3 *Discount codes*). */
export function DiscountCodesTable({ codes, onDone }: DiscountCodesTableProps) {
  const setStopped = useSetDiscountCodeStopped();
  const [error, setError] = useState<string | null>(null);

  async function change(code: DiscountCode, stopped: boolean) {
    setError(null);
    try {
      const { state } = await setStopped.mutateAsync({ id: code.id, stopped });
      onDone(changedText(code.code, state));
    } catch (problem) {
      setError(errorMessage(problem));
    }
  }

  return (
    <div className="space-y-3">
      {error !== null && <Alert variant="destructive">{error}</Alert>}
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>کد</TableHead>
            <TableHead>تخفیف</TableHead>
            <TableHead>آخرین روز</TableHead>
            <TableHead>استفاده</TableHead>
            <TableHead>جمع تخفیف</TableHead>
            <TableHead>برای</TableHead>
            <TableHead>وضعیت</TableHead>
            <TableHead>عملیات</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {codes.map((code) => (
            <TableRow key={code.id}>
              <TableCell className="tone-row-edge font-bold">
                <bdi>{code.code}</bdi>
              </TableCell>
              <TableCell label="تخفیف">{discountText(code)}</TableCell>
              <TableCell label="آخرین روز">{formatDate(code.lastDay)}</TableCell>
              <TableCell label="استفاده">
                {code.maxUses === null
                  ? toPersianDigits(code.uses)
                  : `${toPersianDigits(code.uses)} از ${toPersianDigits(code.maxUses)}`}
              </TableCell>
              <TableCell label="جمع تخفیف">{formatMoney(code.totalDiscount)}</TableCell>
              <TableCell label="برای">
                {code.memberId === null ? (
                  "همهٔ اعضا"
                ) : (
                  <Link to={paths.member(code.memberId)} className="underline underline-offset-4">
                    {code.memberFullName}
                  </Link>
                )}
              </TableCell>
              <TableCell label="وضعیت">
                <Badge variant={badgeVariants[code.state]}>{discountStateLabels[code.state]}</Badge>
              </TableCell>
              <TableCell>
                {code.state === "Stopped" ? (
                  <Button
                    size="sm"
                    variant="ghost"
                    className={cn(stateEdge.success, "hover:bg-success/10 hover:text-success-ink")}
                    aria-label={`فعال کردن کد ${code.code}`}
                    disabled={setStopped.isPending}
                    onClick={() => void change(code, false)}
                  >
                    فعال کردن
                  </Button>
                ) : (
                  // One past its last day has nothing left to stop. One used up may come back to life by
                  // itself, when a plan sold with it is cancelled.
                  code.state !== "Expired" && (
                    <Button
                      size="sm"
                      variant="ghost"
                      className={cn(
                        stateEdge.destructive,
                        "hover:bg-destructive/10 hover:text-destructive",
                      )}
                      aria-label={`توقف کد ${code.code}`}
                      disabled={setStopped.isPending}
                      onClick={() => void change(code, true)}
                    >
                      توقف
                    </Button>
                  )
                )}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </div>
  );
}

/** What became of it, from the server's answer: one started again may have ended while it was stopped. */
function changedText(code: string, state: DiscountCode["state"]): string {
  switch (state) {
    case "Stopped":
      return `کد ${code} متوقف شد.`;
    case "Active":
      return `کد ${code} دوباره فعال شد.`;
    case "Expired":
      return `کد ${code} دیگر متوقف نیست، ولی مهلتش گذشته است و کار نمی‌کند.`;
    case "UsedUp":
      return `کد ${code} دیگر متوقف نیست، ولی ظرفیتش پر است.`;
  }
}

const badgeVariants = {
  Active: "success",
  Stopped: "destructive",
  Expired: "secondary",
  UsedUp: "secondary",
} as const satisfies Record<DiscountCode["state"], string>;
