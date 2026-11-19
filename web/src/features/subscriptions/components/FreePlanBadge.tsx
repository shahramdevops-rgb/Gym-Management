import { Badge } from "@/components/ui/badge";

/**
 * «رایگان» where a plan shows what is paid of it (BUSINESS_RULES.md §4 *Free plan*, task 6.5.39):
 * a free plan owes nothing and was never paid for, so «پرداخت شده» would say something untrue.
 */
export function FreePlanBadge() {
  return <Badge variant="secondary">رایگان</Badge>;
}
