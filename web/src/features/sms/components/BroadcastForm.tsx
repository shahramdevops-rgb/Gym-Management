import { useState, type KeyboardEvent } from "react";

import { FormField, TextareaField } from "@/components/FormField";
import { NewBadge } from "@/components/NewBadge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import type { DiscountCode } from "@/features/discounts/api";
import { MemberFilter } from "@/features/history/components/MemberFilter";
import { useMember } from "@/features/members/api";
import { parseWholeNumber } from "@/features/subscriptions/schemas";
import { errorMessage, errorMessages } from "@/lib/errors";
import { formatMoney, toPersianDigits } from "@/lib/format";
import { normalizeDigits } from "@/lib/normalize";

import {
  codeSmsNewUntil,
  isWholeGroup,
  useBroadcastGroup,
  usePreviewBroadcast,
  useSendBroadcast,
  useSmsCredit,
  type Broadcast,
  type BroadcastAudience,
  type BroadcastGroup,
  type BroadcastPreview,
} from "../api";
import {
  broadcastMaxParts,
  broadcastMaxTextLength,
  broadcastMessage,
  normalizeBroadcastText,
  smsParts,
} from "../broadcastText";
import { broadcastAudienceLabels, broadcastGroupText } from "../labels";
import { SmsPreview } from "./SmsPreview";

const audiences: readonly BroadcastAudience[] = [
  "ActiveMembers",
  "MembersWithUsablePlan",
  "PlanEnded",
  "OneMember",
];

/** The groups 17.10 added. */
const newAudiences: readonly BroadcastAudience[] = ["PlanEnded", "OneMember"];

const audienceNotes: Record<BroadcastAudience, string> = {
  ActiveMembers: "هر عضو فعال، با پلن یا بدون پلن.",
  MembersWithUsablePlan:
    "اعضای فعالی که امروز پلن قابل‌استفاده دارند (نه فریز، نه تمام‌شده، نه پلنِ بعدی).",
  PlanEnded: "اعضای فعالی که پلنشان در این چند روز تمام شده و پلن دیگری ندارند.",
  OneMember: "فقط همان عضوی که انتخاب می‌کنید.",
};

/** As an announcement's own group of the same name (§19). */
const defaultEndedWithinDays = "۹۰";
const maxEndedWithinDays = 3650;

interface BroadcastFormProps {
  /** All SMS or the broadcast is off in the saved settings: nothing can be sent. */
  off: boolean;
  /** The discount code the text brings (task 17.10): whoever has used it gets nothing. */
  code?: DiscountCode;
  /** A text to begin with, which the Owner may change like their own. */
  initialText?: string;
  initialGroup?: BroadcastGroup;
  onSent: (broadcast: Broadcast) => void;
}

/**
 * A new broadcast (BUSINESS_RULES.md §10 *The broadcast*): the group, the Owner's text with its
 * characters and parts counted as they type, then a confirmation with the figures before anything
 * is sent. The counter uses the longest first name in the group, as the send will.
 */
