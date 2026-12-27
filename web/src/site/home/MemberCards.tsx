import { Alert } from "@/components/ui/alert";

import { CancelledSessionsCard } from "../bookings/CancelledSessionsCard";
import { MySessionsCard } from "../bookings/MySessionsCard";
import { MyCoachingNewsCard } from "../coaching/CoachingNewsCard";
import { MyTopPlaceCard } from "../coaching/MyTopPlaceCard";
import { MyTrainerCard } from "../coaching/MyTrainerCard";
import { MyDebtCard } from "../records/MyDebtCard";
import { MyDetailsCard } from "../records/MyDetailsCard";
import { MyHistoryCard } from "../records/MyHistoryCard";
import { MyPlanCard } from "../records/MyPlanCard";
import { MySpendingCard } from "../records/MySpendingCard";
import { MyWalletCard } from "../wallet/MyWalletCard";

/**
 * The member's area (BUSINESS_RULES.md §15): their plan, debt, wallet (§18, 18.5), what the month cost,
 * trainer, sessions, history and details (15.4, 15.5, 15.5c, 15.6b), or the notice of a membership the desk
 * deactivated. On the home for a member who is not a trainer; on «اشتراک و سوابق من» for one who is
 * (15.7r), and then without «مربی من», since a trainer picks no trainer. «شاگرد برتر ماه» (15.7t)
 * comes right under «خبر مربی».
 */
export function MemberCards({ isActive, isTrainer }: { isActive: boolean; isTrainer: boolean }) {
  if (!isActive) {
    return (
      <Alert variant="destructive">
        عضویت شما در باشگاه غیرفعال است. برای فعال شدن آن به پذیرش باشگاه مراجعه کنید.
      </Alert>
    );
  }

  return (
    <>
      <CancelledSessionsCard />
      <MyCoachingNewsCard />
      <MyTopPlaceCard />
      <MyPlanCard />
      <MyDebtCard />
      <MyWalletCard />
      <MySpendingCard />
      {!isTrainer && <MyTrainerCard />}
      <MySessionsCard />
      <MyHistoryCard />
      <MyDetailsCard />
    </>
  );
}
