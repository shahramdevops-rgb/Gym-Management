import { ImagePlus } from "lucide-react";
import { useId, useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { errorMessage } from "@/lib/errors";
import { cn } from "@/lib/utils";

import { useRemoveTrainerPhoto, useSetTrainerPhoto, type Trainer } from "../api";
import { TrainerPhoto } from "./TrainerPhoto";

/** The API's limit (IImageProcessor.MaxUploadBytes), checked here too so a big file is refused at once. */
const maxBytes = 10 * 1024 * 1024;

/**
 * The trainer's photo in the form (BUSINESS_RULES.md §15 *A trainer's card*). Choosing one saves it at
 * once, as the shop's photos do, and shows it from the server: the panel's security policy lets no
 * picture show that did not come from it. On a phone the browser offers the camera or the gallery.
 *
 * `onSaved` hands the trainer back with their new `version`, which the form needs to save after it.
 */
export function TrainerPhotoField({
  trainer,
  onSaved,
}: {
  trainer: Trainer;
  onSaved: (trainer: Trainer) => void;
}) {
  const setPhoto = useSetTrainerPhoto();
  const removePhoto = useRemoveTrainerPhoto();
  const inputId = useId();
  const [problem, setProblem] = useState<string | null>(null);
  const busy = setPhoto.isPending || removePhoto.isPending;

  async function save(change: () => Promise<Trainer>) {
    setProblem(null);
    try {
      onSaved(await change());
    } catch (failure) {
      setProblem(errorMessage(failure));
    }
  }

  function upload(file: File) {
    if (file.size > maxBytes) {
      setProblem(errorMessage({ code: "Photos.TooLarge" }));
      return;
    }
    void save(() => setPhoto.mutateAsync({ id: trainer.id, file }));
  }

  return (
    <div className="space-y-2">
      <div className="flex items-center gap-3">
        <TrainerPhoto trainer={trainer} />
        <div className="space-y-2">
          <div className="flex flex-wrap gap-2">
            <input
              id={inputId}
              type="file"
              accept="image/jpeg,image/png,image/webp"
              className="peer sr-only"
              disabled={busy}
              onChange={(event) => {
                const file = event.target.files?.[0];
                event.target.value = "";
                if (file !== undefined) {
                  upload(file);
                }
              }}
            />
            <label
              htmlFor={inputId}
              className={cn(
                "inline-flex min-h-9 cursor-pointer items-center gap-2 rounded-md border px-3 text-sm font-medium",
                "peer-focus-visible:ring-[3px] peer-focus-visible:ring-ring/30 hover:bg-accent",
                busy && "pointer-events-none opacity-50",
              )}
            >
              <ImagePlus aria-hidden className="size-4" />
              {trainer.photo === null ? "انتخاب عکس" : "تغییر عکس"}
            </label>
            {trainer.photo !== null && (
              <Button
                type="button"
                size="sm"
                variant="ghost"
                className="text-destructive hover:bg-destructive/10 hover:text-destructive"
                disabled={busy}
                onClick={() => void save(() => removePhoto.mutateAsync(trainer.id))}
              >
                حذف عکس
              </Button>
            )}
          </div>
          <p className="text-xs text-muted-foreground" role={busy ? "status" : undefined}>
            {busy ? "در حال ذخیرهٔ عکس…" : "عکس همان لحظه ذخیره می‌شود؛ تا ۱۰ مگابایت."}
          </p>
        </div>
      </div>
      {problem !== null && <Alert variant="destructive">{problem}</Alert>}
    </div>
  );
}
