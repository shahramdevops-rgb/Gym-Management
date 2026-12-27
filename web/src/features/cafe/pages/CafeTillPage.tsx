import { ClipboardList, ReceiptText } from "lucide-react";
import { useState } from "react";
import { Link, useSearchParams } from "react-router";

import { paths } from "@/app/paths";
import { PageHero } from "@/components/PageHero";
import { LoadingState } from "@/components/States";
import { UnansweredNotice } from "@/components/UnansweredNotice";
import { FormField, MoneyField } from "@/components/FormField";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useEveryoneInside } from "@/features/attendance/api";
import { isGuestVisit } from "@/features/attendance/holder";
import { useMember } from "@/features/members/api";
import type { PaymentMethod } from "@/features/payments/api";
import { ConfirmPaymentDialog } from "@/features/payments/components/ConfirmPaymentDialog";
import { PaymentMethodField } from "@/features/payments/components/PaymentMethodField";
import { amountProblem } from "@/features/payments/schemas";
import { useAutomaticWallet, walletShare } from "@/features/wallets/automatic";
import { AutomaticWalletNote } from "@/features/wallets/components/AutomaticWalletNote";
import { toneAction, toneButton } from "@/lib/edges";
import { errorMessage, errorMessages, fieldErrors } from "@/lib/errors";
import { formatMoney } from "@/lib/format";
import { isPositiveMoney, normalizeMoney, subtractMoney } from "@/lib/money";
import { cn } from "@/lib/utils";

import { cafeLimits, useCreateCafeOrder, useSellableProducts, type PaymentInput } from "../api";
import {
  addToCart,
  cartSummary,
  cartTotal,
  removeFromCart,
  setQuantity,
  type CartLine,
} from "../cart";
import { CafeMemberPicker } from "../components/CafeMemberPicker";
import { CartLines } from "../components/CartLines";
import { ProductGrid } from "../components/ProductGrid";
import { isOrderAlreadyEntered, useOrderRequest } from "../orderRequest";

/** Blank or zero, as typed or as worked out. */
function isNothing(amount: string): boolean {
  return /^[0.]*$/.test(normalizeMoney(amount).trim());
}

/** `65000.00` → `65000`: the total as the money box would hold it, without a fraction of nothing. */
function asTyped(amount: string): string {
  return amount.replace(/\.00$/, "");
}

/** A failed request as one Persian sentence: the field messages if there are any, else the code's. */
function problemText(problem: unknown): string {
  const perField = Object.values(fieldErrors(problem));

  return perField.length > 0 ? perField.join(" ") : errorMessage(problem);
}

/**
 * The till (BUSINESS_RULES.md §8). Products on one side, the cart and the payment on the other.
 *
 * Who is buying lives in the URL (`/cafe?member=…`, or `/cafe?guest=…` for a guest's visit), so the
 * member profile can open the till with its member already chosen. Everything else — the cart, the amount — lives only here until the
 * order is sent: a cart is not a record of anything.
 *
 * The money follows §8:
 * - a walk-in customer pays the whole total there and then, so the amount is the total and
 *   cannot be changed;
 * - a member may pay all of it, some of it, or none of it; whatever is not paid comes off their
 *   wallet by itself as far as that goes (§18), and the rest stays on their account. The amount starts
 *   at what the wallet does not cover, the whole total without one, and follows it until somebody
 *   types in the box.
 * - a guest who is inside (§7 *Guest visit*) is chosen from the guests listed under the search; the
 *   order goes on their visit under their name and, like a member's, may be left unpaid, to be
 *   settled in their locker's box before they leave.
 *
 * Whenever money is taken, the desk picks the method (none is chosen in advance) and answers "was
 * the money received?" before the order is sent (§5). An order that takes no money, left on a
 * member's account or paid by their wallet, asks neither: what comes off the wallet stands above the
 * button.
 *
 * An order whose answer is lost in an outage may be written all the same. The cart stays, the desk is
 * told, and sending it again writes it once (`useOrderRequest`).
 */
