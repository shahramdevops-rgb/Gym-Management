import { useState } from "react";

import { LoadingState } from "@/components/States";
import { UnansweredNotice } from "@/components/UnansweredNotice";
import { DialogSuccess } from "@/components/DialogSuccess";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { dialogActionsClassName } from "@/components/ui/dialogActions";
import { PurchaseTile, PurchaseTileSummary } from "@/features/attendance/components/PurchaseTile";
import { PaymentStatusBadge } from "@/features/payments/components/PaymentStatusBadge";
import { useAutomaticWallet, walletTakenText } from "@/features/wallets/automatic";
import { AutomaticWalletNote } from "@/features/wallets/components/AutomaticWalletNote";
import { errorMessage } from "@/lib/errors";
import { formatMoney, toPersianDigits } from "@/lib/format";
import { addMoney, isPositiveMoney } from "@/lib/money";
import { cn } from "@/lib/utils";

import { cafeLimits, useCreateCafeOrder, useSellableProducts, type CafeOrder } from "../api";
import {
  addToCart,
  cartSummary,
  cartTotal,
  removeFromCart,
  setQuantity,
  type CartLine,
} from "../cart";
import { isOrderAlreadyEntered, useOrderRequest } from "../orderRequest";
import { CafeOrdersTable } from "./CafeOrdersTable";
import { CartLines } from "./CartLines";
import { ProductGrid } from "./ProductGrid";

interface VisitCafeBoxProps {
  attendanceId: string;
  /** The visit's holder; `id` is `null` for a guest (BUSINESS_RULES.md §7 *Guest visit*). */
  member: { id: string | null; fullName: string };
  /** The visit's standing orders, as the board already carries them. */
  orders: CafeOrder[];
}

/**
 * The بوفه slot of one visit in its locker's box — the cafe's twin of the هوازی box
 * (BUSINESS_RULES.md §8). What the member picks up while inside goes on their account, tied to
 * this visit, and check-out lists it back to them before they leave. The till ties its own orders
 * for a member who is inside to the same visit, so both show here.
 *
 * A guest's purchase goes under their name instead, on the visit and on no account, and must be
 * paid before they leave (§7 *Guest visit*).
 *
 * Like the هوازی box, the slot holds only a summary and every form opens in a dialog. A purchase
 * ends on a success step that lists what was saved, from the server's answer rather than the cart,
 * so the desk can check it against what was handed over.
 */
