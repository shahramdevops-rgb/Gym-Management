import { useState } from "react";
import { useForm, useWatch } from "react-hook-form";

import { DialogSuccess } from "@/components/DialogSuccess";
import { FormField, TextareaField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { dialogActionsClassName } from "@/components/ui/dialogActions";
import { applyServerErrors, zodResolver } from "@/lib/forms";
import { toPersianDigits } from "@/lib/format";
import { normalizeDigits, normalizePersianText } from "@/lib/normalize";
import { cn } from "@/lib/utils";

import {
  useCreateTrainer,
  useTrainerPhotoSaving,
  useUpdateTrainer,
  type Trainer,
  type TrainerInput,
} from "../api";
import { trainerSchema, yearsOf, type TrainerValues } from "../schemas";
import { TrainerPhotoField } from "./TrainerPhotoField";

/**
 * Errors the API reports for the whole request that are really about one field: the phone needs
 * libphonenumber and its uniqueness the database, so only the handler can tell.
 */
const codeFields = {
  "Trainers.PhoneAlreadyExists": "phoneNumber",
  "Members.PhoneInvalid": "phoneNumber",
  "Members.PhoneNotMobile": "phoneNumber",
  "Members.PhoneNotIranian": "phoneNumber",
  "Members.PhoneRequired": "phoneNumber",
  "Trainers.FullNameRequired": "fullName",
  "Trainers.FullNameTooLong": "fullName",
  "Trainers.TitleTooLong": "title",
  "Trainers.SpecialtyTooLong": "specialty",
  "Trainers.ExperienceYearsOutOfRange": "experienceYears",
  "Trainers.CertificatesTooLong": "certificates",
} as const;

/** Values are normalized before they are sent, never while typing, as the member's form does. */
function toInput(values: TrainerValues): TrainerInput {
  return {
    fullName: normalizePersianText(values.fullName),
    phoneNumber: normalizeDigits(values.phoneNumber).trim(),
    title: textOrNull(values.title.trim()),
    specialty: textOrNull(values.specialty.trim()),
    experienceYears: yearsOf(values.experienceYears),
    certificates: textOrNull(values.certificates.trim()),
  };
}

const textOrNull = (text: string) => (text === "" ? null : text);

/**
 * A mobile's own ten digits (`9121234567`), whichever way it is written: the saved `+98912…`, a
 * typed `0912 …` or Persian digits. Only for the hint below; the server decides what the phone is.
 */
function lastTenDigits(phone: string): string {
  return normalizeDigits(phone).replace(/\D/g, "").slice(-10);
}

/**
 * The form's trainer once a photo is saved. A photo needs no version, so its answer may carry what
 * someone else changed since this form was opened. Its version is taken only when it does not:
 * otherwise «ذخیره» would put the form's older name, phone and texts over theirs. With the version
 * from before, the server refuses the save and says so.
 */
function withNewPhoto(known: Trainer, answer: Trainer): Trainer {
  const unchanged =
    answer.fullName === known.fullName &&
    answer.phoneNumber === known.phoneNumber &&
    answer.title === known.title &&
    answer.specialty === known.specialty &&
    answer.experienceYears === known.experienceYears &&
    answer.certificates === known.certificates;

  return unchanged ? answer : { ...known, photo: answer.photo };
}

interface TrainerFormDialogProps {
  open: boolean;
  /** The trainer being corrected; without one, a new trainer is made. */
  trainer?: Trainer;
  onClose: () => void;
}

/**
 * «افزودن مربی» and «ویرایش» (BUSINESS_RULES.md §15 *Trainers*, *A trainer's card*): a name and a
 * phone, then the card the members see in the app, every part of it optional. The trainer signs in
 * on the site with that phone. A new phone ends the old one's site sessions, so the form says so as
 * soon as the phone is changed.
 *
 * The photo needs a trainer to belong to, so for a new one it is asked for once they are saved. While
 * one is being saved the box neither closes (the ✕ and Escape included) nor saves.
 */
export function TrainerFormDialog({ open, trainer, onClose }: TrainerFormDialogProps) {
  const photoSaving = useTrainerPhotoSaving();

  return (
    <Dialog open={open} onOpenChange={(next) => !next && !photoSaving && onClose()}>
      {/* Mounted only while open, so every opening starts from the trainer's saved values. */}
      {open && <TrainerFormContent trainer={trainer} onClose={onClose} />}
    </Dialog>
  );
}

function TrainerFormContent({ trainer: opened, onClose }: Omit<TrainerFormDialogProps, "open">) {
  // The trainer as last saved: a new photo changes their version, which «ذخیره» then sends.
  const [trainer, setTrainer] = useState(opened);
  const create = useCreateTrainer();
  const update = useUpdateTrainer();
  const photoSaving = useTrainerPhotoSaving();
  const [saved, setSaved] = useState<Trainer | null>(null);

  const form = useForm<TrainerValues>({
    resolver: zodResolver(trainerSchema),
    defaultValues: {
      fullName: trainer?.fullName ?? "",
      phoneNumber: trainer?.phoneNumber ?? "",
      title: trainer?.title ?? "",
      specialty: trainer?.specialty ?? "",
      experienceYears: toPersianDigits(trainer?.experienceYears ?? ""),
      certificates: trainer?.certificates ?? "",
    },
  });

  const phoneNumber = useWatch({ control: form.control, name: "phoneNumber" });
  const phoneChanged =
    trainer !== undefined && lastTenDigits(phoneNumber) !== lastTenDigits(trainer.phoneNumber);

  const onSubmit = form.handleSubmit(async (values) => {
    try {
      const input = toInput(values);
      setSaved(
        trainer === undefined
          ? await create.mutateAsync(input)
          : await update.mutateAsync({ id: trainer.id, version: trainer.version, ...input }),
      );
    } catch (problem) {
      applyServerErrors(problem, form.setError, codeFields);
    }
  });

  const { errors, isSubmitting } = form.formState;

  if (saved !== null) {
    return (
      <DialogContent>
        <DialogSuccess
          title={opened === undefined ? "مربی ثبت شد" : "تغییرات مربی ذخیره شد"}
          description={
            opened === undefined
              ? `«${saved.fullName}» حالا می‌تواند با همین شماره موبایل وارد سایت شود. اگر عکسش را دارید، همین حالا بگذارید.`
              : saved.fullName
          }
          closeDisabled={photoSaving}
          onClose={onClose}
        >
          {opened === undefined && <TrainerPhotoField trainer={saved} onSaved={setSaved} />}
        </DialogSuccess>
      </DialogContent>
    );
  }

  return (
    <DialogContent fullScreenOnPhone>
      <DialogHeader>
        <DialogTitle>{trainer === undefined ? "افزودن مربی" : "ویرایش مربی"}</DialogTitle>
        <DialogDescription>
          مربی با همین شماره موبایل و کد پیامکی وارد سایت می‌شود.
        </DialogDescription>
      </DialogHeader>

      <form className="space-y-4" onSubmit={onSubmit} noValidate>
        {errors.root?.server !== undefined && (
          <Alert variant="destructive">{errors.root.server.message}</Alert>
        )}

        <FormField
          label="نام و نام خانوادگی"
          autoComplete="off"
          error={errors.fullName?.message}
          {...form.register("fullName")}
        />
        <div className="space-y-2">
          <FormField
            label="شماره موبایل"
            dir="ltr"
            inputMode="tel"
            autoComplete="off"
            placeholder="۰۹۱۲ ۱۲۳ ۴۵۶۷"
            error={errors.phoneNumber?.message}
            {...form.register("phoneNumber")}
          />
          {phoneChanged && (
            <p className="text-sm text-muted-foreground">
              با شمارهٔ تازه، مربی از سایت خارج می‌شود و باید با شمارهٔ تازه دوباره وارد شود.
            </p>
          )}
        </div>

        <fieldset className="space-y-4 border-t pt-4">
          <legend className="sr-only">کارت مربی در اپ و سایت</legend>
          <p className="text-sm text-muted-foreground">
            اعضا این‌ها را در اپ، روی کارت مربی می‌بینند. مربی‌ای که عکس دارد، با همین مشخصات در
            صفحهٔ عمومی سایت هم دیده می‌شود. هر کدام خالی بماند، نشان داده نمی‌شود.
          </p>
          {trainer !== undefined && (
            <TrainerPhotoField
              trainer={trainer}
              disabled={isSubmitting}
              onSaved={(answer) => setTrainer(withNewPhoto(trainer, answer))}
            />
          )}
          <div className="grid gap-4 sm:grid-cols-[1fr_7rem]">
            <FormField
              label="عنوان"
              autoComplete="off"
              placeholder="مثلاً مربی کلیستنیکس"
              error={errors.title?.message}
              {...form.register("title")}
            />
            <FormField
              label="سال سابقه"
              inputMode="numeric"
              autoComplete="off"
              placeholder="۸"
              error={errors.experienceYears?.message}
              {...form.register("experienceYears")}
            />
          </div>
          <TextareaField
            label="تخصص"
            rows={2}
            placeholder="مثلاً حجم، تفکیک و کاهش وزن"
            error={errors.specialty?.message}
            {...form.register("specialty")}
          />
          <TextareaField
            label="مدرک‌ها"
            rows={2}
            error={errors.certificates?.message}
            {...form.register("certificates")}
          />
        </fieldset>

        <div className={cn("flex flex-wrap gap-2", dialogActionsClassName)}>
          <Button type="submit" disabled={isSubmitting || photoSaving}>
            {isSubmitting ? "در حال ذخیره…" : trainer === undefined ? "ثبت مربی" : "ذخیره"}
          </Button>
          <Button
            type="button"
            variant="outline"
            disabled={isSubmitting || photoSaving}
            onClick={onClose}
          >
            انصراف
          </Button>
        </div>
      </form>
    </DialogContent>
  );
}
