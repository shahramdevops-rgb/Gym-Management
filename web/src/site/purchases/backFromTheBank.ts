import { useEffect } from "react";
import { useNavigate } from "react-router";

/**
 * Once a payment has been opened the browser is on its way to the bank and the page goes with it. When
 * it is seen again, the member pressed «back» or closed the bank's page: what became of that payment is
 * the next question, not another one, so they are taken to its result.
 */
export function useBackFromTheBank(resultAddress: string | undefined) {
  const navigate = useNavigate();

  useEffect(() => {
    if (resultAddress === undefined) {
      return;
    }
    const backAgain = () => {
      if (document.visibilityState === "visible") {
        void navigate(resultAddress, { replace: true });
      }
    };
    const fromHistory = (event: PageTransitionEvent) => {
      if (event.persisted) {
        backAgain();
      }
    };
    document.addEventListener("visibilitychange", backAgain);
    window.addEventListener("pageshow", fromHistory);
    return () => {
      document.removeEventListener("visibilitychange", backAgain);
      window.removeEventListener("pageshow", fromHistory);
    };
  }, [resultAddress, navigate]);
}
