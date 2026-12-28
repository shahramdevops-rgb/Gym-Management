import { randomUUID } from "node:crypto";

import { expect, type APIRequestContext } from "@playwright/test";

import { owner } from "./stack";

/**
 * Test data made through the API, the way the Owner's screens would make it, so the browser
 * part of a test is only the flow it is about.
 */

export const staff = {
  userName: "sara1405",
  fullName: "سارا میزبان",
  temporaryPassword: "temporary desk password 1405",
  password: "front desk lamp river 1405",
};

export const member = {
  fullName: "رضا احمدی",
  phoneNumber: "09121234567",
  birthDate: "1990-06-15",
};

interface Session {
  accessToken: string;
  mustChangePassword: boolean;
}

async function login(api: APIRequestContext, userName: string, password: string) {
  const response = await api.post("/api/auth/login", { data: { userName, password } });
  expect(response.status(), `login as ${userName}`).toBe(200);
  return (await response.json()) as Session;
}

async function changePassword(
  api: APIRequestContext,
  token: string,
  current: string,
  next: string,
) {
  const response = await api.post("/api/auth/change-password", {
    headers: { Authorization: `Bearer ${token}` },
    data: { currentPassword: current, newPassword: next },
  });
  expect(response.status(), "change password").toBe(200);
  return ((await response.json()) as Session).accessToken;
}

async function send(
  api: APIRequestContext,
  token: string,
  method: "POST" | "PUT",
  path: string,
  data: unknown,
) {
  const response = await api.fetch(path, {
    method,
    headers: { Authorization: `Bearer ${token}` },
    data,
  });
  expect(response.ok(), `${method} ${path}: ${response.status()} ${await response.text()}`).toBe(
    true,
  );
  return response.status() === 204
    ? null
    : ((await response.json()) as { id: string; version?: number });
}

/** The Owner's password after their first login, when the seeded one has to be changed. */
export const ownerPassword = `${owner.password} changed`;

/** The Owner's first login: the seeded password is changed to {@link ownerPassword}. */
export async function changeOwnerPassword(api: APIRequestContext) {
  const first = await login(api, owner.userName, owner.password);
  return changePassword(api, first.accessToken, owner.password, ownerPassword);
}

/**
 * The gym's prices, a staff account past its own first login, and a member holding a 10-session
 * plan. The Owner's first login too, if no spec before this one has made it.
 */
export async function seedFrontDesk(api: APIRequestContext) {
  const token = await ownerToken(api);
  await setPrices(api, token);
  await seedStaff(api, staff);

  const created = await send(api, token, "POST", "/api/members", {
    fullName: member.fullName,
    phoneNumber: member.phoneNumber,
    notes: null,
    birthDate: member.birthDate,
  });
  await send(api, token, "POST", `/api/members/${created!.id}/subscriptions`, {
    sessionCount: 10,
  });
}

/** A staff account past its own first login. */
export async function seedStaff(api: APIRequestContext, account: typeof staff) {
  const { userName, fullName, temporaryPassword, password } = account;
  await send(api, await ownerToken(api), "POST", "/api/staff", {
    userName,
    fullName,
    temporaryPassword,
  });
  const first = await login(api, userName, temporaryPassword);
  await changePassword(api, first.accessToken, temporaryPassword, password);
}

/** The prices every plan is sold at; setting them twice changes nothing. */
async function setPrices(api: APIRequestContext, token: string) {
  const pricesResponse = await api.get("/api/pricing", {
    headers: { Authorization: `Bearer ${token}` },
  });
  const { version } = (await pricesResponse.json()) as { version: number };
  await send(api, token, "PUT", "/api/pricing", {
    sessionPrice: seededSessionPrice,
    singleVisitPrice: 150_000,
    version,
  });
}

/**
 * The Owner's token, kept for the specs after it: the login allows 10 tries a minute from one
 * address, and the specs, which run one after another in one worker, would pass that. Read again
 * after 10 minutes, well before the 15 a token lasts.
 */
let ownerSession: { token: string; at: number } | undefined;

/**
 * The Owner's token whether or not an earlier spec already made the first login: the specs share
 * one stack, and any of them may run alone.
 */
async function ownerToken(api: APIRequestContext) {
  if (ownerSession !== undefined && Date.now() - ownerSession.at < 10 * 60_000) {
    return ownerSession.token;
  }

  const response = await api.post("/api/auth/login", {
    data: { userName: owner.userName, password: ownerPassword },
  });
  const token = response.ok()
    ? ((await response.json()) as Session).accessToken
    : await changeOwnerPassword(api);
  ownerSession = { token, at: Date.now() };
  return token;
}

/** The session price {@link setPrices} saves, for a spec that reads it on a screen. */
export const seededSessionPrice = 90_000;

