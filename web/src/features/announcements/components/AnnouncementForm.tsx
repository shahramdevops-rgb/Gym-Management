import { useState } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";

import { FormField, JalaliDateField, SelectField, TextareaField } from "@/components/FormField";
import { NewBadge } from "@/components/NewBadge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { discountText, type DiscountCode } from "@/features/discounts/api";
import { MemberFilter } from "@/features/history/components/MemberFilter";
import { codeSmsNewUntil, useSmsSettings } from "@/features/sms/api";
import { isSmsHour } from "@/features/sms/broadcastText";
import { toneButton } from "@/lib/edges";
import { errorMessage } from "@/lib/errors";
import { formatDate } from "@/lib/format";
import { applyServerErrors, withPersianDigits, zodResolver } from "@/lib/forms";

import {
  announcementAudienceLabels,
  useCreateAnnouncement,
  useWorkingDiscountCodes,
  type Announcement,
} from "../api";
import { announcementSchema, emptyAnnouncementValues, toInput } from "../schemas";

const codeFields = {
  "Announcements.TitleRequired": "title",
  "Announcements.TitleTooLong": "title",
  "Announcements.TextRequired": "text",
  "Announcements.TextTooLong": "text",
  "Announcements.AudienceInvalid": "audience",
  "Announcements.EndedWithinDaysInvalid": "endedWithinDays",
  "Announcements.MemberRequired": "memberId",
  "Announcements.LastDayInPast": "lastDay",
  "Announcements.LastDayAfterCode": "lastDay",
  "Announcements.CodeIsOneMembers": "discountCodeId",
  "Discounts.CodeNotFound": "discountCodeId",
  "Discounts.Stopped": "discountCodeId",
  "Discounts.Expired": "discountCodeId",
  "Members.NotFound": "memberId",
  "Members.Inactive": "memberId",
} as const;

interface AnnouncementFormProps {
  /** @param sms Set when the Owner also wants an SMS (roadmap 17.10), with the code the announcement has. */
  onDone: (announcement: Announcement, sms: { code: DiscountCode | null } | null) => void;
  onCancel: () => void;
}

/**
 * A new announcement (BUSINESS_RULES.md §19). Nothing of it is changed afterwards, since some have already
 * read it; it is taken back, and another is written.
 */
