import { useIsMutating, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { api } from "@/lib/api/client";
import type { components } from "@/lib/api/schema";

/** A trainer as «مربیان» shows them, with every period oldest first (BUSINESS_RULES.md §15). */
export type Trainer = components["schemas"]["TrainerResponse"];

export type TrainerPeriod = components["schemas"]["TrainerPeriodResponse"];

/** The form's values; the four after the phone are the card the members see, `null` when left empty. */
export interface TrainerInput {
  fullName: string;
  phoneNumber: string;
  title: string | null;
  specialty: string | null;
  experienceYears: number | null;
  certificates: string | null;
}

/**
 * A trainer photo's address, stopped trainers' too (BUSINESS_RULES.md §15 *A trainer's card*); an id
 * never gets other bytes, so the browser keeps it. `small` (480 px) is the list's copy.
 */
export function trainerPhotoUrl(photoId: string, size: "small" | "large"): string {
  return `/api/trainers/photos/${photoId}/${size}`;
}

const trainersQueryKey = ["trainers"] as const;

/** Names the photo's two changes, so `useTrainerPhotoSaving` can tell one is under way. */
const trainerPhotoMutationKey = ["trainers", "photo"] as const;

/** Every trainer, the active ones first: a gym has a handful, so there are no pages. */
export function useTrainers() {
  return useQuery({
    queryKey: trainersQueryKey,
    queryFn: async () => {
      const { data, error } = await api.GET("/api/trainers");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Every change to a trainer refreshes the list, so a box never shows stale state. */
function useTrainerMutation<TArgs>(
  request: (args: TArgs) => Promise<Trainer>,
  mutationKey?: typeof trainerPhotoMutationKey,
) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationKey,
    mutationFn: request,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: trainersQueryKey }),
  });
}

export function useCreateTrainer() {
  return useTrainerMutation(async (body: TrainerInput) => {
    const { data, error } = await api.POST("/api/trainers", { body });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** Sends the version the form was opened with, so an edit over someone else's is refused. */
export function useUpdateTrainer() {
  return useTrainerMutation(
    async ({
      id,
      version,
      ...input
    }: TrainerInput & { id: string; version: Trainer["version"] }) => {
      const { data, error } = await api.PUT("/api/trainers/{id}", {
        params: { path: { id } },
        body: { ...input, version },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  );
}

/** One photo as `multipart/form-data` with the field `file`, in place of the one before it. */
export function useSetTrainerPhoto() {
  return useTrainerMutation(async ({ id, file }: { id: string; file: File }) => {
    const form = new FormData();
    form.append("file", file);
    const { data, error } = await api.POST("/api/trainers/{id}/photo", {
      params: { path: { id } },
      // The form goes as it is; the browser writes its multipart boundary.
      body: form as never,
      bodySerializer: (body: unknown) => body as FormData,
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  }, trainerPhotoMutationKey);
}

export function useRemoveTrainerPhoto() {
  return useTrainerMutation(async (id: string) => {
    const { data, error } = await api.DELETE("/api/trainers/{id}/photo", {
      params: { path: { id } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  }, trainerPhotoMutationKey);
}

/**
 * A photo is on its way to the server or being removed. The form around it waits: closed or saved
 * meanwhile, the photo's failure would reach nobody, and «ذخیره» would send the version from before it.
 */
export function useTrainerPhotoSaving(): boolean {
  return useIsMutating({ mutationKey: trainerPhotoMutationKey }) > 0;
}

/** «پایان مربی‌گری» or «شروع دوباره»: the open period ends today, or a new one starts today. */
export function useSetTrainerActive() {
  return useTrainerMutation(async ({ id, active }: { id: string; active: boolean }) => {
    const options = { params: { path: { id } } };
    const { data, error } = active
      ? await api.POST("/api/trainers/{id}/restart", options)
      : await api.POST("/api/trainers/{id}/stop", options);
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}
