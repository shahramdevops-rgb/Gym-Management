import { CircleCheck, CircleX, Clock } from "lucide-react";
import type { ReactNode } from "react";
import { Link, useParams, useSearchParams } from "react-router";

import { LoadingState } from "@/components/States";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { errorMessage } from "@/lib/errors";
import { formatDate, formatMoney, toPersianDigits } from "@/lib/format";

import { SiteFrame } from "../components/SiteFrame";
import { sitePaths } from "../paths";
import { planLabel } from "../records/labels";
import { isUnknownPurchase, useMyPurchase, type MyPurchase } from "./api";

/**
 * What became of a purchase (BUSINESS_RULES.md §17, roadmap 17.3), where the member lands when they
 * are back from the bank: the plan with its days, not known yet (and asked again by itself), not
 * paid, or paid and not accepted. The gym's record decides which; `?cancelled` in the address, what the
 * bank said on the way back, only chooses the words of a payment that is still open.
 */
export function PurchasePage() {
  const { purchaseId = "" } = useParams();

  return (
    <SiteFrame>
      <h1 className="text-xl font-bold">نتیجهٔ خرید</h1>
      {purchaseId === "" ? <UnknownPurchase /> : <Purchase purchaseId={purchaseId} />}
    </SiteFrame>
  );
}

/**
 * The same address in a browser nobody is signed in to: an app installed on an iPhone may open the
 * bank in a browser of its own, which does not know the member. They have just paid, so the sign-in
 * screen alone would read as if it were lost.
 */
export function SignedOutPurchase() {
  return (
    <SiteFrame>
      <h1 className="text-xl font-bold">نتیجهٔ خرید</h1>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="نتیجه را در اپ ببینید"
      >
        این مرورگر شما را نمی‌شناسد. اپ باشگاه را باز کنید: اگر پرداخت کرده باشید، پلن تازه در
        «اشتراک من» است. دوباره پرداخت نکنید.
      </Outcome>
      <Button asChild variant="outline" className="w-full">
        <Link to={sitePaths.signIn}>ورود در همین مرورگر</Link>
      </Button>
    </SiteFrame>
  );
}

function Purchase({ purchaseId }: { purchaseId: string }) {
  const purchase = useMyPurchase(purchaseId);
  const [search] = useSearchParams();

  if (purchase.data === undefined) {
    if (isUnknownPurchase(purchase.error)) {
      return (
        <>
          <Alert variant="destructive">{errorMessage(purchase.error)}</Alert>
          <UnknownPurchase />
        </>
      );
    }
    // By the count, not by the error of now: it is cleared each time the page asks again, and the
    // words would come and go every few seconds.
    return purchase.errorUpdateCount > 0 ? <NotReached /> : <LoadingState />;
  }

  switch (purchase.data.status) {
    case "Paid":
      return <Paid purchase={purchase.data} />;
    case "Failed":
      return <NotPaid />;
    case "NotAccepted":
      return <NotAccepted />;
    default:
      return purchase.data.isBeingVerified ? (
        <BeingVerified />
      ) : search.has("cancelled") ? (
        <NotPaid />
      ) : (
        <NotKnownYet />
      );
  }
}

function Paid({ purchase }: { purchase: MyPurchase }) {
  return (
    <>
      <Outcome icon={<CircleCheck aria-hidden className="text-success" />} title="پلن شما ثبت شد">
        {planLabel({
          totalSessions: purchase.sessionCount,
          durationDays: purchase.durationDays,
          isSingleSession: false,
        })}
      </Outcome>
      <Card accent={false} className="shadow-raised">
        <CardContent>
          <dl className="divide-y text-sm">
            <Row term="شروع">{formatDate(purchase.startDate)}</Row>
            <Row term="پایان">{formatDate(purchase.endDate)}</Row>
            {Number(purchase.discountAmount) > 0 && (
              <Row term="تخفیف">{formatMoney(purchase.discountAmount)}</Row>
            )}
            <Row term="پرداخت">{formatMoney(purchase.amount)}</Row>
            {purchase.referenceNumber !== null && (
              <Row term="شمارهٔ پیگیری">
                <span dir="ltr">{toPersianDigits(purchase.referenceNumber)}</span>
              </Row>
            )}
          </dl>
        </CardContent>
      </Card>
      <HomeButton />
    </>
  );
}

