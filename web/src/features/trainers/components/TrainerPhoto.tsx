import { UserRound } from "lucide-react";

import { cn } from "@/lib/utils";

import { trainerPhotoUrl, type Trainer } from "../api";

/**
 * A trainer's photo as a small upright box, on their box in «مربیان» and in the form. Without a
 * photo, a plain figure holds the same place, so the boxes of a row line up. Decorative: the name is
 * always beside it.
 */
export function TrainerPhoto({ trainer, className }: { trainer: Trainer; className?: string }) {
  return (
    <div
      className={cn(
        "grid h-28 w-22 shrink-0 place-items-center overflow-hidden rounded-lg border bg-muted",
        className,
      )}
    >
      {trainer.photo === null ? (
        <UserRound aria-hidden className="size-8 text-muted-foreground/60" />
      ) : (
        <img
          src={trainerPhotoUrl(trainer.photo.id, "small")}
          alt=""
          width={Number(trainer.photo.width)}
          height={Number(trainer.photo.height)}
          className="size-full object-cover"
        />
      )}
    </div>
  );
}