export function BroadcastForm({
  off,
  code,
  initialText = "",
  initialGroup,
  onSent,
}: BroadcastFormProps) {
  const ownersOnly = code?.memberId ?? null;
  const [audience, setAudience] = useState<BroadcastAudience>(
    ownersOnly !== null ? "OneMember" : (initialGroup?.audience ?? "ActiveMembers"),
  );
  const [days, setDays] = useState(
    initialGroup?.endedWithinDays == null
      ? defaultEndedWithinDays
      : toPersianDigits(initialGroup.endedWithinDays),
  );
  const [memberId, setMemberId] = useState(ownersOnly ?? initialGroup?.memberId ?? null);
  const [text, setText] = useState(initialText);
  const [preview, setPreview] = useState<BroadcastPreview | null>(null);
  const previewing = usePreviewBroadcast();
  const sending = useSendBroadcast();

  /** The group a choice stands for, with only what that one needs. */
  function groupOf(value: BroadcastAudience): BroadcastGroup {
    return {
      audience: value,
      endedWithinDays: value === "PlanEnded" ? parseEndedWithinDays(days) : null,
      memberId: value === "OneMember" ? memberId : null,
    };
  }

  const group = groupOf(audience);
  // A one-member code comes with its member's name; anyone else picked here is asked for.
  const chosen = useMember(group.memberId ?? "", {
    enabled: group.memberId !== null && ownersOnly === null,
  });
  const codeId = code?.id ?? null;
  const figures = useBroadcastGroup(group, codeId);
  const longestName = figures.data?.longestFirstName ?? "";
  const normalized = normalizeBroadcastText(text);
  const maxLength = broadcastMaxTextLength(longestName);
  const parts = smsParts(broadcastMessage(longestName, normalized));
  const tooLong = parts > broadcastMaxParts;
  const empty = figures.data !== undefined && Number(figures.data.recipients) === 0;
  const input = { ...group, text: normalized, discountCodeId: codeId };

  function review() {
    previewing.mutate(input, { onSuccess: (found) => setPreview(found) });
  }

  function send() {
    sending.mutate(input, {
      onSuccess: (broadcast) => {
        setPreview(null);
        setText("");
        onSent(broadcast);
      },
    });
  }

  return (
    <div className="space-y-4">
      {off && (
        <Alert role="status">
          پیامک گروهی خاموش است. برای فرستادن، «همهٔ پیامک‌ها» و همین کارت را روشن و ذخیره کنید.
        </Alert>
      )}

      {ownersOnly !== null ? (
        <p className="text-sm">
          گیرنده: <span className="font-medium">{code?.memberFullName}</span>
          <span className="text-muted-foreground"> (این کد فقط برای خود اوست)</span>
        </p>
      ) : (
        <fieldset className="space-y-3" onKeyDown={keepEnterHere}>
          <legend className="text-sm font-medium">گیرندگان</legend>
          <div className="flex flex-wrap gap-x-6 gap-y-2">
            {audiences.map((value) => (
              <GroupChoice
                key={value}
                group={groupOf(value)}
                codeId={codeId}
                checked={audience === value}
                onChoose={() => setAudience(value)}
              />
            ))}
          </div>
          {audience === "PlanEnded" && (
            <div className="w-full sm:w-44">
              <FormField
                label="در چند روز اخیر؟"
                dir="ltr"
                inputMode="numeric"
                autoComplete="off"
                value={days}
                error={
                  group.endedWithinDays === null
                    ? errorMessages["Sms.BroadcastEndedWithinDaysInvalid"]
                    : undefined
                }
                onChange={(event) => setDays(toPersianDigits(event.target.value))}
              />
            </div>
          )}
          {audience === "OneMember" && (
            <div className="w-full sm:w-72">
              <MemberFilter
                label="کدام عضو؟"
                everyone={false}
                memberId={memberId ?? undefined}
                onChange={(id) => setMemberId(id ?? null)}
              />
            </div>
          )}
          <p className="text-sm text-muted-foreground">
            {audienceNotes[audience]}
            {code !== undefined && " هر کس این کد را استفاده کرده باشد، پیامک نمی‌گیرد."}
          </p>
        </fieldset>
      )}

      <div className="space-y-1">
        <TextareaField
          label="متن پیامک"
          rows={4}
          value={text}
          error={tooLong ? "متن بلند است: پیامک هر عضو باید در ۳ بخش جا شود." : undefined}
          onChange={(event) => setText(event.target.value)}
        />
        <p className="text-sm text-muted-foreground" aria-live="polite">
          {toPersianDigits(normalized.length)} از {toPersianDigits(Math.max(0, maxLength))} نویسه ·{" "}
          {toPersianDigits(parts)} بخش
        </p>
        <p className="text-sm text-muted-foreground">
          نام کوچک هر عضو در ابتدا («… عزیز،») و «لغو11» در انتها خودکار اضافه می‌شود. هر بخش جدا
          هزینه دارد.
        </p>
      </div>

      {empty && <Alert role="status">{emptyText(audience, code !== undefined)}</Alert>}
      {code !== undefined && (
        <CodeNotes code={code} text={normalized} recipients={figures.data?.recipients} />
      )}
      {figures.isError && <Alert variant="destructive">{errorMessage(figures.error)}</Alert>}
      {previewing.isError && <Alert variant="destructive">{errorMessage(previewing.error)}</Alert>}

      {/* Drawn with the group's longest first name: the message the parts are counted on. */}
      <SmsPreview
        text={
          normalized.length === 0 ? (
            <span className="text-muted-foreground">پیامک، همان‌طور که به گوشی می‌رسد.</span>
          ) : (
            broadcastMessage(longestName || "علی", normalized)
          )
        }
        caption={`${toPersianDigits(parts)} بخش از ${toPersianDigits(broadcastMaxParts)} · با بلندترین نام کوچک این گروه`}
      />

      {/* type="button": the card sits inside the settings form, which this must not save. */}
      <Button
        type="button"
        disabled={
          off ||
          empty ||
          !isWholeGroup(group) ||
          normalized.length === 0 ||
          tooLong ||
          previewing.isPending
        }
        onClick={review}
      >
        {previewing.isPending ? "در حال بررسی…" : "بررسی و ارسال"}
      </Button>

      {preview !== null && (
        <Dialog
          open
          onOpenChange={(open) => {
            if (!open && !sending.isPending) {
              setPreview(null);
              sending.reset();
            }
          }}
        >
          <DialogContent onOpenAutoFocus={(event) => event.preventDefault()}>
            <BroadcastConfirm
              group={broadcastGroupText({
                ...group,
                memberFullName: chosen.data?.fullName ?? code?.memberFullName ?? null,
              })}
              preview={preview}
              pending={sending.isPending}
              error={sending.isError ? errorMessage(sending.error) : null}
              onConfirm={send}
              onCancel={() => {
                setPreview(null);
                sending.reset();
              }}
            />
          </DialogContent>
        </Dialog>
      )}
    </div>
  );
}

function parseEndedWithinDays(typed: string): number | null {
  const days = parseWholeNumber(typed);

  return days !== null && days >= 1 && days <= maxEndedWithinDays ? days : null;
}

