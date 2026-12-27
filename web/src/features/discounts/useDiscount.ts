import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import { errorMessage } from "@/lib/errors";

import { discountKeys, fetchDiscountedPrice, type DiscountedPrice } from "./api";

export interface Discount {
  /** What is in the box. */
  typed: string;
  type: (text: string) => void;
  /** «اعمال»: asks what the code takes off. */
  apply: () => void;
  clear: () => void;
  isAsking: boolean;
  /** Why the code takes nothing off, in Persian. */
  error: string | undefined;
  /** The price with the code, once it is known for the plan on the screen. */
  price: DiscountedPrice | null;
  /** The code a sale sends; `undefined` without one. */
  code: string | undefined;
  /** Whether a sale may go on: no code is typed, or what it takes off is on the screen. */
  isSettled: boolean;
  /** A sale was refused: what the screen says of the code may no longer be so. */
  askAgain: () => void;
}

/**
 * A discount code typed for a sale to a member (BUSINESS_RULES.md §3 *Discount codes*, roadmap 17.8). The
 * desk reads the price with the code before it sells, so a code that is typed and not applied holds the
 * sale back rather than being left out without a word. Changing the plan asks again by itself.
 *
 * @param sessionCount The plan it is for; `null` while there is no such plan yet.
 */
export function useDiscount(memberId: string, sessionCount: number | null): Discount {
  const queryClient = useQueryClient();
  const [typed, setTyped] = useState("");
  const [asked, setAsked] = useState<string | null>(null);

  const answer = useQuery({
    queryKey: discountKeys.price(memberId, asked, sessionCount),
    enabled: asked !== null && sessionCount !== null,
    retry: false,
    // A code can be stopped or used up at any moment: nothing remembered from before.
    gcTime: 0,
    queryFn: () => fetchDiscountedPrice(memberId, asked!, sessionCount!),
  });

  const isAsked = asked !== null;
  const price = isAsked && answer.isSuccess && !answer.isFetching ? answer.data : null;
  const askAgain = () => void queryClient.invalidateQueries({ queryKey: discountKeys.prices() });

  return {
    typed,
    type: (text) => {
      setTyped(text);
      setAsked(null);
    },
    apply: () => {
      const code = typed.trim();
      if (code !== "" && code === asked) {
        askAgain();
      }
      setAsked(code === "" ? null : code);
    },
    clear: () => {
      setTyped("");
      setAsked(null);
    },
    isAsking: isAsked && answer.isFetching,
    error: isAsked && answer.isError && !answer.isFetching ? errorMessage(answer.error) : undefined,
    price,
    code: price?.code,
    isSettled: typed.trim() === "" || sessionCount === null || price !== null,
    askAgain,
  };
}
