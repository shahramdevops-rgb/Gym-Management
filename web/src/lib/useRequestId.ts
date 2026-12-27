import { useState } from "react";

/** A try whose answer never came: it may be written, and it may not. */
export interface UnansweredRequest {
  id: string;
  /** What was sent, so the desk recognises it. */
  amount: string;
  /** The goods, when it was a sale. */
  items?: string;
  /**
   * What the form had worked the money out from, for an order that a wallet pays by itself (§18): the
   * wallet may be empty now because of this very order, and only the same figures are the same order.
   */
  wallet?: { balance: string | null; leave: boolean; handedOver: string };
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

interface Held {
  key: string;
  id: string;
  unanswered: UnansweredRequest | null;
}

function open(key: string): Held {
  const unanswered = readUnanswered(key);

  return { key, id: unanswered?.id ?? newRequestId(), unanswered };
}

/**
 * The key of what a form is about to write, for the API to write it once (BUSINESS_RULES.md §8, §18).
 * Pressing again after a lost answer sends the same one; so does opening the form again, until an
 * answer has come or the desk says that this one is another (`startNew`). The next one has its own.
 *
 * `key` names what is being written and for whom. It may change while the form stays: the till has
 * one buyer after another, and one's lost answer is not the next one's.
 */
export function useRequestId(key: string) {
  const [state, setState] = useState(() => open(key));
  let held = state;
  if (held.key !== key) {
    held = open(key);
    setState(held);
  }
  const { id, unanswered } = held;

  /** Nothing in doubt, unless the form has moved on to another key while the answer was on its way. */
  function settle() {
    forget(key);
    setState((now) => (now.key === key ? { key, id: newRequestId(), unanswered: null } : now));
  }

  async function send<T>(
    what: Pick<UnansweredRequest, "amount" | "items" | "wallet">,
    request: (requestId: string) => Promise<T>,
  ): Promise<T> {
    const sent = { id, ...what, sentAt: new Date().toISOString() };
    // Before it leaves, since the tab may be gone before its answer comes.
    keep(key, sent);
    try {
      const answer = await request(id);
      settle();

      return answer;
    } catch (problem) {
      if (isAnswerAboutTheRequest(problem) || (unanswered === null && isRefusal(problem))) {
        settle();
      } else {
        setState((now) => (now.key === key ? { key, id, unanswered: sent } : now));
      }
      throw problem;
    }
  }

  return {
    unanswered,
    send,
    /** The desk says that what it is entering now is not the one whose answer was lost. */
    startNew: settle,
  };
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
export function isAnswerAboutTheRequest(problem: unknown): boolean {
  return [404, 409, 422].includes(statusOf(problem) ?? 0);
}

/**
 * Turned away before the key was looked for (a wrong field, a sign-in that ended, too many requests).
 * This try is not written, but it says nothing of one before it.
 */
export function isRefusal(problem: unknown): boolean {
  const status = statusOf(problem);

  return status !== null && status >= 400 && status < 500;
}

/** Whether the API answered with this error code. */
export function hasCode(problem: unknown, code: string): boolean {
  return (
    typeof problem === "object" && problem !== null && "code" in problem && problem.code === code
  );
}
