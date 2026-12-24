import { UserRound } from "lucide-react";

import { cn } from "@/lib/utils";

import { trainerPhotoUrl } from "./trainerCard";

/**
 * A trainer's photo as a small upright box, beside their name (BUSINESS_RULES.md §15 *A trainer's
 * card*). Without a photo, a plain figure holds the same place, so a list's names line up.
 * Decorative: the name is always beside it.
 */
export function TrainerPhoto({
  photoId,
  className,
}: {
  photoId: string | null;
  className?: string;
}) {
  return (
    <div
      className={cn(
        "grid h-24 w-19 shrink-0 place-items-center overflow-hidden rounded-lg border bg-muted",
        className,
      )}
    >
      {photoId === null ? (
        <UserRound aria-hidden className="size-7 text-muted-foreground/60" />
      ) : (
        <img src={trainerPhotoUrl(photoId, "small")} alt="" className="size-full object-cover" />
      )}
    </div>
  );
}
