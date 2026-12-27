import {
  BanknoteArrowDown,
  HandCoins,
  Hourglass,
  ReceiptText,
  Sigma,
  Undo2,
  Wallet,
  WalletCards,
  WalletMinimal,
} from "lucide-react";
import { useSearchParams } from "react-router";

import { PageHero } from "@/components/PageHero";
import { LoadingState } from "@/components/States";
import { JalaliCalendarField, SelectField } from "@/components/FormField";
import { NewBadge } from "@/components/NewBadge";
import { Pager } from "@/components/Pager";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { hasRole, useCurrentUser } from "@/features/auth/api";
import {
  paymentMethodLabels,
  recordedPaymentMethods,
  type PaymentMethod,
} from "@/features/payments/api";
import { onlinePlansNewUntil } from "@/features/payments/onlinePlans";
import { useIsWalletInUse, walletNewUntil } from "@/features/wallets/api";
import { errorMessage, errorMessages } from "@/lib/errors";
import { formatMoney, gymToday, toPersianDigits } from "@/lib/format";
import { isPositiveMoney } from "@/lib/money";
import { choiceClass, filterEdge } from "@/lib/edges";
import { dateFromParams, pageFromParams } from "@/lib/searchParams";

import {
  paymentSourceFilterLabels,
  paymentSourceFilters,
  salePaidFilterLabels,
  salePaidFilters,
  useAttendanceHistory,
  usePaymentHistory,
  usePaymentTotals,
  useSalesHistory,
  useSalesTotals,
  useServiceChargeHistory,
  type HistoryFilter,
  type PaymentSourceFilter,
  type SalePaidFilter,
  type SaleSource,
} from "../api";
import { AttendanceLogTable } from "../components/AttendanceLogTable";
import { HistoryTotals } from "../components/HistoryTotals";
import { MemberFilter } from "../components/MemberFilter";
import { PaymentLogTable } from "../components/PaymentLogTable";
import { SalesLogTable } from "../components/SalesLogTable";
import { ServiceChargeLogTable } from "../components/ServiceChargeLogTable";
import { priorDebtNewUntil } from "../priorDebt";
import { staffEarliestPaymentDay, staffPaymentDaysBeforeToday } from "../range";

/** «… آن از درگاه است» under «دریافتی با بدهی قبلی», so the drawer is not looked at for it; nothing when none is. */
function onlinePart(amount: number | string): string | undefined {
  return Number(amount) === 0 ? undefined : `${formatMoney(amount)} آن از درگاه است`;
}

/** «… آن از کیف پول است» under the sales' «دریافتی»: that part came in when the wallet was charged (§18). */
function walletPart(amount: number | string): string | undefined {
  return Number(amount) === 0 ? undefined : `${formatMoney(amount)} آن از کیف پول است`;
}

type SalesTab =
  | "sales"
  | "sales-plans"
  | "sales-cardio"
  | "sales-shop"
  | "sales-analysis"
  | "sales-other"
  | "sales-cafe";

type Tab = "attendance" | "payments" | "cardio" | SalesTab;

interface TabItem {
  value: Tab;
  label: string;
}

const attendanceTab: TabItem = { value: "attendance", label: "ورود و خروج" };
const paymentsTab: TabItem = { value: "payments", label: "پرداخت‌ها" };

/** What Staff see: the three sections the page had before the sales sections (BUSINESS_RULES.md §12). */
const staffTabs: TabItem[] = [
  attendanceTab,
  paymentsTab,
  { value: "cardio", label: "هوازی، فروشگاه، آنالیز و متفرقه" },
];

/**
 * Which sale each of the Owner's sales sections lists (§12 Sales in the history). «همهٔ فروش‌ها»
 * names none, so the API sends every kind.
 */
const salesTabSources: Record<SalesTab, SaleSource | undefined> = {
  sales: undefined,
  "sales-plans": "Subscription",
  "sales-cardio": "Cardio",
  "sales-shop": "Miscellaneous",
  "sales-analysis": "Analysis",
  "sales-other": "Other",
  "sales-cafe": "CafeOrder",
};

