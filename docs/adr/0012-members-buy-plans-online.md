# 0012. Sell plans online in the members' app, through one payment core shared with the shop

- Status: Accepted
- Date: 2026-12-24

## Context

On 2026-12-24 (1405/10/03) the developer, who is also the gym's Owner, decided that a member can
choose and buy their own plan online (roadmap Phase 17, BUSINESS_RULES.md §17). Until now every
plan is sold at the desk by a signed-in staff user.

What makes this a decision rather than a feature:

- **The money is the gym's own.** ADR 0011 keeps the shop's money out of every sum of the panel. A
  plan sold online is the same income as a plan sold at the desk, so it has to be in the member's
  history, the dashboard and the reports, and still be told apart from money the desk took.
- **No staff user is there.** `Payment.ReceivedByUserId` is required today and always names a staff
  user; the buyer is a site account, which is not an Identity user (ADR 0010).
- **Money moves through an outside party.** The gateway can take a payment the system never hears
  about (the member closes the browser), or report the same one twice.
- **The gateway belongs to a domain, and the members' app is on another host.** Zarinpal, by
  Shaparak's rule, wants both the page that starts a payment and the page it returns to on the
  domain the gateway is registered for, and refuses or suspends otherwise (errors -14 and -18). The
  eNamad and the gateway are for `pasargadgymplus.ir`; members sign in on
  `app.pasargadgymplus.ir`.
- ADR 0011 already chose Zarinpal behind an `IPaymentGateway` for the shop, not built yet (16.6).

## Decision

**Members buy in the app; the payment passes through a page on the main domain; one payment core
serves plans now and the shop later; the plan and its payment are written only once the server has
verified the payment.**

- **One place to buy: the members' app.** The main domain shows the prices and explains them, and
  its button leads into the app, which already knows who the member is. The main domain gets no
  sign-in for this.
- **A pay page on the main domain** (`pasargadgymplus.ir/pay/…`) sends the member on to Zarinpal,
  and Zarinpal returns to the same domain, which sends them back to the app. It must be a real page
  that navigates by itself or by a press: an HTTP redirect would keep the app's address as the
  referrer, which is exactly what Zarinpal refuses.
- **Each attempt is a row of its own** (`online_payments`): who, what is being bought, the amount
  fixed at the start, its status, Zarinpal's authority and its reference, both unique in the
  database (the reference is not, see *Settled while building* below). The row knows what it pays for, so the shop's orders can use the same table and core.
- **The browser's return is never believed.** It only tells the server to ask Zarinpal. The
  subscription and its `Payment` are then written in one transaction with the attempt's new status,
  so verifying twice records once. Verification is asked for as manual on each request, so that a
  payment the system could not record goes back to the member instead of being kept.
- **A background job settles what never came back**, by asking Zarinpal about attempts still open.
- **A fourth payment method, `Online` («درگاه»)**, which only the payment core writes.
  `ReceivedByUserId` becomes nullable, with a check constraint that it is empty exactly when a
  payment is `Online`. Existing rows all have a user and are not touched.
- **Zarinpal is called with `HttpClient`**, no new package. Its sandbox is used until the real
  merchant account exists, and buying stays closed on the server by a setting until then.

## Alternatives considered

- **Buying on the main domain.** No hop between hosts, and the gateway's rule is met by itself. Not
  chosen: the member would sign in a second time on a second host, that host would have to reach the
  sign-in and the member's records, and whoever installed the app would be sent out of it to buy.
- **Starting the payment straight from the app's host.** Simplest. Not chosen: Zarinpal names a
  sub-domain among its remedies but nowhere says plainly that one counts as the registered domain,
  and the price of being wrong is a suspended gateway.
- **Writing the plan first, unpaid, and paying it after.** It would reuse the desk's flow as it is.
  Rejected: every abandoned payment would leave the member a plan they did not buy and a debt they
  do not owe, on dates that block the next sale.
- **A system user as the receiver of online payments.** No column changes. Rejected: a staff account
  nobody signs in to would show up in the staff list and in every "by whom", and would say
  something untrue.
- **A separate payment core for each of plans and the shop.** Each could move alone. Rejected: the
  hard part (verify once, settle the lost ones) would be written and tested twice.

## Consequences

- The main domain reaches more than the shop's path (ADR 0011): read-only prices, and the pay
  page's start and return. Each is named one by one in the Caddyfile, never as a wider rule, and
  `PublicHostShopTests` grows with them. Nothing of the staff's becomes reachable there.
- Endpoints open to the internet change money's state, so they carry no trust: the return endpoint
  takes only Zarinpal's authority, and answers the same whoever calls it.