export function AnnouncementForm({ onDone, onCancel }: AnnouncementFormProps) {
  const create = useCreateAnnouncement();
  const codes = useWorkingDiscountCodes();
  const form = useForm({
    resolver: zodResolver(announcementSchema),
    defaultValues: emptyAnnouncementValues,
  });
  const audience = useWatch({ control: form.control, name: "audience" });
  const [alsoSms, setAlsoSms] = useState(false);
  const noSms = useWhyNoSms();

  /** A code brings its own limits: the announcement ends with it, and one member's is for them alone. */
  function chooseCode(id: string) {
    form.setValue("discountCodeId", id, { shouldValidate: form.formState.isSubmitted });
    const code = codes.data?.find((found) => found.id === id);
    if (code === undefined) {
      return;
    }

    const lastDay = form.getValues("lastDay");
    if (lastDay === "" || lastDay > code.lastDay) {
      form.setValue("lastDay", code.lastDay, { shouldValidate: true });
    }
    if (code.memberId !== null) {
      form.setValue("audience", "OneMember");
      form.setValue("memberId", code.memberId, { shouldValidate: true });
    }
  }

  const submit = form.handleSubmit(async (values) => {
    try {
      const announcement = await create.mutateAsync(toInput(values));
      const code = codes.data?.find((found) => found.id === values.discountCodeId) ?? null;
      onDone(announcement, alsoSms && noSms === null ? { code } : null);
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;

  return (
    <form className="space-y-4" onSubmit={submit} noValidate>
      {errors.root?.server !== undefined && (
        <Alert variant="destructive">{errors.root.server.message}</Alert>
      )}
      {codes.isError && (
        <Alert variant="destructive">کدهای تخفیف خوانده نشد: {errorMessage(codes.error)}</Alert>
      )}

      <div className="max-w-xl space-y-4">
        <FormField
          label="عنوان"
          autoComplete="off"
          placeholder="تخفیف شب یلدا"
          error={errors.title?.message}
          {...form.register("title")}
        />
        <TextareaField
          label="متن"
          rows={4}
          error={errors.text?.message}
          {...form.register("text")}
        />
      </div>

      <div className="flex flex-wrap items-start gap-3">
        <div className="w-full sm:w-44">
          <SelectField
            label="برای چه کسانی؟"
            error={errors.audience?.message}
            {...form.register("audience")}
          >
            {Object.entries(announcementAudienceLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </SelectField>
        </div>
        {audience === "PlanEnded" && (
          <div className="w-full sm:w-44">
            <FormField
              label="در چند روز اخیر؟"
              dir="ltr"
              inputMode="numeric"
              autoComplete="off"
              error={errors.endedWithinDays?.message}
              {...withPersianDigits(form.register("endedWithinDays"))}
            />
          </div>
        )}
        {audience === "OneMember" && (
          <div className="w-full space-y-2 sm:w-72">
            <Controller
              control={form.control}
              name="memberId"
              render={({ field }) => (
                <MemberFilter
                  label="کدام عضو؟"
                  everyone={false}
                  memberId={field.value === "" ? undefined : field.value}
                  onChange={(id) =>
                    form.setValue("memberId", id ?? "", {
                      shouldValidate: form.formState.isSubmitted,
                    })
                  }
                />
              )}
            />
            {errors.memberId !== undefined && (
              <p className="text-sm text-destructive">{errors.memberId.message}</p>
            )}
          </div>
        )}
        <div className="w-full sm:w-72">
          <Controller
            control={form.control}
            name="lastDay"
            render={({ field }) => (
              <JalaliDateField
                label="آخرین روز نمایش"
                error={errors.lastDay?.message}
                value={field.value}
                onChange={field.onChange}
                onBlur={field.onBlur}
              />
            )}
          />
        </div>
        <div className="w-full sm:w-72">
          <Controller
            control={form.control}
            name="discountCodeId"
            render={({ field }) => (
              <SelectField
                label="کد تخفیف (اختیاری)"
                error={errors.discountCodeId?.message}
                name={field.name}
                value={field.value}
                onChange={(event) => chooseCode(event.target.value)}
                onBlur={field.onBlur}
              >
                <option value="">بدون کد</option>
                {codes.data?.map((code) => (
                  <option key={code.id} value={code.id}>
                    {/* A Persian word after the letters, or the numbers would jump before them. */}
                    {`${code.code} با ${discountText(code)}، تا ${formatDate(code.lastDay)}`}
                    {code.memberFullName !== null && `، فقط ${code.memberFullName}`}
                  </option>
                ))}
              </SelectField>
            )}
          />
        </div>
      </div>

      <div className="space-y-1">
        <label className="flex w-fit cursor-pointer items-center gap-2 text-sm has-disabled:cursor-not-allowed has-disabled:text-muted-foreground">
          <input
            type="checkbox"
            className="size-4 accent-primary"
            checked={alsoSms && noSms === null}
            disabled={noSms !== null}
            onChange={(event) => setAlsoSms(event.target.checked)}
          />
          با پیامک هم خبر بده
          <NewBadge until={codeSmsNewUntil} />
        </label>
        <p className="text-xs leading-6 text-muted-foreground">
          {noSms !== null && noSms !== ""
            ? noSms
            : "بعد از گذاشتن اعلان، متن پیامک، تعداد گیرندگان و هزینه را می‌بینید و تأیید می‌کنید."}
        </p>
      </div>

      <p className="text-xs leading-6 text-muted-foreground">
        اعلان در اپ باشگاه دیده می‌شود. بعد از ساختن عوض نمی‌شود؛ هر وقت بخواهید آن را برمی‌دارید.
      </p>

      <div className="flex gap-2">
        <Button
          type="submit"
          size="sm"
          variant="ghost"
          className={toneButton}
          disabled={isSubmitting}
        >
          گذاشتن اعلان
        </Button>
        <Button type="button" size="sm" variant="ghost" onClick={onCancel}>
          انصراف
        </Button>
      </div>
    </form>
  );
}

/** Why an SMS cannot go out now, in words; empty until the settings are read, null when it can. */
function useWhyNoSms(): string | null {
  const settings = useSmsSettings();

  if (settings.isPending) {
    return "";
  }
  if (settings.isError) {
    return "تنظیمات پیامک خوانده نشد؛ اعلان بدون پیامک گذاشته می‌شود.";
  }
  if (!settings.data.enabled || !settings.data.broadcast.enabled) {
    return "پیامک گروهی در «تنظیمات پیامک» خاموش است.";
  }

  return isSmsHour() ? null : "پیامک فقط بین ساعت ۸ تا ۲۲ فرستاده می‌شود.";
}