export function CafeTillPage() {
  const [params, setParams] = useSearchParams();
  const memberId = params.get("member") ?? "";
  const guestVisitId = params.get("guest") ?? "";
  const member = useMember(memberId, { enabled: memberId !== "" });
  const inside = useEveryoneInside();
  const guestsInside = (inside.data ?? []).filter(isGuestVisit);
  const guest = guestsInside.find((row) => row.attendanceId === guestVisitId) ?? null;
  const products = useSellableProducts();
  const createOrder = useCreateCafeOrder();

  const [cart, setCart] = useState<CartLine[]>([]);
  // Null: the box follows what is left to pay. A string: what somebody typed, blank included.
  const [amountText, setAmountText] = useState<string | null>(null);
  // «این بار از کیف پول کم نشود».
  const [leaveTicked, setLeaveTicked] = useState(false);
  // Empty until the desk picks one: no method is chosen in advance.
  const [method, setMethod] = useState<PaymentMethod | "">("");
  const [referenceNumber, setReferenceNumber] = useState("");
  const [amountError, setAmountError] = useState<string | undefined>(undefined);
  const [methodError, setMethodError] = useState<string | undefined>(undefined);
  // The payment waiting for "was the money received?"; the order is not sent before the answer.
  const [toConfirm, setToConfirm] = useState<PaymentInput | null>(null);
  const [notice, setNotice] = useState<{ kind: "success" | "destructive"; text: string } | null>(
    null,
  );

  const customer = memberId === "" ? null : (member.data ?? null);
  const isGuest = guestVisitId !== "";
  const isWalkIn = memberId === "" && !isGuest;
  const order = useOrderRequest({
    memberId: memberId === "" ? null : memberId,
    attendanceId: isGuest ? guestVisitId : undefined,
  });
  // After a lost answer the wallet may be empty because of this very order, which is then sent again
  // the way it was: so is what was said of the wallet, or the amount would no longer be the same.
  const inDoubt = order.unanswered !== null;
  const sentWith = order.unanswered?.wallet;
  const wallet = useAutomaticWallet(
    customer?.id ?? null,
    createOrder.isPending || inDoubt,
    sentWith?.balance,
  );
  const leaveWallet = sentWith?.leave ?? leaveTicked;
  // Who an unpaid balance goes under: the member's account, or the guest's visit.
  const buyerName = isGuest ? (guest?.guestName ?? "مهمان") : (customer?.fullName ?? "عضو");
  const total = cartTotal(cart);
  const walletPays = leaveWallet ? "0" : (wallet ?? "0");
  // The same cart rung up again after a reload: what was handed over the first time, not a new sum.
  const isTheSentOrder = order.unanswered?.amount === total;
  const shownAmount =
    isWalkIn || amountText === null
      ? isTheSentOrder && sentWith !== undefined
        ? sentWith.handedOver
        : asTyped(walletShare(total, walletPays).owed)
      : amountText;
  // Nothing is handed over then, so the desk is not asked how.
  const walletPaysAll =
    !isWalkIn &&
    walletPays !== "0" &&
    isNothing(shownAmount) &&
    isNothing(walletShare(total, walletPays).owed);
  const inCart = new Map(cart.map((line) => [line.productId, line.quantity]));

  function chooseMember(id: string | null) {
    setParams(id === null ? {} : { member: id }, { replace: true });
    forgetAmount();
  }

  function chooseGuest(attendanceId: string | null) {
    setParams(attendanceId === null ? {} : { guest: attendanceId }, { replace: true });
    forgetAmount();
  }

  /** The next buyer: their own amount, and their own wallet. */
  function forgetAmount() {
    setAmountText(null);
    setAmountError(undefined);
    setLeaveTicked(false);
  }

  /** The payment to send, null for "all of it on the account", or a reason to stop and its box. */
  function paymentToSend():
    { payment: PaymentInput | null } | { problem: string; field: "amount" | "method" } {
    const amount = isWalkIn ? total : normalizeMoney(shownAmount).trim();
    const reference = referenceNumber.trim() === "" ? null : referenceNumber.trim();

    if (!isWalkIn) {
      // Blank or zero: nothing handed over, the whole order goes on the account.
      if (isNothing(amount)) {
        return { payment: null };
      }

      const problem = amountProblem(shownAmount);
      if (problem !== null) {
        return { problem, field: "amount" };
      }
      if (subtractMoney(total, amount).startsWith("-")) {
        return { problem: errorMessages["CafeOrders.PaidMoreThanTheOrder"]!, field: "amount" };
      }
    }

    if (method === "") {
      return { problem: "روش پرداخت را انتخاب کنید.", field: "method" };
    }

    return { payment: { amount, method, referenceNumber: reference } };
  }

  /** Checks the form. Money goes to the "was it received?" box first; an order on account goes straight out. */
  function placeOrder() {
    setNotice(null);
    setAmountError(undefined);
    setMethodError(undefined);

    const decided = paymentToSend();
    if ("problem" in decided) {
      if (decided.field === "amount") {
        setAmountError(decided.problem);
      } else {
        setMethodError(decided.problem);
      }
      return;
    }

    if (decided.payment === null) {
      void send(null);
    } else {
      setToConfirm(decided.payment);
    }
  }

  /** The order is written: an empty cart, for whoever comes next. */
  function finish(text: string) {
    setNotice({ kind: "success", text });
    setCart([]);
    setMethod("");
    setReferenceNumber("");
    // The next customer at the counter is somebody else until the desk says otherwise.
    chooseMember(null);
  }

  async function send(payment: PaymentInput | null) {
    try {
      const what = {
        amount: total,
        items: cartSummary(cart),
        wallet: isWalkIn
          ? undefined
          : { balance: wallet, leave: leaveWallet, handedOver: shownAmount },
      };
      const saved = await order.send(what, (requestId) =>
        createOrder.mutateAsync({
          memberId: isWalkIn || isGuest ? null : memberId,
          attendanceId: isGuest ? guestVisitId : undefined,
          items: cart.map((line) => ({ productId: line.productId, quantity: line.quantity })),
          payment,
          requestId,
          leaveWallet,
        }),
      );

      // All that is paid beyond what was handed over came off the member's wallet by itself.
      const taken =
        saved.memberId === null ? "0" : subtractMoney(saved.netPaid, payment?.amount ?? "0");
      const offTheWallet = isPositiveMoney(taken) ? ` ${formatMoney(taken)} از کیف پول کم شد.` : "";

      const onAccount = isPositiveMoney(saved.outstanding)
        ? saved.guestName !== null
          ? ` ${formatMoney(saved.outstanding)} به نام ${saved.guestName} ماند و پیش از خروج تسویه می‌شود.`
          : ` ${formatMoney(saved.outstanding)} به حساب ${saved.memberFullName ?? "عضو"} رفت.`
        : "";
      finish(`سفارش ${formatMoney(saved.totalAmount)} ثبت شد.${offTheWallet}${onAccount}`);
    } catch (problem) {
      if (isOrderAlreadyEntered(problem)) {
        finish(errorMessage(problem));
        return;
      }
      setNotice({ kind: "destructive", text: problemText(problem) });
      // A product switched off since the grid loaded is the likeliest reason; show today's menu.
      void products.refetch();
    } finally {
      setToConfirm(null);
    }
  }

  // What is not handed over now. Blank or zero hands over nothing, which is no mistake here (§8).
  const handedOver = isPositiveMoney(normalizeMoney(shownAmount)) ? shownAmount : "0";
  const notHandedOver =
    isWalkIn || (handedOver !== "0" && amountProblem(handedOver) !== null)
      ? ""
      : subtractMoney(total, normalizeMoney(handedOver));
  const isUnderTheTotal = isPositiveMoney(notHandedOver);

  return (
    <div className="space-y-6">
      {/* The other two cafe pages on the banner, edged like «عضو جدید» on the members' (13.2i). */}
      <PageHero
        title="بوفه"
        actions={
          <>
            <Button asChild variant="ghost" className={toneAction}>
              <Link to={paths.cafeOrders}>
                <ReceiptText aria-hidden />
                سفارش‌ها
              </Link>
            </Button>
            <Button asChild variant="ghost" className={toneAction}>
              <Link to={paths.cafeMenu}>
                <ClipboardList aria-hidden />
                منوی بوفه
              </Link>
            </Button>
          </>
        }
      />

      {notice !== null && (
        <Alert variant={notice.kind} role={notice.kind === "success" ? "status" : "alert"}>
          {notice.text}
        </Alert>
      )}

      <div className="grid items-start gap-4 lg:grid-cols-[1fr_24rem]">
        <Card edge>
          <CardContent>
            {products.isPending && <LoadingState />}
            {products.isError && (
              <Alert variant="destructive">{errorMessage(products.error)}</Alert>
            )}
            {products.isSuccess && (
              <ProductGrid
                products={products.data}
                inCart={inCart}
                onPick={(product) => {
                  if (!inCart.has(product.id) && cart.length >= cafeLimits.maxItems) {
                    setNotice({
                      kind: "destructive",
                      text: errorMessages["CafeOrders.TooManyItems"]!,
                    });
                    return;
                  }
                  setCart((current) => addToCart(current, product));
                }}
              />
            )}
          </CardContent>
        </Card>

        <Card edge>
          <CardHeader>
            <CardTitle>سبد خرید</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <CafeMemberPicker
              member={customer}
              onChange={(picked) => chooseMember(picked === null ? null : picked.id)}
              guests={guestsInside}
              guest={guest}
              onGuestChange={(picked) => chooseGuest(picked === null ? null : picked.attendanceId)}
            />
            {isGuest && inside.isSuccess && guest === null && (
              <Alert variant="destructive">این مهمان دیگر داخل باشگاه نیست.</Alert>
            )}
            {memberId !== "" && member.isPending && (
              <LoadingState className="py-2">در حال بارگذاری عضو…</LoadingState>
            )}
            {memberId !== "" && member.isError && (
              <Alert variant="destructive">{errorMessage(member.error)}</Alert>
            )}

            {order.unanswered !== null && (
              <UnansweredNotice
                what="سفارش"
                request={order.unanswered}
                onStartNew={order.startNew}
              />
            )}

            <CartLines
              cart={cart}
              onQuantityChange={(productId, quantity) =>
                setCart((current) => setQuantity(current, productId, quantity))
              }
              onRemove={(productId) => setCart((current) => removeFromCart(current, productId))}
            />

            <div className="flex items-center justify-between border-t pt-3 text-lg font-bold">
              <span>جمع کل</span>
              <span>{formatMoney(total)}</span>
            </div>

            {cart.length > 0 && (
              <form
                className="space-y-3"
                noValidate
                onSubmit={(event) => {
                  event.preventDefault();
                  placeOrder();
                }}
              >
                <MoneyField
                  label="مبلغ دریافتی (تومان)"
                  value={shownAmount}
                  disabled={isWalkIn}
                  optional={!isWalkIn}
                  error={amountError}
                  onChange={(text) => {
                    setAmountText(text);
                    setAmountError(undefined);
                  }}
                />
                {isWalkIn ? (
                  <p className="text-sm text-muted-foreground">
                    مشتری آزاد باید همین حالا کامل پرداخت کند. برای ثبت به حساب، عضو را انتخاب کنید.
                  </p>
                ) : (
                  // With a wallet to take it from, the note below says where each part goes.
                  isUnderTheTotal &&
                  handedOver !== "0" &&
                  (wallet === null || leaveWallet) && (
                    <p className="text-sm">
                      {formatMoney(notHandedOver)}{" "}
                      {isGuest ? `به نام ${buyerName} می‌ماند.` : `به حساب ${buyerName} می‌رود.`}
                    </p>
                  )
                )}
                <AutomaticWalletNote
                  balance={wallet}
                  amount={isUnderTheTotal ? notHandedOver : "0"}
                  leave={leaveWallet}
                  isSent={inDoubt}
                  onLeaveChange={(leave) => {
                    setLeaveTicked(leave);
                    // What is left to pay is another amount now.
                    setAmountText(null);
                    setAmountError(undefined);
                  }}
                />

                {!walletPaysAll && (
                  <>
                    <PaymentMethodField
                      value={method}
                      error={methodError}
                      onChange={(event) => {
                        setMethod(event.target.value as PaymentMethod | "");
                        setMethodError(undefined);
                      }}
                    />
                    <FormField
                      label="شماره پیگیری (اختیاری)"
                      dir="ltr"
                      autoComplete="off"
                      value={referenceNumber}
                      onChange={(event) => setReferenceNumber(event.target.value)}
                    />
                  </>
                )}

                <Button
                  type="submit"
                  variant="ghost"
                  className={cn(toneButton, "w-full")}
                  size="lg"
                  disabled={
                    createOrder.isPending ||
                    (memberId !== "" && customer === null) ||
                    (isGuest && guest === null)
                  }
                >
                  {createOrder.isPending
                    ? "در حال ثبت…"
                    : inDoubt
                      ? "همان سفارش است؛ دوباره ثبت کن"
                      : "ثبت سفارش"}
                </Button>
              </form>
            )}
          </CardContent>
        </Card>
      </div>

      <ConfirmPaymentDialog
        payment={toConfirm}
        pending={createOrder.isPending}
        onConfirm={() => {
          if (toConfirm !== null) {
            void send(toConfirm);
          }
        }}
        onCancel={() => setToConfirm(null)}
      />
    </div>
  );
}