/** Makes sure the gym has its prices, whichever spec ran before (17.1's page shows one). */
export async function ensurePrices(api: APIRequestContext) {
  await setPrices(api, await ownerToken(api));
}

/**
 * Makes sure the Owner is past their first login, so a spec can sign in on the screen with
 * {@link ownerPassword} whichever spec ran before it.
 */
export async function ensureOwnerSignedInOnce(api: APIRequestContext) {
  await ownerToken(api);
}

/** A trainer the Owner adds in «مربیان» (15.2); the phone as typed, `09…`. */
export async function seedTrainer(
  api: APIRequestContext,
  trainer: { fullName: string; phoneNumber: string },
) {
  await send(api, await ownerToken(api), "POST", "/api/trainers", trainer);
}

/** What a trainer's card holds in «مربیان» besides the photo (14.1); `null` for an empty box. */
interface TrainerCard {
  title: string | null;
  specialty: string | null;
  experienceYears: number | null;
  certificates: string | null;
}

/** A trainer with their whole card, the photo included, so the public page shows them (14.1). */
export async function seedTrainerWithCard(
  api: APIRequestContext,
  trainer: { fullName: string; phoneNumber: string } & TrainerCard,
  photo: Buffer,
): Promise<string> {
  const token = await ownerToken(api);
  const created = await send(api, token, "POST", "/api/trainers", trainer);
  const uploaded = await api.post(`/api/trainers/${created!.id}/photo`, {
    headers: { Authorization: `Bearer ${token}` },
    multipart: { file: { name: "photo.webp", mimeType: "image/webp", buffer: photo } },
  });
  expect(uploaded.ok(), `trainer photo: ${uploaded.status()}`).toBe(true);
  return created!.id;
}

/** «پایان مربی‌گری»: the app and the public page show them no more. */
export async function stopTrainer(api: APIRequestContext, trainerId: string) {
  await send(api, await ownerToken(api), "POST", `/api/trainers/${trainerId}/stop`, undefined);
}

/** A member the desk has just registered, with no plan yet (17.3). The phone as typed, `09…`. */
export async function seedMember(
  api: APIRequestContext,
  member: { fullName: string; phoneNumber: string; birthDate: string },
) {
  const { fullName, phoneNumber, birthDate } = member;
  await send(api, await ownerToken(api), "POST", "/api/members", {
    fullName,
    phoneNumber,
    birthDate,
    notes: null,
  });
}

/**
 * The wallet opened by the Owner, as «تنظیمات» does it (18.4), with limits every spec can live with.
 * `wallet.spec.ts` sees it switched off first, so a spec that opens it runs after that one. Charging
 * online (18.6) is the second switch, off unless it is asked for.
 */
export async function openWallets(api: APIRequestContext, { online = false } = {}) {
  const token = await ownerToken(api);
  const response = await api.get("/api/wallet-settings", {
    headers: { Authorization: `Bearer ${token}` },
  });
  const { version } = (await response.json()) as { version: number };
  await send(api, token, "PUT", "/api/wallet-settings", {
    isEnabled: true,
    isOnlineEnabled: online,
    minCharge: 50_000,
    maxCharge: 3_000_000,
    maxBalance: 5_000_000,
    version,
  });
}

/** A discount code of 20% for anyone, good for a month (roadmap 17.8). */
export async function seedDiscountCode(api: APIRequestContext, code: string) {
  const lastDay = new Date(Date.now() + 30 * 86_400_000).toISOString().slice(0, 10);
  await send(api, await ownerToken(api), "POST", "/api/discount-codes", {
    code,
    kind: "Percent",
    value: 20,
    lastDay,
  });
}

/** A member the desk has just registered, with this much charged on their wallet by card (18.5). */
export async function seedMemberWithWallet(
  api: APIRequestContext,
  member: { fullName: string; phoneNumber: string; birthDate: string },
  amount: number,
) {
  const token = await ownerToken(api);
  const { fullName, phoneNumber, birthDate } = member;
  const created = await send(api, token, "POST", "/api/members", {
    fullName,
    phoneNumber,
    birthDate,
    notes: null,
  });
  await send(api, token, "POST", `/api/members/${created!.id}/wallet/charges`, {
    amount,
    method: "Card",
    referenceNumber: null,
    requestId: randomUUID(),
  });
}

/**
 * A member with money on their wallet who still owes for a 12-session plan (580,000 of it) and a cafe
 * order (140,000), both recorded with «این بار از کیف پول کم نشود» (17.7). With no wallet, only the order.
 */
