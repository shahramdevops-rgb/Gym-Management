import { useState } from "react";

/** What a key is for; each kind has its own, so a charge never answers for a giving back. */
export type WalletRequestKind = "charge" | "withdrawal";

/** A try whose answer never came: it may be written, and it may not. */
export interface UnansweredRequest {
  id: string;
  /** What was sent, so the desk recognises it. */
  amount: string;
  sentAt: string;
}

/**
 * A new random id (UUID v4). Not `crypto.randomUUID`: that one exists only on https and localhost,
 * and the panel is also opened from a phone on the local network while it is being built.
 */
export function newRequestId(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  // The version and the variant, as RFC 9562 wants them.
  bytes[6] = (bytes[6]! & 0x0f) | 0x40;
  bytes[8] = (bytes[8]! & 0x3f) | 0x80;
  const hex = [...bytes].map((byte) => byte.toString(16).padStart(2, "0")).join("");

  return [
    hex.slice(0, 8),
    hex.slice(8, 12),
    hex.slice(12, 16),
    hex.slice(16, 20),
    hex.slice(20),
  ].join("-");
}

/*
 * Kept for the tab in `sessionStorage`, not in the form: an outage that loses an answer also makes the
 * page's next requests fail, and a page that shows its error, or that the desk reloads, takes the form
 * and everything in it away. A key lost there would let the same money be written twice.
 */
function storageKey(kind: WalletRequestKind, memberId: string): string {
  return `gym.wallet.${kind}.${memberId}`;
}

function readUnanswered(key: string): UnansweredRequest | null {
  try {
    const stored = sessionStorage.getItem(key);

    return stored === null ? null : (JSON.parse(stored) as UnansweredRequest);
  } catch {
    return null;
  }
}

function keep(key: string, request: UnansweredRequest) {
  try {
    sessionStorage.setItem(key, JSON.stringify(request));
  } catch {
    // Storage switched off or full: the open form still holds its key.
  }
}

function forget(key: string) {
  try {
    sessionStorage.removeItem(key);
  } catch {
    // As above.
  }
}

/**
 * The key of what this form is about to write (BUSINESS_RULES.md §18 *Charging it*). Pressing again
 * after a lost answer sends the same one, and the API writes it once; so does opening the form again,
 * until an answer has come or the desk says that this one is another (`startNew`).
 */
export function useWalletRequest(kind: WalletRequestKind, memberId: string) {
  const key = storageKey(kind, memberId);
  const [unanswered, setUnanswered] = useState(() => readUnanswered(key));
  const [requestId, setRequestId] = useState(() => unanswered?.id ?? newRequestId());

  async function send<T>(amount: string, request: (requestId: string) => Promise<T>): Promise<T> {
    const sent = { id: requestId, amount, sentAt: new Date().toISOString() };
    // Before it leaves, since the tab may be gone before its answer comes.
    keep(key, sent);
    try {
      const answer = await request(requestId);
      forget(key);

      return answer;
    } catch (problem) {
      if (isAnswerAboutTheRequest(problem) || (unanswered === null && isRefusal(problem))) {
        forget(key);
        setUnanswered(null);
      } else {
        setUnanswered(sent);
      }
      throw problem;
    }
  }

  /** The desk says that what it is entering now is not the one whose answer was lost. */
  function startNew() {
    forget(key);
    setUnanswered(null);
    setRequestId(newRequestId());
  }

  return { unanswered, send, startNew };
}

function statusOf(problem: unknown): number | null {
  return typeof problem === "object" && problem !== null && "status" in problem
    ? Number(problem.status)
    : null;
}

/**
 * The handler looked for the key and answered: entered already, or not entered and refused by a rule.
 * Either way nothing is in doubt any more.
 */
function isAnswerAboutTheRequest(problem: unknown): boolean {
  return [404, 409, 422].includes(statusOf(problem) ?? 0);
}

/**
 * Turned away before the key was looked for (a wrong field, a sign-in that ended, too many requests).
 * This try is not written, but it says nothing of one before it.
 */
function isRefusal(problem: unknown): boolean {
  const status = statusOf(problem);

  return status !== null && status >= 400 && status < 500;
}

/** The API's answer to the second of two: the first one was written, only its answer was lost. */
export function isAlreadyEntered(problem: unknown): boolean {
  return hasCode(problem, "Wallet.AlreadyEntered");
}

/** The first one was written, but with another amount or method than what the form now says. */
export function isAlreadyEnteredDifferently(problem: unknown): boolean {
  return hasCode(problem, "Wallet.AlreadyEnteredDifferently");
}

function hasCode(problem: unknown, code: string): boolean {
  return (
    typeof problem === "object" && problem !== null && "code" in problem && problem.code === code
  );
}
