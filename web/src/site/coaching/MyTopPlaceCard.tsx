import { Trophy } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";

import { useMyTopPlaces, useSeeMyTopPlaces } from "./api";
import { topPlaceSentence } from "./topPlaces";

/**
 * «شاگرد برتر ماه» at the top of an active member's home (BUSINESS_RULES.md §15 *The month's top
 * students*, roadmap 15.7t): the month just over, when they were among their trainer's top three,
 * told on the next month's first night. In the app only, no SMS; one «دیدم» for all the card shows,
 * and 30 days at most, as «خبر مربی». Nothing shows while it loads, when there is nothing to tell,
 * or when it cannot be read.
 */
export function MyTopPlaceCard() {
  const places = useMyTopPlaces();
  const see = useSeeMyTopPlaces();
  const items = places.data?.items ?? [];

  if (items.length === 0) {
    return null;
  }

  return (
    <Card accent={false} className="gap-3 border-warning/40 shadow-raised">
      <CardHeader>
        <CardTitle role="heading" aria-level={2} className="flex items-center gap-2">
          <Trophy aria-hidden className="size-5 text-warning-ink" />
          شاگرد برتر ماه
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        <ul aria-label="شاگرد برتر ماه" className="space-y-2">
          {items.map((item) => (
            <li key={item.id} className="rounded-lg border p-2 text-sm">
              {topPlaceSentence(item)}
            </li>
          ))}
        </ul>
        {see.isError && <Alert variant="destructive">{errorMessage(see.error)}</Alert>}
        <Button
          variant="outline"
          className="w-full"
          disabled={see.isPending}
          onClick={() => see.mutate(items.map((item) => item.id))}
        >
          دیدم
        </Button>
      </CardContent>
    </Card>
  );
}
