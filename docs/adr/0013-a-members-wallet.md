# 0013. Give members a wallet, kept as rows of the payments table

- Status: Accepted
- Date: 2026-12-24

## Context

On 2026-12-24 (1405/10/03) the developer, who is also the gym's Owner, decided that members get a
wallet (کیف پول) on the site, and that whoever wants can charge it from there (roadmap Phase 18,
BUSINESS_RULES.md §18). ADR 0008 had rejected one on 2026-09-23, for three reasons that are still
true and now need an answer each:

- **"Money arrived" and "money earned" part ways.** A charge arrives today and is spent next month.
  Counted at both ends, the same money is revenue twice.
- **Debt would become a net figure** instead of a list of named items.
- **Refunds gain a second destination**: back to the card, or back to the wallet.

ADR 0008 also set the condition for a later wallet: its balance is calculated from its movements,
never kept in a column.

What the code says today, read before this was written:

- What is paid of an item is always the sum of its payments, whatever their method. A payment from
  the wallet, written as an ordinary `Payment` on the item, leaves debt, payment status, the receipt
  SMS and «مانده» correct with no change.
- Cancelling and voiding refund per payment method (three refunders). A refund with the method
  "wallet" therefore comes out of them by itself.
- The financial report counts every payment as money that arrived, and lists three fixed methods.
- Every payment is taken to be on one of three items. Two queries read one that is on neither a
  subscription nor a service charge as a cafe order's, and three find whose money it is only through
  its item.
- Every handler that pays or refunds for a member takes that member's row lock, except the cafe
  till's sale, which has not needed it so far.
- فروشگاه, آنالیز and متفرقه are someone else's money, taken at the gym's desk (§12).

## Decision

**A wallet is not a table. It is the rows of `payments` that name whose wallet they move, and its
balance is their sum.**

- **One new column, `wallet_member_id`**, on the existing table. It is set on the four kinds of row
  that move a wallet, and empty on every other:

  | Movement | The row | Balance |
  |---|---|---|
  | Charge (شارژ) | a payment by cash, card, transfer or the gateway, on no item | up |
  | Giving back (پس دادن موجودی) | a refund by cash, card or transfer, on no item, with its reason | down |
  | Paying from it | a payment with the method `Wallet`, on an item | down |
  | Return to it | a refund with the method `Wallet`, on a cancelled or voided item | up |

- **A check constraint keeps the shape**: a row is either on exactly one item, and then it names a
  wallet exactly when its method is `Wallet`; or it is on no item, and then it names a wallet and its
  method is not `Wallet`. Every row that exists today already obeys it.
- **A second new column, `wallet_request_id`** (added with 18.4), on the two kinds of row that are
  on no item. A charge sent twice looks exactly like two real charges, and there is no item whose
  debt would refuse the second. So the form names each try with a key of its own, and a unique index
  lets it in once.
- **The balance is calculated, never stored**, under the member's lock when it is about to be spent.
- **Money is counted once, on the day it arrives.** Figures that say what came in count charges and
  leave out the method `Wallet`; figures that say what is paid of a sale count the method `Wallet`
  and never see a charge. §18 *In the reports* lists which figure is which.
- **Debt is never netted against a balance.** Both are shown, and what moves between them is always a
  payment on an item. Until 1405/10/06 (2026-12-27) the desk or the member chose each one; since then the
  wallet also pays by itself, as the developer asked: what the desk records for its member, and their open
  debts when it is charged (§18 *By itself*, 18.8). It is still one ordinary row per item, so nothing in
  this decision changes but who starts it.
- **Charging online uses the payment core of ADR 0012** (roadmap 17.2): an attempt that pays for a
  charge instead of a plan. The wallet does not get a gateway path of its own. Built in 18.6 in the same
  table: an online payment with no number of sessions is a charge. It is never "not accepted", since the
  gym has no reason to refuse money for the member's own wallet once the bank has taken it.
- **Two switches, both off when it is released**: the wallet, and charging it online.
- This replaces the "no wallet" part of ADR 0008. The rest of 0008 stands: nothing is edited or
  deleted, and debt stays a list of named items.

## Alternatives considered

- **A `wallet_movements` table beside `payments`.** The usual shape, and easy to read alone.
  Rejected: money that arrives would live in two tables, so every report would have to join both,
  and one that forgot would come out short with nothing to say so. Paying from the wallet would also
  be two rows, one in each table, that must agree forever; a refunder that wrote only one would lose
  a member's money.
