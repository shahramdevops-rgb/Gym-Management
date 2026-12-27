import { CircleCheck, CircleX, Clock } from "lucide-react";
import type { ReactNode } from "react";
import { Link, useParams, useSearchParams } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { formatMoney, toPersianDigits } from "@/lib/format";

import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { planOfCharge, useNewBalance } from "../wallet/onlineCharge";
import { isUnknownPurchase, useMyPurchase, type MyPurchase } from "./api";
import { HomeButton, Outcome, OutcomeRow, PlanBought } from "./Outcome";

/** What the page calls the thing paid for, and what it tells someone who may have paid already. */
interface Words {
  title: string;
  notFound: string;
  whenVerified: string;
  dontPayAgain: string;
  nothingWritten: string;
  /** «If money left your card and …», to someone whose payment the gym does not know. */
  notThere: string;
  /** «If you have paid, …», to someone this browser does not know. */
  isThere: string;
}

const planWords: Words = {
  title: "نتیجهٔ خرید",
  notFound: "این خرید پیدا نشد.",
  whenVerified: "پلن معمولاً تا چند دقیقهٔ دیگر ثبت می‌شود و همین‌جا دیده می‌شود.",
  dontPayAgain: "دوباره نخرید",
  nothingWritten: "پلنی ثبت نشد و بدهی‌ای هم ندارید.",
  notThere: "پلن تازه در «اشتراک من» نیست",
  isThere: "پلن تازه در «اشتراک من» است",
};

const chargeWords: Words = {
  title: "نتیجهٔ شارژ",
  notFound: "این شارژ پیدا نشد.",
  whenVerified: "پول معمولاً تا چند دقیقهٔ دیگر در کیف پولتان می‌نشیند و همین‌جا دیده می‌شود.",
  dontPayAgain: "دوباره شارژ نکنید",
  nothingWritten: "چیزی به کیف پولتان اضافه نشد.",
  notThere: "در «کیف پول من» نیست",
  isThere: "پولتان در «کیف پول من» است",
};

const debtWords: Words = {
  title: "نتیجهٔ پرداخت",
  notFound: "این پرداخت پیدا نشد.",
  whenVerified: "بدهی‌تان معمولاً تا چند دقیقهٔ دیگر تسویه می‌شود و همین‌جا دیده می‌شود.",
  dontPayAgain: "دوباره پرداخت نکنید",
  nothingWritten: "بدهی‌تان مثل قبل است.",
  notThere: "هنوز در «بدهی من» است",
  isThere: "آن بدهی دیگر در «بدهی من» نیست",
};

const wordsFor: Record<MyPurchase["purpose"], Words> = {
  Plan: planWords,
  WalletCharge: chargeWords,
  Debt: debtWords,
};

/**
 * What became of a purchase (BUSINESS_RULES.md §17, roadmap 17.3), where the member lands when they
 * are back from the bank: the plan with its days, not known yet (and asked again by itself), not
 * paid, or paid and not accepted. The gym's record decides which; `?cancelled` in the address, what the
 * bank said on the way back, only chooses the words of a payment that is still open.
 *
 * The same page tells what became of a charge of the wallet (§18, roadmap 18.6) and of a debt paid at the
 * bank (17.7), each in its own words. The record says which of the three it is; until it has come,
 * `?charge` or `?debt` in the address does.
 */
export function PurchasePage() {
  const { purchaseId = "" } = useParams();
  const words = useWordsOfTheAddress();

  return (
    <SiteFrame>
      {purchaseId === "" ? (
        <>
          <Title words={words} />
          <UnknownPurchase words={words} />
        </>
      ) : (
        <Purchase purchaseId={purchaseId} />
      )}
    </SiteFrame>
  );
}

/**
 * The same address in a browser nobody is signed in to: an app installed on an iPhone may open the
 * bank in a browser of its own, which does not know the member. They have just paid, so the sign-in
 * screen alone would read as if it were lost.
 */
export function SignedOutPurchase() {
  const words = useWordsOfTheAddress();

  return (
    <SiteFrame>
      <Title words={words} />
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="نتیجه را در اپ ببینید"
      >
        {`این مرورگر شما را نمی‌شناسد. اپ باشگاه را باز کنید: اگر پرداخت کرده باشید، ${words.isThere}. دوباره پرداخت نکنید.`}
      </Outcome>
      <Button asChild variant="outline" className="w-full">
        <Link to={sitePaths.signIn}>ورود در همین مرورگر</Link>
      </Button>
    </SiteFrame>
  );
}

function useWordsOfTheAddress(): Words {
  const [search] = useSearchParams();

  return search.has("charge") ? chargeWords : search.has("debt") ? debtWords : planWords;
}

function Title({ words }: { words: Words }) {
  return <h1 className="text-xl font-bold">{words.title}</h1>;
}