export async function seedMemberWithDebt(
  api: APIRequestContext,
  member: { fullName: string; phoneNumber: string; birthDate: string },
  wallet: number | null,
) {
  const token = await ownerToken(api);
  await setPrices(api, token);
  const { fullName, phoneNumber, birthDate } = member;
  const details = { fullName, phoneNumber, birthDate, notes: null };
  const { id } = (await send(api, token, "POST", "/api/members", details))!;

  if (wallet !== null) {
    await send(api, token, "POST", `/api/members/${id}/wallet/charges`, {
      amount: wallet,
      method: "Card",
      referenceNumber: null,
      requestId: randomUUID(),
    });
    const plan = await send(api, token, "POST", `/api/members/${id}/subscriptions`, {
      sessionCount: 12,
      leaveWallet: true,
    });
    await send(api, token, "POST", `/api/subscriptions/${plan!.id}/payments`, {
      amount: 500_000,
      method: "Card",
      referenceNumber: null,
    });
  }

  const name = `شیک ${randomUUID().slice(0, 8)}`;
  const category = await send(api, token, "POST", "/api/cafe/categories", { name });
  const product = await send(api, token, "POST", "/api/cafe/products", {
    name,
    categoryId: category!.id,
    price: 140_000,
  });
  await send(api, token, "POST", "/api/cafe/orders", {
    memberId: id,
    items: [{ productId: product!.id, quantity: 1 }],
    payment: null,
    leaveWallet: true,
  });
}

/**
 * A member whose 12-session plan (1,080,000) and cafe order (140,000) were settled in one swipe of the
 * card (18.11). Its id is given back.
 */
export async function seedMemberSettledTogether(
  api: APIRequestContext,
  member: { fullName: string; phoneNumber: string; birthDate: string },
): Promise<string> {
  const token = await ownerToken(api);
  await setPrices(api, token);
  const { fullName, phoneNumber, birthDate } = member;
  const details = { fullName, phoneNumber, birthDate, notes: null };
  const { id } = (await send(api, token, "POST", "/api/members", details))!;
  const plan = await send(api, token, "POST", `/api/members/${id}/subscriptions`, {
    sessionCount: 12,
  });
  const name = `شیک ${randomUUID().slice(0, 8)}`;
  const category = await send(api, token, "POST", "/api/cafe/categories", { name });
  const product = await send(api, token, "POST", "/api/cafe/products", {
    name,
    categoryId: category!.id,
    price: 140_000,
  });
  const order = await send(api, token, "POST", "/api/cafe/orders", {
    memberId: id,
    items: [{ productId: product!.id, quantity: 1 }],
    payment: null,
  });
  await send(api, token, "POST", `/api/members/${id}/settlements`, {
    amount: 1_220_000,
    method: "Card",
    referenceNumber: null,
    items: [
      { kind: "Subscription", id: plan!.id, outstanding: 1_080_000 },
      { kind: "CafeOrder", id: order!.id, outstanding: 140_000 },
    ],
  });
  return id;
}

/**
 * A member with a 12-session plan nobody has used, 500,000 of it paid by card, so it can still be
 * cancelled (18.11). Its id is given back.
 */
export async function seedMemberWithUnusedPlan(
  api: APIRequestContext,
  member: { fullName: string; phoneNumber: string; birthDate: string },
): Promise<string> {
  const token = await ownerToken(api);
  await setPrices(api, token);
  const { fullName, phoneNumber, birthDate } = member;
  const details = { fullName, phoneNumber, birthDate, notes: null };
  const { id } = (await send(api, token, "POST", "/api/members", details))!;
  const plan = await send(api, token, "POST", `/api/members/${id}/subscriptions`, {
    sessionCount: 12,
  });
  await send(api, token, "POST", `/api/subscriptions/${plan!.id}/payments`, {
    amount: 500_000,
    method: "Card",
    referenceNumber: null,
  });
  return id;
}

/**
 * A member as the desk leaves them after a few days (15.5b): a 12-session plan with part of it
 * paid by card, and one visit with locker 7, checked out. The phone as typed, `09…`.
 */
export async function seedMemberWithRecords(
  api: APIRequestContext,
  member: { fullName: string; phoneNumber: string; birthDate: string },
) {
  const token = await ownerToken(api);
  await setPrices(api, token);

  const created = await send(api, token, "POST", "/api/members", { ...member, notes: null });
  const plan = await send(api, token, "POST", `/api/members/${created!.id}/subscriptions`, {
    sessionCount: 12,
  });
  await send(api, token, "POST", `/api/subscriptions/${plan!.id}/payments`, {
    amount: 500_000,
    method: "Card",
    referenceNumber: null,
  });

  const lockersResponse = await api.get("/api/lockers?PageSize=100", {
    headers: { Authorization: `Bearer ${token}` },
  });
  const lockers = (await lockersResponse.json()) as { items: { id: string; number: number }[] };
  const locker = lockers.items.find((item) => item.number === 7);
  expect(locker, "locker 7").toBeDefined();

  const visit = await send(api, token, "POST", `/api/members/${created!.id}/attendance/check-in`, {
    lockerId: locker!.id,
  });
  await send(api, token, "POST", `/api/attendance/${visit!.id}/check-out`, undefined);
}
