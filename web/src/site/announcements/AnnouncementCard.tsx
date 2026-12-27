import { Megaphone } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatDate } from "@/lib/format";
import { cn } from "@/lib/utils";

import { AnnouncementCode } from "./AnnouncementCode";
import { useSeeMyAnnouncements, type MyAnnouncement } from "./api";

/**
 * One announcement whole: its title, its day, its text and its code (BUSINESS_RULES.md §19). A new one
 * stands out and asks for «دیدم»; the home shows it until then, and «اعلان‌ها» keeps it after.
 */
export function AnnouncementCard({ announcement }: { announcement: MyAnnouncement }) {
  const see = useSeeMyAnnouncements();
  const { id, title, text, on, isNew, discountCode } = announcement;

  return (
    <Card
      accent={false}
      className={cn("gap-4 shadow-raised", isNew && "border-2 border-primary/50")}
    >
      <CardHeader className="gap-3">
        <div className="flex items-center justify-between gap-2 text-sm text-muted-foreground">
          <span className="flex items-center gap-2">
            <Megaphone aria-hidden className={cn("size-5", isNew && "text-primary")} />
            {isNew && <Badge>تازه</Badge>}
          </span>
          {formatDate(on)}
        </div>
        <CardTitle role="heading" aria-level={2} className="text-xl wrap-anywhere">
          {title}
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-4">
        <p className="leading-8 wrap-anywhere whitespace-pre-line">{text}</p>
        {discountCode !== null && <AnnouncementCode code={discountCode} />}
        {see.isError && <Alert variant="destructive">{errorMessage(see.error)}</Alert>}
        {isNew && (
          <Button
            variant="outline"
            className="w-full"
            aria-label={`دیدم: ${title}`}
            disabled={see.isPending}
            onClick={() => see.mutate([id])}
          >
            دیدم
          </Button>
        )}
      </CardContent>
    </Card>
  );
}