function Purchase({ purchaseId }: { purchaseId: string }) {
  const purchase = useMyPurchase(purchaseId);
  const wordsOfTheAddress = useWordsOfTheAddress();

  if (purchase.data !== undefined) {
    const words = wordsFor[purchase.data.purpose];

    return (
      <>
        <Title words={words} />
        <Answered purchase={purchase.data} words={words} />
      </>
    );
  }

  return (
    <>
      <Title words={wordsOfTheAddress} />
      {isUnknownPurchase(purchase.error) ? (
        <>
          <Alert variant="destructive">{wordsOfTheAddress.notFound}</Alert>
          <UnknownPurchase words={wordsOfTheAddress} />
        </>
      ) : // By the count, not by the error of now: it is cleared each time the page asks again, and the
      // words would come and go every few seconds.
      purchase.errorUpdateCount > 0 ? (
        <NotReached words={wordsOfTheAddress} />
      ) : (
        <LoadingState />
      )}
    </>
  );
}

function Answered({ purchase, words }: { purchase: MyPurchase; words: Words }) {
  const [search] = useSearchParams();

  switch (purchase.status) {
    case "Paid":
      return <Paid purchase={purchase} />;
    case "Failed":
      return <NotPaid purchase={purchase} words={words} />;
    case "NotAccepted":
      return <NotAccepted purchase={purchase} />;
    default:
      return purchase.isBeingVerified ? (
        <BeingVerified words={words} />
      ) : search.has("cancelled") ? (
        <NotPaid purchase={purchase} words={words} />
      ) : (
        <NotKnownYet purchase={purchase} words={words} />
      );
  }
}

function Paid({ purchase }: { purchase: MyPurchase }) {
  const { sessionCount, durationDays, startDate, endDate } = purchase;
  if (purchase.purpose === "Debt") {
    return <DebtPaid payment={purchase} />;
  }
  if (sessionCount === null || durationDays === null) {
    return <Charged charge={purchase} />;
  }

  return (
    <PlanBought plan={{ sessionCount, durationDays, startDate, endDate }}>
      {Number(purchase.discountAmount) > 0 && (
        <OutcomeRow term="تخفیف">{formatMoney(purchase.discountAmount)}</OutcomeRow>
      )}
      <OutcomeRow term="پرداخت">{formatMoney(purchase.amount)}</OutcomeRow>
      <ReferenceRow purchase={purchase} />
    </PlanBought>
  );
}

/** The money is on the wallet. Someone who charged it for a plan goes on to that plan from here. */
function Charged({ charge }: { charge: MyPurchase }) {
  const plan = planOfCharge(charge.id);
  useNewBalance();

  return (
    <>
      <Outcome
        icon={<CircleCheck aria-hidden className="text-success" />}
        title="کیف پولتان شارژ شد"
      >
        {Number(charge.settledDebt ?? 0) > 0
          ? `از ${formatMoney(charge.amount)} شارژ، اول بدهی‌تان به باشگاه پرداخت شد.`
          : `${formatMoney(charge.amount)} به کیف پولتان اضافه شد.`}
      </Outcome>
      <Card accent={false} className="shadow-raised">
        <CardContent>
          <dl className="divide-y text-sm">
            {Number(charge.settledDebt ?? 0) > 0 && (
              <OutcomeRow term="تسویهٔ بدهی">{formatMoney(charge.settledDebt)}</OutcomeRow>
            )}
            <OutcomeRow term="موجودی کیف پول">{formatMoney(charge.walletBalance)}</OutcomeRow>
            <ReferenceRow purchase={charge} />
          </dl>
        </CardContent>
      </Card>
      {plan === null ? (
        <LinkButton to={sitePaths.wallet}>کیف پول من</LinkButton>
      ) : (
        <LinkButton to={sitePaths.buySessions(plan.sessions, plan.code)}>
          {`ادامهٔ خرید پلن ${toPersianDigits(plan.sessions)} جلسه`}
        </LinkButton>
      )}
      <HomeButton quiet />
    </>
  );
}

/** What was owed is paid. A part the desk was paid for in those same minutes is on the wallet instead. */
function DebtPaid({ payment }: { payment: MyPurchase }) {
  const onWallet = Number(payment.amount) - Number(payment.settledDebt ?? 0);
  useNewBalance();

  return (
    <>
      <Outcome
        icon={<CircleCheck aria-hidden className="text-success" />}
        title={
          Number(payment.settledDebt ?? 0) > 0 ? "بدهی‌تان پرداخت شد" : "پول به کیف پولتان رفت"
        }
      >
        {onWallet > 0
          ? `در همین فاصله ${formatMoney(onWallet)} از این بدهی در باشگاه تسویه یا لغو شده بود؛ آن مبلغ به کیف پولتان اضافه شد.`
          : `${formatMoney(payment.amount)} از بدهی‌تان به باشگاه کم شد.`}
      </Outcome>
      <Card accent={false} className="shadow-raised">
        <CardContent>
          <dl className="divide-y text-sm">
            <OutcomeRow term="پرداخت">{formatMoney(payment.amount)}</OutcomeRow>
            {Number(payment.remainingDebt ?? 0) > 0 && (
              <OutcomeRow term="بدهی مانده">{formatMoney(payment.remainingDebt)}</OutcomeRow>
            )}
            <ReferenceRow purchase={payment} />
          </dl>
        </CardContent>
      </Card>
      <HomeButton />
    </>
  );
}