function BeingVerified() {
  return (
    <>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="پرداخت شما رسید"
      >
        بانک هنوز آن را تأیید نهایی نکرده است. پلن معمولاً تا چند دقیقهٔ دیگر ثبت می‌شود و همین‌جا
        دیده می‌شود. دوباره نخرید.
      </Outcome>
      <HomeButton />
    </>
  );
}

function NotReached() {
  return (
    <>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="نتیجه هنوز به گوشی شما نرسیده"
      >
        ارتباط با باشگاه برقرار نشد. اگر پرداخت کرده‌اید، دوباره نخرید: همین صفحه خودش باز می‌پرسد و
        نتیجه را نشان می‌دهد.
      </Outcome>
      <HomeButton />
    </>
  );
}

function NotKnownYet() {
  return (
    <>
      <Outcome
        icon={<Clock aria-hidden className="text-muted-foreground" />}
        title="نتیجهٔ پرداخت هنوز معلوم نیست"
      >
        اگر پرداخت کرده‌اید، دوباره نخرید: تا چند دقیقهٔ دیگر نتیجه همین‌جا دیده می‌شود. اگر پرداخت
        را نیمه‌کاره رها کرده‌اید، می‌توانید از نو شروع کنید.
      </Outcome>
      <HomeButton />
      <BuyAgainButton quiet />
    </>
  );
}

function NotPaid() {
  return (
    <>
      <Outcome icon={<CircleX aria-hidden className="text-destructive" />} title="پرداخت انجام نشد">
        پلنی ثبت نشد و بدهی‌ای هم ندارید. اگر با این حال پولی از کارتتان کم شده، دوباره نخرید و چند
        دقیقهٔ دیگر این صفحه را ببینید.
      </Outcome>
      <BuyAgainButton />
      <HomeButton quiet />
    </>
  );
}

function NotAccepted() {
  return (
    <>
      <Outcome icon={<CircleX aria-hidden className="text-destructive" />} title="این خرید ثبت نشد">
        وقتی پرداخت کردید، دیگر نمی‌شد این پلن را به شما فروخت؛ مثلاً پلن دیگری برایتان ثبت شده بود.
        باشگاه این پول را برنداشت و به کارتتان برمی‌گردد. اگر برنگشت، به پذیرش خبر دهید.
      </Outcome>
      <HomeButton />
    </>
  );
}

function UnknownPurchase() {
  return (
    <>
      <p className="text-sm leading-7 text-muted-foreground">
        اگر پولی از کارتتان کم شده و پلن تازه در «اشتراک من» نیست، چند دقیقه صبر کنید و بعد به پذیرش
        خبر دهید.
      </p>
      <HomeButton />
    </>
  );
}

function Outcome({
  icon,
  title,
  children,
}: {
  icon: ReactNode;
  title: string;
  children: ReactNode;
}) {
  return (
    <div role="status" className="space-y-3 text-center [&_svg]:mx-auto [&_svg]:size-14">
      {icon}
      <h2 className="text-lg font-bold">{title}</h2>
      <p className="leading-7 text-muted-foreground">{children}</p>
    </div>
  );
}

function Row({ term, children }: { term: string; children: ReactNode }) {
  return (
    <div className="flex items-baseline justify-between gap-3 py-2 first:pt-0 last:pb-0">
      <dt className="text-muted-foreground">{term}</dt>
      <dd className="font-medium">{children}</dd>
    </div>
  );
}

function HomeButton({ quiet = false }: { quiet?: boolean }) {
  return (
    <Button asChild variant={quiet ? "ghost" : "default"} className="w-full">
      <Link to={sitePaths.home}>صفحهٔ اول</Link>
    </Button>
  );
}

function BuyAgainButton({ quiet = false }: { quiet?: boolean }) {
  return (
    <Button asChild variant={quiet ? "ghost" : "default"} className="w-full">
      <Link to={sitePaths.buy}>خرید دوباره</Link>
    </Button>
  );
}