/** The card sits inside the settings form, and Enter in one of these boxes would save the settings. */
function keepEnterHere(event: KeyboardEvent) {
  if (event.key === "Enter" && event.target instanceof HTMLInputElement) {
    event.preventDefault();
  }
}

interface GroupChoiceProps {
  group: BroadcastGroup;
  codeId: string | null;
  checked: boolean;
  onChoose: () => void;
}

/** One group to choose, with how many are in it once that can be known. */
function GroupChoice({ group, codeId, checked, onChoose }: GroupChoiceProps) {
  const figures = useBroadcastGroup(group, codeId);

  return (
    <label className="flex cursor-pointer items-center gap-2 text-sm">
      <input
        type="radio"
        name="audience"
        className="size-4 accent-primary"
        checked={checked}
        onChange={onChoose}
      />
      {broadcastAudienceLabels[group.audience]}
      {figures.data !== undefined && (
        <span className="text-muted-foreground">
          ({toPersianDigits(figures.data.recipients)} نفر)
        </span>
      )}
      {newAudiences.includes(group.audience) && <NewBadge until={codeSmsNewUntil} />}
    </label>
  );
}

/** Why nobody would get it. One member's own reasons are the two that can stand in the way. */
function emptyText(audience: BroadcastAudience, withCode: boolean): string {
  if (audience === "OneMember") {
    return withCode
      ? "پیامکی فرستاده نمی‌شود: این عضو غیرفعال است یا کد را قبلاً استفاده کرده است."
      : "این عضو غیرفعال است؛ پیامکی به او فرستاده نمی‌شود.";
  }

  return withCode ? "در این گروه کسی نیست که کد را استفاده نکرده باشد." : "در این گروه کسی نیست.";
}

interface CodeNotesProps {
  code: DiscountCode;
  text: string;
  recipients: string | number | undefined;
}

/** What the Owner may have missed about the code; neither stops the send. */
function CodeNotes({ code, text, recipients }: CodeNotesProps) {
  const left = code.maxUses === null ? null : Number(code.maxUses) - Number(code.uses);
  const tooFew = left !== null && recipients !== undefined && left < Number(recipients);
  const missing =
    text.length > 0 && !normalizeDigits(text).toUpperCase().includes(code.code.toUpperCase());

  return (
    <>
      {tooFew && (
        <Alert role="status">
          این کد فقط برای {toPersianDigits(left)} نفر دیگر جا دارد، ولی پیامک به{" "}
          {toPersianDigits(recipients)} نفر می‌رود.
        </Alert>
      )}
      {missing && (
        <Alert role="status">
          کد <bdi>{code.code}</bdi> در متن نیست.
        </Alert>
      )}
    </>
  );
}

interface BroadcastConfirmProps {
  /** The group in words. */
  group: string;
  preview: BroadcastPreview;
  pending: boolean;
  error: string | null;
  onConfirm: () => void;
  onCancel: () => void;
}

/** The figures before anything is paid for: who, how many parts, about how much, and the message. */
function BroadcastConfirm({
  group,
  preview,
  pending,
  error,
  onConfirm,
  onCancel,
}: BroadcastConfirmProps) {
  const credit = useSmsCredit();

  return (
    <>
      <DialogHeader>
        <DialogTitle>فرستادن پیامک گروهی</DialogTitle>
        <DialogDescription>
          به {toPersianDigits(preview.recipients)} نفر ({group}) فرستاده می‌شود.
        </DialogDescription>
      </DialogHeader>

      <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
        <dt className="text-muted-foreground">کل بخش‌ها</dt>
        <dd>{toPersianDigits(preview.totalParts)}</dd>
        <dt className="text-muted-foreground">هزینه</dt>
        <dd>
          {preview.estimatedCostToman === null
            ? "برآورد نمی‌شود: هنوز پیامکی با هزینه فرستاده نشده"
            : `حدود ${formatMoney(preview.estimatedCostToman)}`}
        </dd>
        {credit.isSuccess && credit.data.remainingToman !== null && (
          <>
            <dt className="text-muted-foreground">اعتبار پنل</dt>
            <dd>{formatMoney(credit.data.remainingToman)}</dd>
          </>
        )}
      </dl>

      <div className="space-y-1">
        <p className="text-sm text-muted-foreground">
          بلندترین پیامک ({toPersianDigits(preview.longestMessageParts)} بخش):
        </p>
        <p
          className="rounded-md border bg-muted/30 p-3 text-sm whitespace-pre-wrap"
          aria-label="نمونهٔ پیامک"
        >
          {preview.sampleText}
        </p>
      </div>

      {error !== null && <Alert variant="destructive">{error}</Alert>}

      <div className="flex flex-wrap gap-2">
        <Button type="button" disabled={pending} onClick={onConfirm}>
          {pending ? "در حال ارسال…" : "بله، بفرست"}
        </Button>
        <Button type="button" variant="outline" disabled={pending} onClick={onCancel}>
          بازگشت
        </Button>
      </div>
    </>
  );
}