function ReferenceRow({ purchase }: { purchase: MyPurchase }) {
  return (
    purchase.referenceNumber !== null && (
      <OutcomeRow term="شمارهٔ پیگیری">
        <span dir="ltr">{toPersianDigits(purchase.referenceNumber)}</span>
      </OutcomeRow>
    )
  );
}

function BeingVerified({ words }: { words: Words }) {
  return (
    <>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="پرداخت شما رسید"
      >
        {`بانک هنوز آن را تأیید نهایی نکرده است. ${words.whenVerified} ${words.dontPayAgain}.`}
      </Outcome>
      <HomeButton />
    </>
  );
}

function NotReached({ words }: { words: Words }) {
  return (
    <>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="نتیجه هنوز به گوشی شما نرسیده"
      >
        {`ارتباط با باشگاه برقرار نشد. اگر پرداخت کرده‌اید، ${words.dontPayAgain}: همین صفحه خودش باز می‌پرسد و نتیجه را نشان می‌دهد.`}
      </Outcome>
      <HomeButton />
    </>
  );
}

function NotKnownYet({ purchase, words }: { purchase: MyPurchase; words: Words }) {
  return (
    <>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="نتیجهٔ پرداخت هنوز معلوم نیست"
      >
        {`اگر پرداخت کرده‌اید، ${words.dontPayAgain}: تا چند دقیقهٔ دیگر نتیجه همین‌جا دیده می‌شود. اگر پرداخت را نیمه‌کاره رها کرده‌اید، می‌توانید از نو شروع کنید.`}
      </Outcome>
      <HomeButton />
      <AgainButton purchase={purchase} quiet />
    </>
  );
}

function NotPaid({ purchase, words }: { purchase: MyPurchase; words: Words }) {
  return (
    <>
      <Outcome icon={<CircleX aria-hidden className="text-destructive" />} title="پرداخت انجام نشد">
        {`${words.nothingWritten} اگر با این حال پولی از کارتتان کم شده، ${words.dontPayAgain} و چند دقیقهٔ دیگر این صفحه را ببینید.`}
      </Outcome>
      <AgainButton purchase={purchase} />
      <HomeButton quiet />
    </>
  );
}

/** A plan or a debt: a charge the bank has taken is always the member's (§18). */
function NotAccepted({ purchase }: { purchase: MyPurchase }) {
  const isDebt = purchase.purpose === "Debt";

  return (
    <>
      <Outcome
        icon={<CircleX aria-hidden className="text-destructive" />}
        title={isDebt ? "این پرداخت ثبت نشد" : "این خرید ثبت نشد"}
      >
        {isDebt
          ? "وقتی پرداختتان رسید، این بدهی دیگر مثل قبل نبود (مثلاً در باشگاه تسویه یا لغو شده بود) یا پرداخت دیگری از شما هنوز در حال تأیید بود. هر چه هنوز بدهکار باشید در «بدهی من» هست."
          : "وقتی پرداخت کردید، دیگر نمی‌شد این پلن را به شما فروخت؛ مثلاً پلن دیگری برایتان ثبت شده بود."}{" "}
        باشگاه این پول را برنداشت و به کارتتان برمی‌گردد. اگر برنگشت، به پذیرش خبر دهید.
      </Outcome>
      <HomeButton />
    </>
  );
}

function UnknownPurchase({ words }: { words: Words }) {
  return (
    <>
      <p className="text-sm leading-7 text-muted-foreground">
        {`اگر پولی از کارتتان کم شده و ${words.notThere}، چند دقیقه صبر کنید و بعد به پذیرش خبر دهید.`}
      </p>
      <HomeButton />
    </>
  );
}

/** Where it was begun: the plans, the debt, or for a charge the plan it was for or the wallet. */
function AgainButton({ purchase, quiet = false }: { purchase: MyPurchase; quiet?: boolean }) {
  if (purchase.purpose === "Debt") {
    return (
      <LinkButton to={sitePaths.debt} quiet={quiet}>
        پرداخت دوباره
      </LinkButton>
    );
  }
  if (purchase.purpose === "Plan") {
    return (
      <LinkButton to={sitePaths.buy} quiet={quiet}>
        خرید دوباره
      </LinkButton>
    );
  }
  const plan = planOfCharge(purchase.id);

  return (
    <LinkButton
      to={plan === null ? sitePaths.wallet : sitePaths.buySessions(plan.sessions, plan.code)}
      quiet={quiet}
    >
      شارژ دوباره
    </LinkButton>
  );
}

function LinkButton({
  to,
  quiet = false,
  children,
}: {
  to: string;
  quiet?: boolean;
  children: ReactNode;
}) {
  return (
    <Button asChild variant={quiet ? "ghost" : "default"} className="w-full">
      <Link to={to}>{children}</Link>
    </Button>
  );
}
