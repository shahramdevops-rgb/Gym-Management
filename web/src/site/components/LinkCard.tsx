import { ChevronLeft } from "lucide-react";
import type { ReactNode } from "react";
import { Link } from "react-router";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { toPersianDigits } from "@/lib/format";

/**
 * A card that opens a page: its title, with a count once it is known, and an arrow. The trainer's
 * «شاگردان من (n)» and «شاگردان غیرفعال (n)» (15.4b, 15.7p), and, for a trainer who is also a
 * member, «اشتراک و سوابق من» (15.7r) at the foot of the home.
 */
export function LinkCard({
  to,
  title,
  count,
  children,
}: {
  to: string;
  title: string;
  count?: number;
  children?: ReactNode;
}) {
  const withCount = count === undefined ? title : `${title} (${toPersianDigits(count)})`;

  return (
    <Link
      to={to}
      aria-label={withCount}
      className="block rounded-xl focus-visible:ring-[3px] focus-visible:ring-ring/30 focus-visible:outline-none"
    >
      <Card accent={false} className="gap-1 shadow-raised transition-colors hover:bg-muted/40">
        <CardHeader className="flex flex-row items-center justify-between">
          <CardTitle role="heading" aria-level={2}>
            {title}
            {count !== undefined && (
              <span className="font-normal text-muted-foreground"> ({toPersianDigits(count)})</span>
            )}
          </CardTitle>
          <ChevronLeft aria-hidden className="size-5 text-muted-foreground" />
        </CardHeader>
        {children !== undefined && children !== false && <CardContent>{children}</CardContent>}
      </Card>
    </Link>
  );
}
