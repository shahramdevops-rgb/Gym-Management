import { Link } from "react-router";

import { toPersianDigits } from "@/lib/format";

import { sitePaths } from "../paths";
import { useTrainerChoices } from "./api";
import { TrainerPhoto } from "./TrainerPhoto";

/**
 * The gym's trainers with their photos, inside «مربی من» of a member who has none (BUSINESS_RULES.md
 * §15 *A trainer's card*): they are seen on the home itself, before «انتخاب مربی» is pressed. A tap
 * opens the trainer's own page, which has everything and the button to pick them. Their years show,
 * not their number of students: side by side it would send everyone to the busier one (the developer,
 * 1405/10/03); it is on each one's own page.
 *
 * Only an extra: while the list loads, or when it cannot be read, nothing shows here and the card
 * keeps its button, whose page says what went wrong.
 */
export function GymTrainers() {
  const trainers = useTrainerChoices();

  if (trainers.data === undefined || trainers.data.length === 0) {
    return null;
  }

  return (
    <ul aria-label="مربیان باشگاه" className="grid grid-cols-2 gap-3">
      {trainers.data.map((trainer) => (
        <li key={trainer.trainerId}>
          <Link
            to={sitePaths.trainer(trainer.trainerId)}
            className="block space-y-2 rounded-lg focus-visible:ring-[3px] focus-visible:ring-ring/30 focus-visible:outline-none"
          >
            <TrainerPhoto photoId={trainer.photoId} className="aspect-4/5 h-auto w-full" />
            <span className="block">
              <span className="block font-semibold">{trainer.fullName}</span>
              {trainer.title !== null && (
                <span className="block text-sm text-muted-foreground">{trainer.title}</span>
              )}
              {trainer.experienceYears !== null && (
                <span className="block text-sm text-muted-foreground">
                  {toPersianDigits(trainer.experienceYears)} سال سابقه
                </span>
              )}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}