- **A balance column on the member.** Fastest to read. Rejected as in ADR 0008: one missed update
  and it disagrees with its own history.
- **Counting revenue when the wallet is spent**, not when it is charged, as an accountant would.
  Rejected: «دریافتی» is what the Owner checks against the drawer and the card reader at night, and
  the gym already counts a plan on the day it is paid, not over the weeks it is used. The dashboard
  shows what the gym still owes on wallets instead, so the figure is not read as earned.
- **Only buying a plan online, no wallet** (Phase 17 as it stands). Less to build and nothing to
  hold for anyone. Not chosen: the developer wants members to be able to keep money ready on the
  site and spend it at the gym.

## Consequences

- Easier: the drawer, "by whom" and the histories need no second source, because a charge is in the
  table they already read. A cancelled item paid from the wallet returns its money by the rule that
  exists, "back the way it came": the refunders already go method by method, and only have to name
  the wallet on the row (18.3). A refund that forgets it fails loudly rather than losing the money.
- **Five places must learn the row with no item** before the first one is written, and the compiler
  finds none of them; tests have to:
  - the financial report (`GetFinancialReportHandler`) would count a charge as the cafe's money;
  - the gym's payment history (`ListPaymentsHandler`) would fail, the whole page with it;
  - the member's own history (`ListMemberPaymentsHandler`, the site app's too), the gym history's
    member filter (`PaymentRows`) and the audit log by member (`AuditMembers`) would not show it.
- **"Never below zero" is a sum over rows**, so no check constraint can hold it, the same as "never
  overpaid" (§5). The member's lock holds it, the cafe till has to start taking that lock, and a
  test with two payments at once proves it.
- **17.2 and 18.1 change the same files**: the payment, its methods, its configuration and the
  financial report. They are not built at the same time, and the second starts by merging the first.
- ADR 0012 planned `ReceivedByUserId` to be empty exactly when a payment is `Online`. A member who
  pays for a plan from the wallet in the app has no staff user either, so the rule becomes: cash,
  card and transfer always name a user, the gateway never does, and the wallet may do either.
- **After the first wallet row, the version before cannot be brought back** with
  `./server.sh rollback`: it does not know the method or the row. The way out is a fix forward. With
  the switches off no such row can be written, so the release itself stays safe to undo.
- The gym now holds money that belongs to members. What the law asks of that is not settled: the
  Central Bank's 1399 rules left closed-loop wallets out, and its new draft (Aban 1405, still under
  consultation) sorts them as "operational" wallets, covered or not by four criteria without
  numbers. Zarinpal's terms do not mention charging a wallet. Read in the press (Mehr, 24 Azar
  1405) and on Zarinpal's terms page, not in the draft itself. Charging online was to stay off until
  Zarinpal had been asked; on 1405/10/06 the developer decided that it waits for nobody's leave (§18
  *Before charging online opens*).

## Changed by task 18.11 (1405/10/06): what is cancelled goes to the wallet first

The developer's rule: whatever is cancelled, its money goes to the member's wallet, and whether it leaves the
gym is a second decision, made there. The rules are in BUSINESS_RULES.md §18.

- **One row, not two.** The money of a cancelled plan paid by card could be a refund by card and a charge of
  the wallet at the same moment. Every sum over all payments would stay right, but «بازگشت» would show money
  that never left the drawer and the staff member's row a refund they did not give, and two rows would have to
  agree forever. Instead it is the row the wallet already had (a refund with the method `Wallet` on the item),
  with one more fact: `arrived_by`, how the money had been paid. The figures by method and by person need no
  change at all; only the figures by source ask for it, to move the amount to «شارژ کیف پول».
- **"It never came" is an entry that names the one it undoes** (`undoes_payment_id`, unique), with the method
  of the payment. Two entries that cancel each other out leave the drawer right and the history whole, and the
  index lets it be said once.
- **`online_refunds` is gone after two days** (17.4, 17.7). The wallet is the place where money waits for the
  Owner, for every way of paying, so a second waiting list for one of them had nothing left to do. It was
  dropped before it ever reached the server; the migration still carries its rows both ways, since a
  developer's database has them.
- **The price**: a cancel is a use of the wallet, whatever its switches say. So "with the switches off no wallet
  row can be written, and the release can be rolled back" holds only until the first cancel of something paid.