export function VisitCafeBox({ attendanceId, member, orders }: VisitCafeBoxProps) {
  const isGuest = member.id === null;
  const [open, setOpen] = useState<"add" | "orders" | "done" | null>(null);
  const [saved, setSaved] = useState<CafeOrder | null>(null);
  const [announcement, setAnnouncement] = useState<string | null>(null);
  // Over the list of purchases, when what was sent turned out to be on it already.
  const [alreadyEntered, setAlreadyEntered] = useState<string | null>(null);

  // What the payment and cancel forms in the orders list report. `aria-live` without
  // `role="status"` on purpose: the role would make every row's hidden span answer to "the page's
  // status message" and shadow the page's own; `aria-live="polite"` is what does the announcing.
  const announcer = (
    <span aria-live="polite" aria-atomic="true" className="sr-only">
      {announcement}
    </span>
  );

  const total = addMoney(...orders.map((order) => order.totalAmount));
  const netPaid = addMoney(...orders.map((order) => order.netPaid));
  const outstanding = addMoney(...orders.map((order) => order.outstanding));
  const status = !isPositiveMoney(outstanding)
    ? "Paid"
    : isPositiveMoney(netPaid)
      ? "Partial"
      : "Unpaid";

  return (
    <>
      {announcer}

      <PurchaseTile
        kind="cafe"
        onClick={() => setOpen(orders.length === 0 ? "add" : "orders")}
        ariaLabel={orders.length === 0 ? "بوفه" : `بوفه: ${formatMoney(total)}`}
        summary={
          orders.length > 0 && (
            <PurchaseTileSummary
              amount={formatMoney(total)}
              badge={<PaymentStatusBadge status={status} />}
            />
          )
        }
      />

      <Dialog
        open={open !== null}
        onOpenChange={(next) => {
          if (!next) {
            setOpen(null);
            setAlreadyEntered(null);
          }
        }}
      >
        <DialogContent
          className={open === "done" ? undefined : "sm:max-w-3xl"}
          fullScreenOnPhone={open !== null && open !== "done"}
        >
          {open === "done" && saved !== null && (
            <DialogSuccess
              title="خرید بوفه ثبت شد"
              description={
                isGuest ? `به نام مهمان، ${member.fullName}` : `به حساب ${member.fullName}`
              }
              onClose={() => setOpen(null)}
            >
              <SavedOrder order={saved} />
            </DialogSuccess>
          )}

          {(open === "add" || open === "orders") && (
            <DialogHeader>
              <DialogTitle>بوفه — {member.fullName}</DialogTitle>
              <DialogDescription>
                {open === "add"
                  ? isGuest
                    ? "خرید به نام مهمان ثبت می‌شود و پیش از خروج باید پرداخت شود."
                    : "خرید به حساب عضو ثبت می‌شود و هنگام خروج به او نشان داده می‌شود."
                  : `خریدهای این مراجعه: ${formatMoney(total)}`}
              </DialogDescription>
            </DialogHeader>
          )}

          {open === "orders" && (
            <div className="space-y-3">
              {alreadyEntered !== null && (
                <Alert variant="success" role="status">
                  {alreadyEntered}
                </Alert>
              )}
              <CafeOrdersTable orders={orders} showCustomer={false} onDone={setAnnouncement} />
              <Button
                size="sm"
                onClick={() => {
                  setAlreadyEntered(null);
                  setOpen("add");
                }}
              >
                خرید دیگر
              </Button>
            </div>
          )}

          {open === "add" && (
            <VisitPurchaseForm
              attendanceId={attendanceId}
              memberId={member.id}
              onDone={(order) => {
                setSaved(order);
                setOpen("done");
              }}
              onAlreadyEntered={(text) => {
                setAlreadyEntered(text);
                setOpen("orders");
              }}
              onCancel={() => setOpen(orders.length === 0 ? null : "orders")}
            />
          )}
        </DialogContent>
      </Dialog>
    </>
  );
}

/** The order as the server saved it: each line with its quantity and price, and the total. */
function SavedOrder({ order }: { order: CafeOrder }) {
  return (
    <div className="space-y-2 rounded-md border p-3 text-sm">
      <ul className="space-y-1" aria-label="اقلام ثبت‌شده">
        {order.items.map((item) => (
          <li key={item.id} className="flex items-center justify-between gap-4">
            <span>
              {item.productName} × {toPersianDigits(item.quantity)}
            </span>
            <span>{formatMoney(item.lineTotal)}</span>
          </li>
        ))}
      </ul>
      <div className="flex items-center justify-between border-t pt-2 font-bold">
        <span>جمع</span>
        <span>{formatMoney(order.totalAmount)}</span>
      </div>
      {/* Nothing is handed over in this box, so whatever is paid came off the wallet (§18). */}
      {isPositiveMoney(order.netPaid) && <p>{walletTakenText(order.totalAmount, order.netPaid)}</p>}
    </div>
  );
}

interface VisitPurchaseFormProps {
  attendanceId: string;
  /** `null` for a guest: the order names the visit only. */
  memberId: string | null;
  onDone: (order: CafeOrder) => void;
  /** It was written the first time, when its answer was lost. */
  onAlreadyEntered: (text: string) => void;
  onCancel: () => void;
}

/**
 * The till's grid and cart, for one member or guest inside the gym. No money is taken here: the order
 * comes off the member's wallet by itself as far as that goes (§18), and the rest goes on the account
 * (`payment: null`), to be taken at check-out or whenever the member settles, like a هوازی charge. A
 * guest's order goes on the visit and is settled in their box.
 */