- Every place that lists payment methods (reports, dashboard, history, the site's labels) learns the
  fourth, and every place that reads the receiver has to expect none.
- A payment can be verified while its plan can no longer be sold (the member was deactivated in
  between). That case needs a rule and a place where the Owner sees it (settled below).
- Until 17.5 the sandbox proves the code, not the bank: the first real purchase is a test of its
  own.
- The fee of each online sale is the gym's, so an online plan brings in slightly less than the same
  plan at the desk; the panel records the price, not what Zarinpal settles.

## Settled while building (task 17.2, 1405/10/03)

Confirmed by the developer with the task's plan; the rules are in BUSINESS_RULES.md §17.

- **The order is ask, check, verify, record.** The gateway is asked first (`inquiry`), which changes
  nothing. Only then is the member's right to buy checked again, and only then is the money accepted
  (`verify`). Before the verify the gym can still say no without owing a refund; after it the plan is
  always written. That answers the case left open above, and there is nothing for the Owner to look
  for: a refused payment has no money in the gym's hands.
- **The gym's yes is written down before the verify is sent** (`accepted_at`). A verify can reach
  Zarinpal and its answer be lost; without the note, an attempt that looks unfinished could be
  closed as failed, or as not accepted, while the gym holds its money. Found by the review.
- **The bank's reference is not unique in the database.** The authority and the link to the resulting
  `Payment` are, and they are what stops double recording. A unique reference could only ever do
  harm, by refusing to record money that has come.
- **A refund of an online plan names its staff user.** The check constraint is therefore "no receiver
  exactly when the row is a *payment* by `Online`", not "when it is `Online`": someone at the desk
  decides to give the money back, and who it was matters.
- **No lock is held while the gateway is asked.** It may take 15 seconds, and the desk would wait
  for it. Two callers may both verify, since the gateway says yes to both (100, then 101); the one that
  takes the member's lock second reads the row again, finds it paid and writes nothing.
- **Amounts are sent in Rials with `currency: IRR`.** The guide gives the verify amount in Rials only,
  so both requests use the one unit it documents for both.
- **An older release cannot read an online payment.** `Online` is stored as text and read back into
  an enum. Rolling back past 17.2 is safe only while no online payment has been written, which holds
  until buying opens (17.5).

## Settled while building (task 17.3, 1405/10/03)

- **A new purchase begins with a question about the old ones** (1405/10/04). `POST …/purchases` settles
  the member's open purchases before it opens another, so the answer to «did I pay?» no longer
  depends on the browser coming back or on the job's next turn. The price is a request that may ask
  the bank a few questions first; it is bounded in number and in time, and no answer lets it go on.
- **The server says where the member goes to pay** (`payUrl`), not the app. The app does not know
  which gateway is used, and the pretend one can lead to a page of its own without a trace of it in
  the public site or the Caddyfile.
- **The authority travels after the `#`** of the pay page's address, which no browser sends to a
  server, so it is in no log. The page builds the bank's address from two hosts written in its own
  script and the authority's shape; whatever a link to it carries, it leads only to Zarinpal.
- **A cancelled payment may stay `IN_BANK`** (seen in the sandbox: `Status=NOK` in the return, `IN_BANK`
  from the inquiry). The return's `Status` is therefore passed on to the result page as a word, and
  still decides nothing: the attempt stays open until the gateway closes it or a day has passed.
- **The end-to-end stack is not Production.** Buying on the fake gateway is refused in Production, and
  a setting that lifts the refusal would be one wrong line away from selling plans for nothing on the
  real server. Another environment name for the throwaway stack keeps the refusal whole.

## Settled while building (task 17.4, 1405/10/04)

Confirmed by the developer with the task's plan; the rules are in BUSINESS_RULES.md §17.

- **The refund is written with the cancel, the transfer is recorded later.** Two facts, two moments:
  the plan and its income are gone the moment it is cancelled, and the money reaches the card some
  days after. One step for both would mean either a cancel that waits for the bank or a tracking
  number typed before there is one. The price is money in between that only a person can finish, so it
  stays in «نیاز به اقدام» until it is.
- **The transfer lives on the purchase (`online_payments`), not on the refund.** A payment is never
  edited (§5), and the refund is one. The purchase already knows the card the money came from; it now
  also points at the refund it owes (`refund_payment_id`, unique) and holds the transfer's number,
  moment and user. The database refuses a refund of an unpaid purchase and a half-filled transfer.
- **«درگاه» is sent always and shown when it is not zero.** The report returns all four methods, so its
  shape does not depend on the day; the page and the SMS leave the line out. A gym that has sold
  nothing online sees what it saw before.
- **The sums had to learn the method too.** «دریافتی», today's summary and the daily report add up the
  methods they know, so an online payment was in the revenue and in none of the three until the
  fourth was added to that list. Buying was closed, so no real figure was ever wrong.

## Settled while building (task 17.7, 1405/10/06)

The rules are in BUSINESS_RULES.md §17 *Paying a debt*.

- **A third purpose instead of a second core.** A debt is asked about, accepted, verified and recorded like a
  plan. The row now says what it is for (`purpose`); before, "no sessions" meant a charge, which a third
  kind would have broken in silence.
- **What was read is kept with the payment** (`online_payment_items`), not only its sum. A debt moves while
  the member is at the bank, and "is it still owed exactly so?" can only be asked item by item.
- **After the gym's yes nothing goes back by itself**, so what the desk is paid or cancels in those seconds
  needs a place that is neither lost nor a second payment of one thing. It is the member's wallet, which
  they and the desk both see. An error in a log was the other choice, and nobody at the gym reads one.
- **The transfer moved from the purchase to a table of its own** (`online_refunds`), replacing 17.4's columns
  on `online_payments`: one payment of three debts can owe money back three times, on three days. The
  migration carries every transfer over, both ways.
- **An older release cannot read a payment of a debt**, as with `Online` itself: rolling back past 17.7 is
  safe only while nobody has paid one.

## Changed by task 18.11 (1405/10/06)

- **The gateway's money goes to the member's wallet with the cancel**, and leaves from there by bank transfer.
  `online_refunds` and the list in «نیاز به اقدام» (17.4, 17.7 above) are gone. ADR 0013 has the reasons.
