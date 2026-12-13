import { useState, type ReactNode } from "react";
import { Controller, useForm, useWatch, type UseFormReturn } from "react-hook-form";

import { NewBadge } from "@/components/NewBadge";
import { OnSwitch } from "@/components/OnSwitch";
import { SaveRow, StaleAlert, type SaveNotice } from "@/components/SaveRow";
import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { selectClassName } from "@/components/ui/selectBox";
import { errorMessage } from "@/lib/errors";
import { toPersianDigits } from "@/lib/format";
import { applyServerErrors, useUnchanged, zodResolver } from "@/lib/forms";
import { cn } from "@/lib/utils";

import { useLastEntry, useUpdateLastEntry, type LastEntry, type LastEntryInput } from "../api";
import {
  hourAndMinute,
  lastEntryHours,
  lastEntryMinutes,
  lastEntryNewUntil,
  weekdayLabels,
  weekdays,
  type Weekday,
} from "../lastEntry";
import { lastEntrySchema, type LastEntryDayValues, type LastEntryValues } from "../schemas";

const changedConcurrently = "LastEntry.ChangedConcurrently";
const titleId = "last-entry-title";

function isCode(problem: unknown, code: string): boolean {
  return (
    typeof problem === "object" && problem !== null && "code" in problem && problem.code === code
  );
}

/** A day as the form holds it: off with no hour chosen yet, or on at the saved time. */
function dayValues(time: string | null): LastEntryDayValues {
  if (time === null) {
    return { on: false, hour: "", minute: "00" };
  }

  const [hour = "", minute = "00"] = hourAndMinute(time).split(":");
  return { on: true, hour, minute };
}

/** The request these values make: what a save sends, and what "nothing changed" compares. */
function toInput(values: LastEntryValues, version: LastEntry["version"]): LastEntryInput {
  const time = (day: LastEntryDayValues) => (day.on ? `${day.hour}:${day.minute}:00` : null);

  return {
    saturday: time(values.saturday),
    sunday: time(values.sunday),
    monday: time(values.monday),
    tuesday: time(values.tuesday),
    wednesday: time(values.wednesday),
    thursday: time(values.thursday),
    friday: time(values.friday),
    version,
  };
}

/**
 * Owner only, on the settings screen (roadmap 6.5.40): the last entry of each day, Saturday first
 * (BUSINESS_RULES.md §7 *Last entry*). Each day has its switch; turned on, its hour (12 to 22) and
 * minute (steps of five) are chosen, and «ذخیره» saves all seven together and says so beside it.
 *
 * Filled from one `version` and sent back with it, like the prices: if someone saved meanwhile,
 * the card says so and offers to load their times.
 */
export function LastEntryCard() {
  const lastEntry = useLastEntry();
  const [stale, setStale] = useState(false);
  const [reloading, setReloading] = useState(false);
  // Held here, not in the form: a save changes the version, which rebuilds the form below.
  const [notice, setNotice] = useState<SaveNotice>(null);

  async function reload() {
    setReloading(true);
    await lastEntry.refetch();
    setReloading(false);
    setStale(false);
  }

  return (
    <Card role="region" aria-labelledby={titleId}>
      <CardHeader>
        <CardTitle id={titleId} className="flex items-center gap-2">
          آخرین ورود
          <NewBadge until={lastEntryNewUntil} />
        </CardTitle>
        <CardDescription>
          آخرین ورود هر روز همین ساعت است؛ بعد از آن تا پایان همان روز هیچ ورودی ثبت نمی‌شود (نه
          ورود عادی، نه فقط هوازی، نه مهمان)، ولی خروج، تسویه، بوفه، هوازی و بقیهٔ کارها مثل همیشه
          باز است. روزی که خاموش است محدودیتی ندارد.
        </CardDescription>
      </CardHeader>
      <CardContent>
        {lastEntry.isPending ? (
          <LoadingState />
        ) : lastEntry.isError ? (
          <Alert variant="destructive">{errorMessage(lastEntry.error)}</Alert>
        ) : (
          // Keyed by version, so fresh times rebuild the form with their values.
          <LastEntryForm
            key={String(lastEntry.data.version)}
            current={lastEntry.data}
            notice={notice}
            onNotice={setNotice}
            onStale={() => setStale(true)}
            stale={
              stale ? (
                <StaleAlert
                  code={changedConcurrently}
                  reloading={reloading}
                  onReload={() => void reload()}
                />
              ) : undefined
            }
          />
        )}
      </CardContent>
    </Card>
  );
}