function VisitPurchaseForm({
  attendanceId,
  memberId,
  onDone,
  onAlreadyEntered,
  onCancel,
}: VisitPurchaseFormProps) {
  const products = useSellableProducts();
  const createOrder = useCreateCafeOrder();
  const request = useOrderRequest({ memberId, attendanceId });
  const [cart, setCart] = useState<CartLine[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [leaveTicked, setLeaveTicked] = useState(false);
  // After a lost answer it is sent again as it was, whatever that order has done to the wallet (§8).
  const inDoubt = request.unanswered !== null;
  const sentWith = request.unanswered?.wallet;
  const wallet = useAutomaticWallet(memberId, createOrder.isPending || inDoubt, sentWith?.balance);
  const leaveWallet = sentWith?.leave ?? leaveTicked;

  const inCart = new Map(cart.map((line) => [line.productId, line.quantity]));

  async function submit() {
    setError(null);
    try {
      const sent = {
        amount: cartTotal(cart),
        items: cartSummary(cart),
        wallet: { balance: wallet, leave: leaveWallet, handedOver: "0" },
      };
      const order = await request.send(sent, (requestId) =>
        createOrder.mutateAsync({
          memberId,
          attendanceId,
          items: cart.map((line) => ({ productId: line.productId, quantity: line.quantity })),
          payment: null,
          requestId,
          leaveWallet,
        }),
      );
      onDone(order);
    } catch (problem) {
      if (isOrderAlreadyEntered(problem)) {
        onAlreadyEntered(errorMessage(problem));
        return;
      }
      setError(errorMessage(problem));
      void products.refetch();
    }
  }

  return (
    // On a phone (13.1c) one column, and the cart's box dissolves into it (`contents`) so its total
    // and buttons can stay at the bottom of the screen under the products, not after all of them.
    <div className="grid gap-4 lg:grid-cols-[1fr_16rem]">
      <div>
        {products.isPending && <LoadingState />}
        {products.isError && <Alert variant="destructive">{errorMessage(products.error)}</Alert>}
        {products.isSuccess && (
          <ProductGrid
            products={products.data}
            inCart={inCart}
            onPick={(product) => {
              if (!inCart.has(product.id) && cart.length >= cafeLimits.maxItems) {
                return;
              }
              setCart((current) => addToCart(current, product));
            }}
          />
        )}
      </div>

      <div className="space-y-3 max-lg:contents">
        <CartLines
          cart={cart}
          onQuantityChange={(productId, quantity) =>
            setCart((current) => setQuantity(current, productId, quantity))
          }
          onRemove={(productId) => setCart((current) => removeFromCart(current, productId))}
        />
        <div className={cn("space-y-3", dialogActionsClassName)}>
          <div className="flex items-center justify-between border-t pt-3 font-bold max-lg:border-t-0 max-lg:pt-0">
            <span>جمع</span>
            <span>{formatMoney(cartTotal(cart))}</span>
          </div>
          {cart.length > 0 && (
            <AutomaticWalletNote
              balance={wallet}
              amount={cartTotal(cart)}
              leave={leaveWallet}
              onLeaveChange={setLeaveTicked}
              isSent={inDoubt}
            />
          )}
          {error !== null && <Alert variant="destructive">{error}</Alert>}
          {request.unanswered !== null && (
            <UnansweredNotice
              what="سفارش"
              request={request.unanswered}
              onStartNew={request.startNew}
            />
          )}
          <div className="flex gap-2">
            <Button
              disabled={cart.length === 0 || createOrder.isPending}
              onClick={() => void submit()}
            >
              {createOrder.isPending
                ? "در حال ثبت…"
                : request.unanswered !== null
                  ? "همان است؛ دوباره ثبت کن"
                  : memberId === null
                    ? "ثبت به نام مهمان"
                    : "ثبت به حساب عضو"}
            </Button>
            <Button variant="ghost" onClick={onCancel}>
              انصراف
            </Button>
          </div>
        </div>
      </div>
    </div>
  );
}
