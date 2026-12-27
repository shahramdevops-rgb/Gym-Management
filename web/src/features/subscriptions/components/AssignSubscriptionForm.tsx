import { useQueryClient } from "@tanstack/react-query";

import { paymentKeys } from "@/features/payments/api";

import { useAssignSubscription, type Subscription } from "../api";
import { PlanForm } from "./PlanForm";

interface AssignSubscriptionFormProps {
  memberId: string;
  onDone: (sold: Subscription) => void;
  onCancel: () => void;
}

/**
 * Opens under the current subscription card: sell the member the plan the desk builds for them —
 * so many sessions, for the days they give (BUSINESS_RULES.md §3). It starts today or waits
 * behind what the member already holds (§4), and the member uses it the next time they come in.
 */
export function AssignSubscriptionForm({
  memberId,
  onDone,
  onCancel,
}: AssignSubscriptionFormProps) {
  const assign = useAssignSubscription();
  const queryClient = useQueryClient();

  return (
    <PlanForm
      memberId={memberId}
      submitLabel="تأیید فروش"
      onSubmit={async (plan) => {
        const sold = await assign.mutateAsync({ memberId, ...plan });
        // What the wallet paid of it belongs in «پرداخت‌ها» too. Here and not in the hook, because
        // payments/api already imports subscriptions/api.
        void queryClient.invalidateQueries({ queryKey: paymentKeys.all });
        onDone(sold);
      }}
      onCancel={onCancel}
    />
  );
}