interface LastEntryFormProps {
  current: LastEntry;
  notice: SaveNotice;
  onNotice: (notice: SaveNotice) => void;
  onStale: () => void;
  stale: ReactNode;
}

/**
 * «ذخیره» is always enabled; pressed with the times as they were, it sends nothing and says so
 * beside the button, like every edit form (roadmap 13.2c). Any change clears the line.
 */
function LastEntryForm({ current, notice, onNotice, onStale, stale }: LastEntryFormProps) {
  const updateLastEntry = useUpdateLastEntry();
  const defaultValues: LastEntryValues = {
    saturday: dayValues(current.saturday),
    sunday: dayValues(current.sunday),
    monday: dayValues(current.monday),
    tuesday: dayValues(current.tuesday),
    wednesday: dayValues(current.wednesday),
    thursday: dayValues(current.thursday),
    friday: dayValues(current.friday),
  };
  const isUnchanged = useUnchanged(() => toInput(defaultValues, current.version));
  const form = useForm<LastEntryValues>({ resolver: zodResolver(lastEntrySchema), defaultValues });

  const submit = form.handleSubmit(async (values) => {
    const input = toInput(values, current.version);
    if (isUnchanged(input)) {
      onNotice("unchanged");
      return;
    }

    onNotice(null);
    try {
      await updateLastEntry.mutateAsync(input);
      onNotice("saved");
    } catch (problem) {
      if (isCode(problem, changedConcurrently)) {
        onStale();
        return;
      }
      applyServerErrors(problem, form.setError);
    }
  });

  const { isSubmitting } = form.formState;

  return (
    // Every box is a native select or checkbox, and their change events bubble up to here.
    <form className="grid gap-4" onSubmit={submit} onChange={() => onNotice(null)} noValidate>
      <div className="grid w-fit gap-2">
        {weekdays.map((day) => (
          <DayRow key={day} day={day} form={form} />
        ))}
      </div>

      <SaveRow error={form.formState.errors.root?.server?.message} notice={notice} stale={stale}>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting ? "در حال ذخیره…" : "ذخیره"}
        </Button>
      </SaveRow>
    </form>
  );
}

/**
 * One day: its name, its switch, and the hour and minute boxes while it is on. Off, the boxes give
 * way to «بدون محدودیت», which is what off means; their values are kept for when it is on again.
 */
function DayRow({ day, form }: { day: Weekday; form: UseFormReturn<LastEntryValues> }) {
  const label = weekdayLabels[day];
  const on = useWatch({ control: form.control, name: `${day}.on` });
  const errors = form.formState.errors[day];
  const error = errors?.hour?.message ?? errors?.minute?.message ?? errors?.message;

  return (
    <div className="space-y-1">
      {/* Narrower on a phone, where the full widths ran the hour box off a 390px screen. */}
      <div className="flex min-h-9 items-center gap-2 max-lg:gap-1.5">
        <span className="w-20 shrink-0 font-medium max-lg:w-16">{label}</span>
        <Controller
          control={form.control}
          name={`${day}.on`}
          render={({ field }) => (
            <OnSwitch
              name={field.name}
              aria-label={`${label} روشن`}
              checked={field.value}
              onChange={(event) => field.onChange(event.target.checked)}
              onBlur={field.onBlur}
            />
          )}
        />
        {on ? (
          // Hour then minute, left to right as a clock reads, even in a right-to-left row.
          <div dir="ltr" className="flex items-center gap-1">
            <select
              aria-label={`ساعت ${label}`}
              aria-invalid={errors?.hour !== undefined}
              className={cn(selectClassName, "w-20 max-lg:w-16 max-lg:px-2")}
              {...form.register(`${day}.hour`)}
            >
              <option value="" disabled>
                ساعت
              </option>
              {lastEntryHours.map((hour) => (
                <option key={hour} value={hour}>
                  {toPersianDigits(hour)}
                </option>
              ))}
            </select>
            <span aria-hidden className="font-bold">
              :
            </span>
            <select
              aria-label={`دقیقه ${label}`}
              className={cn(selectClassName, "w-20 max-lg:w-16 max-lg:px-2")}
              {...form.register(`${day}.minute`)}
            >
              {lastEntryMinutes.map((minute) => (
                <option key={minute} value={minute}>
                  {toPersianDigits(minute)}
                </option>
              ))}
            </select>
          </div>
        ) : (
          <span className="text-sm text-muted-foreground">بدون محدودیت</span>
        )}
      </div>
      {error !== undefined && <p className="text-sm text-destructive">{error}</p>}
    </div>
  );
}