/** What the Owner sees: the separate sales sections take the place of the combined one. */
const ownerTabs: TabItem[] = [
  attendanceTab,
  paymentsTab,
  { value: "sales", label: "همهٔ فروش‌ها" },
  { value: "sales-plans", label: "فروش پلن" },
  { value: "sales-cardio", label: "هوازی" },
  { value: "sales-shop", label: "فروشگاه" },
  { value: "sales-analysis", label: "آنالیز" },
  { value: "sales-other", label: "متفرقه" },
  { value: "sales-cafe", label: "بوفه" },
];

function isSalesTab(tab: Tab): tab is SalesTab {
  return tab in salesTabSources;
}

/** Everything the URL holds. Unknown values read as "not set", so a stale link still opens. */
interface PageState {
  tab: Tab;
  from: string | undefined;
  to: string | undefined;
  memberId: string | undefined;
  method: PaymentMethod | undefined;
  source: PaymentSourceFilter | undefined;
  paid: SalePaidFilter | undefined;
  page: number;
}

/** A section the signed-in role does not have, or not yet known, opens on the check-ins. */
function tabFrom(params: URLSearchParams, tabs: TabItem[]): Tab {
  const value = params.get("tab");

  return tabs.find((tab) => tab.value === value)?.value ?? "attendance";
}

/**
 * A date missing from the URL is today: every section opens on today. One that is present but
 * empty (`?from=`) was cleared on purpose and is no bound on that side.
 */
function dateFrom(params: URLSearchParams, name: string, today: string): string | undefined {
  return params.has(name) ? dateFromParams(params, name) : today;
}

function oneOf<T extends string>(value: string | null, allowed: readonly T[]): T | undefined {
  return allowed.find((item) => item === value);
}

/**
 * The gym's history, «تاریخچه» (BUSINESS_RULES.md §12 History, roadmap 6.5.25): every check-in,
 * payment and هوازی, newest first, with who recorded it. The cafe keeps its own order history and
 * is linked from here.
 *
 * The Owner also has the sales sections (§12 Sales in the history, roadmap 6.5.30): everything
 * sold in one list, and each kind on its own, with a «پرداخت شده / پرداخت نشده» choice. Under the
 * sales and the payments, the Owner reads what every row of every page comes to (§12 Totals in the
 * history, roadmap 6.5.32). Under the sales they also read the old debts paid in the range and
 * what the range took in with them, to hold a day against the drawer (roadmap 6.5.41).
 *
 * Every filter lives in the URL (`/history?tab=payments&from=2026-09-29&member=…&page=2`), like the
 * cafe's order history, so a reload, the back button or a shared link opens the same rows.
 *
 * Staff see payments of today and the 3 days before it only. The API refuses anything earlier;
 * the page says so under the date box instead of asking.
 */
