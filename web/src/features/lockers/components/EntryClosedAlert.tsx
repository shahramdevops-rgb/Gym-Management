import { Alert } from "@/components/ui/alert";
import { formatLastEntry, weekdayLabels, type Weekday } from "@/features/settings/lastEntry";

interface EntryClosedAlertProps {
  /** Today's last entry, which has passed (`entryClosedSince`). */
  closed: { weekday: Weekday; time: string };
  /** One line, for the top of the map; the full box is what a free locker's box shows. */
  short?: boolean;
}

/**
 * The red box that says entry is closed for today (BUSINESS_RULES.md §7 *Last entry*, roadmap
 * 6.5.40): on the map once the time has passed, and in place of the member search when a free
 * locker or «ورود بدون کمد» is clicked. Asked by the developer: a red box whose sentences say
 * plainly that no one comes in, and that everything else is open.
 */
export function EntryClosedAlert({ closed, short = false }: EntryClosedAlertProps) {
  const time = formatLastEntry(closed.time);

  if (short) {
    return (
      <Alert variant="destructive">
        <strong>ورود بسته است:</strong> آخرین ورود امروز ساعت {time} بود. خروج و تسویه باز است.
      </Alert>
    );
  }

  return (
    <Alert variant="destructive" className="text-base">
      <div className="space-y-2">
        <p className="font-bold">ورود بسته است</p>
        <p>
          آخرین ورود امروز ({weekdayLabels[closed.weekday]}) ساعت {time} بود. از این ساعت تا پایان
          امروز هیچ ورودی ثبت نمی‌شود: نه ورود عادی، نه فقط هوازی و نه مهمان.
        </p>
        <p>خروج، تسویه، بوفه، هوازی و بقیهٔ کارها مثل همیشه باز است.</p>
      </div>
    </Alert>
  );
}
