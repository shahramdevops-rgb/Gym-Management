import { useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";

import type { components } from "@/lib/api/schema";

import { siteApi } from "../api/client";
import { siteMeQueryKey } from "../auth/api";

export type TrainerChoice = components["schemas"]["TrainerChoiceResponse"];
export type MyTrainer = components["schemas"]["MyTrainerResponse"];
export type Students = components["schemas"]["StudentsResponse"];
export type RenewalRequestItem = components["schemas"]["RenewalRequestResponse"];
export type CoachingNews = components["schemas"]["CoachingNewsResponse"];
export type CoachingNewsItem = components["schemas"]["CoachingNewsItemResponse"];

export const trainerChoicesQueryKey = ["site", "coaching", "trainers"] as const;
export const myTrainerQueryKey = ["site", "coaching", "my-trainer"] as const;
export const studentsQueryKey = ["site", "coaching", "students"] as const;
export const myCoachingNewsQueryKey = ["site", "coaching", "my-news"] as const;
export const studentNewsQueryKey = ["site", "coaching", "student-news"] as const;

/**
 * A refused change means the other side, the desk or the Owner changed something first: a request
 * answered meanwhile, a member deactivated, a trainer stopped. Both the list and «me» are read
 * again, so the screen shows what is true now under the error's message.
 */
function refreshAfterFailure(queryClient: QueryClient, key: readonly string[]) {
  void queryClient.invalidateQueries({ queryKey: key });
  void queryClient.invalidateQueries({ queryKey: siteMeQueryKey });
}

// ---- The member (BUSINESS_RULES.md §15 *A member and their trainer*) ----

/** The trainers a member can pick, each with their photo and title (14.1). */
export function useTrainerChoices() {
  return useQuery({
    queryKey: trainerChoicesQueryKey,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/trainers");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Whether the server answered with a 4xx, which asking again would not change. */
function isRefusal(error: unknown): boolean {
  const status =
    typeof error === "object" && error !== null && "status" in error
      ? Number(error.status)
      : Number.NaN;

  return status >= 400 && status < 500;
}

/** One trainer's card (§15 *A trainer's card*), read when their page opens. */
export function useTrainerCard(trainerId: string) {
  return useQuery({
    queryKey: [...trainerChoicesQueryKey, trainerId],
    // Someone who stopped being a trainer stays so: asking again only delays «پیدا نشد». A request
    // that was dropped on the way, or a server that stumbled, is worth asking once more.
    retry: (failureCount, error) => !isRefusal(error) && failureCount < 1,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/trainers/{trainerId}", {
        params: { path: { trainerId } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** «مربی من»: the trainer now and the request waiting, either, both or neither. */
export function useMyTrainer() {
  return useQuery({
    queryKey: myTrainerQueryKey,
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/my-trainer");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Every member action answers with «مربی من» as it is after it, which replaces the cached one. */
function useMyTrainerAction<TVariables>(send: (variables: TVariables) => Promise<MyTrainer>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: send,
    onSuccess: (myTrainer) => queryClient.setQueryData(myTrainerQueryKey, myTrainer),
    onError: () => refreshAfterFailure(queryClient, myTrainerQueryKey),
  });
}

/** «انتخاب این مربی»: a new request, which replaces one already waiting. */
export function useRequestTrainer() {
  return useMyTrainerAction(async (trainerId: string) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/my-trainer/request", {
      body: { trainerId },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «لغو» on the request waiting for an answer. */
export function useCancelTrainerRequest() {
  return useMyTrainerAction(async () => {
    const { data, error } = await siteApi.POST("/api/site/coaching/my-trainer/cancel-request");
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «پایان مربی‌گری»: the member ends the link, from today. */
export function useEndMyTrainer() {
  return useMyTrainerAction(async () => {
    const { data, error } = await siteApi.POST("/api/site/coaching/my-trainer/end");
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/**
 * «درخواست تمدید» (roadmap 15.7o): from the period's last days or after it is over. Asks nothing
 * first: it costs no SMS and can be taken back.
 */
export function useRequestRenewal() {
  return useMyTrainerAction(async () => {
    const { data, error } = await siteApi.POST("/api/site/coaching/my-trainer/renewal-request");
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «لغو درخواست» on the renewal request waiting for the trainer. */
export function useCancelRenewalRequest() {
  return useMyTrainerAction(async () => {
    const { data, error } = await siteApi.POST(
      "/api/site/coaching/my-trainer/renewal-request/cancel",
    );
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

// ---- The trainer ----

/** The requests waiting for this trainer, and «شاگردان من». */
export function useStudents() {
  return useQuery({
    queryKey: studentsQueryKey,
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/students");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** Every trainer action answers with the requests and students as they are after it. */
function useStudentsAction<TVariables = string>(
  send: (variables: TVariables) => Promise<Students>,
) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: send,
    onSuccess: (students) => queryClient.setQueryData(studentsQueryKey, students),
    onError: () => refreshAfterFailure(queryClient, studentsQueryKey),
  });
}

/**
 * «پذیرفتن»: the member becomes this trainer's student for the days typed (roadmap 15.7h), and
 * leaves their former trainer today.
 */
export function useAcceptTrainerRequest() {
  return useStudentsAction(async ({ requestId, days }: { requestId: string; days: number }) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/requests/{id}/accept", {
      params: { path: { id: requestId } },
      body: { days },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «رد کردن»: the member may ask again, this trainer too. */
export function useDeclineTrainerRequest() {
  return useStudentsAction(async (requestId) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/requests/{id}/decline", {
      params: { path: { id: requestId } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/**
 * «تمدید» on a student's «درخواست تمدید» (roadmap 15.7o): the days typed after the last day, or from
 * today once it is over, as «تمدید» on «برنامهٔ ثابت».
 */
export function useAcceptRenewalRequest() {
  return useStudentsAction(async ({ requestId, days }: { requestId: string; days: number }) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/renewal-requests/{id}/accept", {
      params: { path: { id: requestId } },
      body: { days },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «رد کردن» a renewal request: the student may ask again. */
export function useDeclineRenewalRequest() {
  return useStudentsAction(async (requestId) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/renewal-requests/{id}/decline", {
      params: { path: { id: requestId } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «پایان» for one student, from today. */
export function useEndStudent() {
  return useStudentsAction(async (memberId) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/students/{memberId}/end", {
      params: { path: { memberId } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/**
 * «به قبلی‌ها» (roadmap 15.7s): an inactive student goes to «شاگردان قبلی», the ones the trainer
 * feels will not renew. The link stays and the member is told nothing; it can be undone.
 */
export function useMoveStudentToPast() {
  return useStudentsAction(async (memberId) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/students/{memberId}/past", {
      params: { path: { memberId } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «بازگرداندن» (roadmap 15.7s): out of «شاگردان قبلی», back among «شاگردان غیرفعال». */
export function useBringStudentBack() {
  return useStudentsAction(async (memberId) => {
    const { data, error } = await siteApi.DELETE("/api/site/coaching/students/{memberId}/past", {
      params: { path: { memberId } },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

// ---- The news each side is told of (roadmap 15.4d) ----

/**
 * «دیدم» answers with the news as it is after it, which replaces the cached one; a refused press
 * reads it again.
 */
function useSeeNews(key: readonly string[], send: (ids: string[]) => Promise<CoachingNews>) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: send,
    onSuccess: (news) => queryClient.setQueryData(key, news),
    onError: () => void queryClient.invalidateQueries({ queryKey: key }),
  });
}

/** «خبر مربی»: the trainer's answers and the trainer ending the link, until «دیدم». */
export function useMyCoachingNews() {
  return useQuery({
    queryKey: myCoachingNewsQueryKey,
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/my-trainer/news");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** «دیدم» on «خبر مربی»: the items the card showed, so one that came after stays. */
export function useSeeMyCoachingNews() {
  return useSeeNews(myCoachingNewsQueryKey, async (ids) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/my-trainer/news/seen", {
      body: { ids },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

/** «خبر شاگردان»: the students who ended their link, until «دیدم». */
export function useStudentNews() {
  return useQuery({
    queryKey: studentNewsQueryKey,
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/students/news");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** «دیدم» on «خبر شاگردان». */
export function useSeeStudentNews() {
  return useSeeNews(studentNewsQueryKey, async (ids) => {
    const { data, error } = await siteApi.POST("/api/site/coaching/students/news/seen", {
      body: { ids },
    });
    if (error !== undefined) {
      throw error;
    }
    return data;
  });
}

// ---- «برترهای ماه» (roadmap 15.7t) ----

export type TopStudents = components["schemas"]["TopStudentsResponse"];
export type TopStudent = components["schemas"]["TopStudentResponse"];
export type MyTopPlaces = components["schemas"]["MyTopPlacesResponse"];
export type MyTopPlace = components["schemas"]["MyTopPlaceResponse"];

export const myTopPlacesQueryKey = ["site", "coaching", "my-top-places"] as const;

const topStudentsKey = (year: number, month: number) =>
  ["site", "coaching", "top-students", year, month] as const;

/**
 * The trainer's top three of a Jalali month (BUSINESS_RULES.md §15 *The month's top students*): the
 * month now worked out up to today, a month over as its students were told. Read only while the
 * filter is open, since only the open filter mounts it.
 */
export function useTopStudents(year: number, month: number) {
  return useQuery({
    queryKey: topStudentsKey(year, month),
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/top-students", {
        params: { query: { year, month } },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** «شاگرد برتر ماه» on the member's home: the months they were among a trainer's top three, until «دیدم». */
export function useMyTopPlaces() {
  return useQuery({
    queryKey: myTopPlacesQueryKey,
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const { data, error } = await siteApi.GET("/api/site/coaching/my-top-places");
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
  });
}

/** «دیدم» on «شاگرد برتر ماه»: answers with the card as it is after it. */
export function useSeeMyTopPlaces() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (ids: string[]) => {
      const { data, error } = await siteApi.POST("/api/site/coaching/my-top-places/seen", {
        body: { ids },
      });
      if (error !== undefined) {
        throw error;
      }
      return data;
    },
    onSuccess: (places) => queryClient.setQueryData(myTopPlacesQueryKey, places),
    onError: () => void queryClient.invalidateQueries({ queryKey: myTopPlacesQueryKey }),
  });
}
