import { render } from "@testing-library/react";
import { createMemoryRouter, RouterProvider, type RouteObject } from "react-router";

import type { components } from "@/lib/api/schema";
import { json } from "@/test/mockApi";

import { siteSessionStore, type SiteAccess, type SiteMe } from "../auth/session";
import { signUpTicketStore, type SignUpTicket } from "../auth/signUpTicket";
import { siteRoutes } from "../routes";
import { SiteProviders } from "../SiteProviders";

type SiteMemberMe = components["schemas"]["SiteMemberMe"];
type SiteTrainerMe = components["schemas"]["SiteTrainerMe"];

/** The site's routes with the lazy sign-up page already loaded, as `test/renderApp.tsx` does. */
async function loadedRoutes(table: RouteObject[]): Promise<RouteObject[]> {
  return Promise.all(
    table.map(async (route) => {
      const { lazy, children, ...rest } = route;
      const loaded = typeof lazy === "function" ? await lazy() : {};
      const loadedChildren =
        children === undefined ? {} : { children: await loadedRoutes(children) };

      return { ...rest, ...loaded, ...loadedChildren } as RouteObject;
    }),
  );
}

const testRoutes = await loadedRoutes(siteRoutes);

interface RenderSiteOptions {
  /** Signed in with this access; signed out when omitted. */
  access?: SiteAccess;
  /** A new phone's ticket, as its sign-in leaves it; set after the session, which drops tickets. */
  signUpTicket?: SignUpTicket;
}

/** Renders the site app at a URL with the real routes and providers, without a browser history. */
export function renderSite(url = "/", { access, signUpTicket }: RenderSiteOptions = {}) {
  if (access === undefined) {
    siteSessionStore.signOut();
  } else {
    siteSessionStore.signIn(access);
  }
  if (signUpTicket !== undefined) {
    signUpTicketStore.set(signUpTicket);
  }

  const router = createMemoryRouter(testRoutes, { initialEntries: [url] });

  const result = render(
    <SiteProviders>
      <RouterProvider router={router} />
    </SiteProviders>,
  );

  return { ...result, router };
}

export const activeMember: SiteMemberMe = {
  memberId: "0199a000-0000-7000-8000-000000000101",
  fullName: "علی محمدی",
  phoneNumber: "+989121234567",
  birthDate: "1995-03-21",
  isActive: true,
};

export const trainer: SiteTrainerMe = {
  trainerId: "0199a000-0000-7000-8000-000000000201",
  fullName: "رضا کریمی",
  phoneNumber: "+989351234567",
};

/** A sign-in's answer for `me`; the token is not a real JWT, the API is never reached. */
export function siteAccess(me: Partial<SiteMe> = {}): SiteAccess {
  return {
    accessToken: "site-access-token",
    expiresAt: "2026-10-28T10:15:00Z",
    me: { member: activeMember, trainer: null, ...me },
  };
}

/** The trainer's next four weeks from `today`, of a timetable reaching twelve, with no pattern and no sessions (15.6a). */
export function emptyTimetable(today = "2026-10-31") {
  const start = new Date(`${today}T00:00:00Z`).getTime();
  const days = Array.from({ length: 28 }, (_, index) => ({
    date: new Date(start + index * 86_400_000).toISOString().slice(0, 10),
    changedByHand: false,
    sessions: [],
  }));

  const lastDay = new Date(start + 83 * 86_400_000).toISOString().slice(0, 10);

  return { today, lastDay, pattern: null, days };
}

/** «مربی من», «شاگردان من» and the trainer's sessions with nothing in them, for a test about something else on the home. */
export const emptyCoaching = {
  "GET /api/site/coaching/my-trainer": () => json(200, { trainer: null, request: null }),
  "GET /api/site/coaching/students": () => json(200, { requests: [], students: [] }),
  "GET /api/site/timetable": () => json(200, emptyTimetable()),
  "GET /api/site/coaching/today": () =>
    json(200, {
      date: "2026-10-31",
      isToday: true,
      totals: { students: 0, present: 0, late: 0, absent: 0 },
      sessions: [],
      outside: [],
    }),
  "GET /api/site/me/sessions": () =>
    json(200, {
      today: "2026-10-31",
      trainerName: null,
      schedule: null,
      sessions: [],
      openings: [],
      selfPick: null,
    }),
  "GET /api/site/me/sessions/cancelled": () => json(200, { sessions: [], latest: null }),
  "GET /api/site/coaching/my-trainer/news": () => json(200, { items: [] }),
  "GET /api/site/coaching/my-top-places": () => json(200, { items: [] }),
  "GET /api/site/coaching/students/news": () => json(200, { items: [] }),
  "GET /api/site/coaching/leave-requests": () => json(200, { requests: [] }),
};

const emptyPage = { items: [], page: 1, pageSize: 10, totalCount: 0 };

/** What the buying page opens with (17.3); `refusal` is why the member cannot buy, or null. */
export function planOffer(changes: Record<string, unknown> = {}) {
  return {
    refusal: null,
    canPayOnline: true,
    wallet: null,
    sessionPrice: 90_000,
    minSessions: 5,
    maxSessions: 30,
    suggestedSessions: 12,
    startDate: "2026-10-31",
    durations: [
      { maxSessions: 10, days: 30 },
      { maxSessions: 20, days: 45 },
      { maxSessions: 30, days: 70 },
    ],
    ...changes,
  };
}

/** The member's records with nothing in them (15.5), no wallet and buying closed, for a test about something else. */
export const emptyRecords = {
  "GET /api/site/me/purchases/offer": () =>
    json(200, planOffer({ refusal: "OnlinePayments.Closed" })),
  "GET /api/site/me/details": () =>
    json(200, {
      fullName: activeMember.fullName,
      phoneNumber: activeMember.phoneNumber,
      birthDate: activeMember.birthDate,
      joinedAt: "2026-09-01T08:00:00Z",
      signedUpAt: "2026-10-28T09:00:00Z",
    }),
  "GET /api/site/me/announcements": () => json(200, { items: [] }),
  "GET /api/site/me/plan": () => json(200, { current: null, waiting: [] }),
  "GET /api/site/me/debt": () =>
    json(200, {
      total: 0,
      items: [],
      canPayOnline: false,
      walletBalance: 0,
      isBeingVerified: false,
    }),
  "GET /api/site/me/wallet": () =>
    json(200, {
      isShown: false,
      canBeCharged: false,
      balance: 0,
      onlineCharge: null,
      payableDebt: 0,
    }),
  "GET /api/site/me/spending": () => json(200, { total: 0, parts: [] }),
  "GET /api/site/me/visits": () => json(200, emptyPage),
  "GET /api/site/me/plans": () => json(200, emptyPage),
  "GET /api/site/me/payments": () => json(200, emptyPage),
  "GET /api/site/me/cafe-orders": () => json(200, emptyPage),
};

/** Everything the home reads, empty. */
export const emptyHome = { ...emptyCoaching, ...emptyRecords };