export function HistoryPage() {
  const [params, setParams] = useSearchParams();
  const currentUser = useCurrentUser();
  const isOwner = hasRole(currentUser.data, "Owner");
  const tabs = isOwner ? ownerTabs : staffTabs;
  const today = gymToday();
  const walletInUse = useIsWalletInUse();

  const state: PageState = {
    // Until the role is known, any section's link is kept rather than sent back to the check-ins.
    tab: tabFrom(params, currentUser.isSuccess ? tabs : [...ownerTabs, ...staffTabs]),
    from: dateFrom(params, "from", today),
    to: dateFrom(params, "to", today),
    memberId: params.get("member") || undefined,
    method: oneOf(params.get("method"), recordedPaymentMethods),
    source: oneOf(params.get("source"), paymentSourceFilters),
    paid: oneOf(params.get("paid"), salePaidFilters),
    page: pageFromParams(params),
  };

  /** Writes the next state into the URL. Paging pushes a history entry; filters replace it. */
  function update(next: Partial<PageState>) {
    const merged = { ...state, page: 1, ...next };
    const query: Record<string, string> = {};
    if (merged.tab !== "attendance") query.tab = merged.tab;
    // Today is the default, so it stays out of the URL; a cleared box is kept as empty.
    if (merged.from !== today) query.from = merged.from ?? "";
    if (merged.to !== today) query.to = merged.to ?? "";
    if (merged.memberId !== undefined) query.member = merged.memberId;
    if (merged.method !== undefined) query.method = merged.method;
    if (merged.source !== undefined) query.source = merged.source;
    if (merged.paid !== undefined) query.paid = merged.paid;
    if (merged.page > 1) query.page = String(merged.page);
    setParams(query, { replace: next.page === undefined });
  }

  // The wallet's choices only while there is one (§18), or when the link already chose them.
  const methods = recordedPaymentMethods.filter(
    (method) => method !== "Wallet" || walletInUse || state.method === "Wallet",
  );
  const sources = paymentSourceFilters.filter(
    (source) => source !== "Wallet" || walletInUse || state.source === "Wallet",
  );

  const rangeIsValid = state.from === undefined || state.to === undefined || state.from <= state.to;
  const staffEarliest = staffEarliestPaymentDay(today);
  const beyondStaffWindow =
    state.tab === "payments" &&
    currentUser.isSuccess &&
    !isOwner &&
    (state.from === undefined || state.from < staffEarliest);

  const fromError = beyondStaffWindow ? errorMessages["Payments.HistoryTooFarBack"] : undefined;
  const toError = rangeIsValid ? undefined : errorMessages["Payments.InvalidDateRange"];

  const filter: HistoryFilter = {
    from: state.from,
    to: state.to,
    memberId: state.memberId,
    page: state.page,
  };
  // The role decides what may be asked for payments, so they wait until it is known.
  const canAsk = rangeIsValid && !beyondStaffWindow;
  const attendance = useAttendanceHistory(filter, {
    enabled: canAsk && state.tab === "attendance",
  });
  const payments = usePaymentHistory(
    { ...filter, method: state.method, source: state.source },
    { enabled: canAsk && state.tab === "payments" && currentUser.isSuccess },
  );
  const cardio = useServiceChargeHistory(filter, { enabled: canAsk && state.tab === "cardio" });
  const salesFilter = {
    from: state.from,
    to: state.to,
    memberId: state.memberId,
    source: isSalesTab(state.tab) ? salesTabSources[state.tab] : undefined,
    paid: state.paid,
  };
  const sales = useSalesHistory(
    { ...salesFilter, page: state.page },
    { enabled: canAsk && isSalesTab(state.tab) && isOwner },
  );
  // Totals leave the page out, so turning a page does not ask for them again.
  const salesTotals = useSalesTotals(salesFilter, {
    enabled: canAsk && isSalesTab(state.tab) && isOwner,
  });
  const paymentTotals = usePaymentTotals(
    {
      from: state.from,
      to: state.to,
      memberId: state.memberId,
      method: state.method,
      source: state.source,
    },
    { enabled: canAsk && state.tab === "payments" && isOwner },
  );

  const active =
    state.tab === "attendance"
      ? attendance
      : state.tab === "payments"
        ? payments
        : state.tab === "cardio"
          ? cardio
          : sales;

  return (
    <div className="space-y-6">
      {/* No link to «سفارش‌های بوفه» here: the menu and the cafe till already have one. */}
      <PageHero title="تاریخچه" />

      <Card edge>
        <CardContent className="space-y-4">
          <div role="tablist" aria-label="بخش‌های تاریخچه" className="flex flex-wrap gap-1">
            {tabs.map((item) => (
              <Button
                key={item.value}
                role="tab"
                aria-selected={state.tab === item.value}
                size="sm"
                variant="ghost"
                className={choiceClass(state.tab === item.value)}
                onClick={() => update({ tab: item.value })}
              >
                {item.label}
              </Button>
            ))}
          </div>

          {/* What the open tab shows. No frame around it (tried in 13.2i and taken off, asked by
              the developer). */}
          <div className="space-y-4">
            {/* One row that wraps, each box as wide as what it holds (13.2i, asked by the developer:
              the member box took half the row). A date box is wide enough for its calendar, which
              opens under it. On a phone every box takes the whole line. */}
            <div className="flex flex-wrap items-start gap-3">
              <div className="w-full sm:w-64">
                <JalaliCalendarField
                  label="از تاریخ"
                  inputClassName={filterEdge}
                  value={state.from ?? ""}
                  error={fromError}
                  onChange={(iso) => update({ from: iso === "" ? undefined : iso })}
                />
              </div>
              <div className="w-full sm:w-64">
                <JalaliCalendarField
                  label="تا تاریخ"
                  inputClassName={filterEdge}
                  value={state.to ?? ""}
                  error={toError}
                  onChange={(iso) => update({ to: iso === "" ? undefined : iso })}
                />
              </div>
              <div className="w-full sm:w-80">
                <MemberFilter
                  memberId={state.memberId}
                  onChange={(memberId) => update({ memberId })}
                />
              </div>
              {state.tab === "payments" && (
                <>
                  <div className="w-full sm:w-48">
                    <SelectField
                      label="روش پرداخت"
                      badge={<NewBadge until={onlinePlansNewUntil} />}
                      className={filterEdge}
                      value={state.method ?? ""}
                      onChange={(event) =>
                        update({ method: oneOf(event.target.value, recordedPaymentMethods) })
                      }
                    >
                      <option value="">همه</option>
                      {methods.map((method) => (
                        <option key={method} value={method}>
                          {paymentMethodLabels[method]}
                        </option>
                      ))}
                    </SelectField>
                  </div>
                  <div className="w-full sm:w-48">
                    <SelectField
                      label="بابت"
                      badge={walletInUse && <NewBadge until={walletNewUntil} />}
                      className={filterEdge}
                      value={state.source ?? ""}
                      onChange={(event) =>
                        update({ source: oneOf(event.target.value, paymentSourceFilters) })
                      }
                    >
                      <option value="">همه</option>
                      {sources.map((source) => (
                        <option key={source} value={source}>
                          {paymentSourceFilterLabels[source]}
                        </option>
                      ))}
                    </SelectField>
                  </div>
                </>
              )}
              {isSalesTab(state.tab) && (
                <div className="space-y-1">
                  <p id="paid-filter" className="text-sm font-medium">
                    وضعیت پرداخت
                  </p>
                  <div role="group" aria-labelledby="paid-filter" className="flex gap-1">
                    {[undefined, ...salePaidFilters].map((paid) => (
                      <Button
                        key={paid ?? "all"}
                        type="button"
                        size="sm"
                        aria-pressed={state.paid === paid}
                        variant="ghost"
                        className={choiceClass(state.paid === paid, "end")}
                        onClick={() => update({ paid })}
                      >
                        {paid === undefined ? "همه" : salePaidFilterLabels[paid]}
                      </Button>
                    ))}
                  </div>
                </div>
              )}
            </div>

            {state.tab === "payments" && currentUser.isSuccess && !isOwner && (
              <p className="text-sm text-muted-foreground">
                پرداخت‌های امروز و {toPersianDigits(staffPaymentDaysBeforeToday)} روز قبل از آن را
                می‌بینید.
              </p>
            )}

            {canAsk && (
              <>
                {active.isPending && <LoadingState />}
                {active.isError && (
                  <Alert variant="destructive">{errorMessage(active.error)}</Alert>
                )}
                {active.isSuccess && (
                  <p className="text-sm text-muted-foreground">
                    {toPersianDigits(active.data.totalCount)} ردیف
                  </p>
                )}
                {active.isSuccess && active.data.totalCount === 0 && (
                  <p className="text-muted-foreground">در این بازه چیزی ثبت نشده است.</p>
                )}
                {state.tab === "attendance" &&
                  attendance.isSuccess &&
                  attendance.data.totalCount > 0 && (
                    <AttendanceLogTable items={attendance.data.items} />
                  )}
                {state.tab === "payments" && payments.isSuccess && payments.data.totalCount > 0 && (
                  <PaymentLogTable items={payments.data.items} />
                )}
                {state.tab === "payments" &&
                  isOwner &&
                  payments.isSuccess &&
                  payments.data.totalCount > 0 &&
                  paymentTotals.isSuccess && (
                    <HistoryTotals
                      totals={[
                        {
                          label: "دریافتی",
                          amount: paymentTotals.data.received,
                          icon: BanknoteArrowDown,
                        },
                        { label: "بازگشت", amount: paymentTotals.data.refunded, icon: Undo2 },
                        { label: "خالص", amount: paymentTotals.data.net, icon: Sigma },
                        // The rows paid from a wallet, which are in none of the three (§18).
                        ...(Number(paymentTotals.data.fromWallet) === 0
                          ? []
                          : [
                              {
                                label: "از کیف پول",
                                amount: paymentTotals.data.fromWallet,
                                icon: WalletCards,
                                newUntil: walletNewUntil,
                              },
                            ]),
                        // What cancels put on the wallets: still with the gym, so in none either.
                        ...(Number(paymentTotals.data.toWallet) === 0
                          ? []
                          : [
                              {
                                label: "رفته به کیف پول",
                                amount: paymentTotals.data.toWallet,
                                icon: WalletMinimal,
                                newUntil: walletNewUntil,
                              },
                            ]),
                      ]}
                    />
                  )}
                {state.tab === "cardio" && cardio.isSuccess && cardio.data.totalCount > 0 && (
                  <ServiceChargeLogTable items={cardio.data.items} />
                )}
                {isSalesTab(state.tab) && sales.isSuccess && sales.data.totalCount > 0 && (
                  <SalesLogTable items={sales.data.items} />
                )}
                {/* A day with no sale of its own can still hold an old debt paid: the totals then
                    show for it, so the drawer still adds up (6.5.41). */}
                {isSalesTab(state.tab) &&
                  sales.isSuccess &&
                  salesTotals.isSuccess &&
                  (sales.data.totalCount > 0 ||
                    isPositiveMoney(salesTotals.data.priorDebtPaid)) && (
                    <HistoryTotals
                      totals={[
                        { label: "مبلغ", amount: salesTotals.data.amount, icon: ReceiptText },
                        {
                          label: "دریافتی",
                          amount: salesTotals.data.netPaid,
                          icon: BanknoteArrowDown,
                          note: walletPart(salesTotals.data.fromWallet),
                        },
                        { label: "مانده", amount: salesTotals.data.remaining, icon: Hourglass },
                        // The second row, each under the tile it goes with (§12 Totals, 6.5.41).
                        // With no «از تاریخ» no sale is before the range, so there is none.
                        ...(state.from === undefined
                          ? []
                          : [
                              {
                                label: "پرداخت بدهی قبلی",
                                amount: salesTotals.data.priorDebtPaid,
                                icon: HandCoins,
                                newUntil: priorDebtNewUntil,
                              },
                              {
                                label: "دریافتی با بدهی قبلی",
                                amount: salesTotals.data.netPaidWithPriorDebt,
                                icon: Wallet,
                                newUntil: priorDebtNewUntil,
                                // Never in the drawer or the card reader (§12 Totals, 17.4).
                                note: onlinePart(salesTotals.data.netPaidWithPriorDebtOnline),
                              },
                            ]),
                      ]}
                    />
                  )}
                {active.isSuccess && active.data.totalCount > 0 && (
                  <Pager
                    page={state.page}
                    pageCount={active.data.pageCount}
                    onPageChange={(page) => update({ page })}
                  />
                )}
              </>
            )}
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
