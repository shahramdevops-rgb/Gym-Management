import { useState } from "react";

import { errorMessage } from "@/lib/errors";

import { useDiscountedPrice } from "./api";

/**
 * A discount code typed for the plan on the screen (BUSINESS_RULES.md §3 *Discount codes*, roadmap 17.8).
 * Changing the number of sessions asks about the code again by itself.
 *
 * @param broughtBack The code they had typed before they left to charge their wallet for this plan (18.6).
 */
export function useDiscountCode(sessionCount: number, broughtBack = "") {
  const [typed, setTyped] = useState(broughtBack);
  const [asked, setAsked] = useState<string | null>(broughtBack === "" ? null : broughtBack);
  const answer = useDiscountedPrice(asked, sessionCount);
  const isAsking = asked !== null && answer.isFetching;
  const price = asked !== null && answer.isSuccess && !isAsking ? answer.data : null;

  return {
    typed,
    type: (text: string) => {
      setTyped(text);
      setAsked(null);
    },
    apply: () => {
      const code = typed.trim();
      if (code !== "" && code === asked) {
        void answer.refetch();
      }
      setAsked(code === "" ? null : code);
    },
    clear: () => {
      setTyped("");
      setAsked(null);
    },
    isAsking,
    error: asked !== null && answer.isError && !isAsking ? errorMessage(answer.error) : undefined,
    /** The price with the code, once it is known for the plan on the screen. */
    price,
    /** Whether they may pay: no code is typed, or its price is on the screen. */
    isSettled: typed.trim() === "" || price !== null,
  };
}
