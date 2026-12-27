# SMS texts

The wording of every SMS the gym sends (BUSINESS_RULES.md §10). Agreed with the developer on
1405/07/14 (2026-10-06), task 10.1.

The wording lives **in the code** (`SmsText` in `Gym.Domain/Notifications`), and the system sends
the whole text with Kavenegar's `sms/send` from the gym's dedicated line. These were first written
as Kavenegar templates, but Kavenegar refused every template (the gym's site was not up yet), so the
gym is buying a dedicated line, which needs none (decided 1405/07/16; not bought yet on
1405/07/17, since buying it needs identity verification and a business licence). Changing a text is a release: change it
here and in `SmsText` together, and the domain tests that hold each text.

## The values

Numbers and dates are written the way the app shows them: Persian digits, the Jalali date as
`۱۴۰۵/۰۷/۲۰`, an amount with thousands separators (`٬`) and no space.

`{name}` is the member's **first name only** (decided with the developer on 1405/07/27, task 10.13):
the first word of the full name, or the word after it when the first is «سید» («سید محمد احمدی» →
«محمد»), cut at 100 characters (`SmsText.FirstName`). Messages written before keep the full name
they were written with. A long payee is **simply cut short** (decided with the developer when these
were templates): its first 9 words, then the first 100 characters (`SmsText.Fit`).

**Length:** a Persian SMS holds 70 characters in one part and 67 in each part of a longer one; each
part is paid for. The lengths below take a 10-character name and a 20-character payee, and include
the opt-out line. The developer decided that length is not a concern for these four.

## The opt-out line

Every text ends with a line of its own holding **`لغو11`**: English digits, no space (decided with
the developer on 1405/07/26, 2026-10-18). Kavenegar adds it to every message from the gym's line
anyway, as the first messages showed; written here, the history holds what reached the phone and
Kavenegar does not add a second one. `SmsText.OptOut`. Messages written before keep their text.

## The texts

`{name}` and the other braces mark where a value goes. Each text below is followed by the line
`لغو11`, left out here.

### Subscription running out (`SubscriptionExpiring`, to the member)

```
{name} عزیز، اشتراک شما در باشگاه پاسارگاد {end date} به پایان می‌رسد و فقط {sessions left} جلسه از آن مانده است.
```

- The end date and not "n days left", which would read «۰ روز دیگر» on the last day.
- The sessions left on the day it is written, added by the developer on 1405/08/01 (task 10.17).
- About 100 characters: still two parts, as before the sessions were added.

### Few sessions left (`LowSessions`, to the member)

```
{name} عزیز، فقط {sessions left} جلسه از اشتراک شما در باشگاه پاسارگاد مانده است.
```

- About 77 characters: two parts.

### Birthday (`Birthday`, to the member)

One text, chosen by the developer on 1405/07/27 (2026-10-19), task 10.8. It is always sent 1 to 7
days before the birthday, never on the day, and tells the member of the free visit
(BUSINESS_RULES.md §7 *Birthday visit*). It replaced two texts, one for the day itself and one
«پیشاپیش»; messages written before keep their text.

```
{name} عزیز سلام، {month/day} روز تولدته؛ اون روز مهمون باشگاه پاسارگاد هستی و ورودت رایگانه. پیشاپیش تولدت مبارک رفیق!!
```

- Rewritten by the developer on 1405/08/01 (2026-10-23) in spoken Persian. The first text
  (1405/07/27) was «{name} عزیز، {month/day} روز تولد شماست؛ آن روز مهمان باشگاه پاسارگاد هستید و
  ورودتان رایگان است. پیشاپیش تولدتان مبارک!». Messages written before keep their text.

- `{month/day}`: the birthday's Jalali month and day **without the year** (the developer,
  1405/07/27), e.g. `۰۷/۱۶` (`SmsText.MonthAndDay`, as in the daily report); `۱۲/۲۹` for someone
  born on 30 Esfand in a year without it.
- About 118 characters with a 10-character name: two parts.

### Cheque or instalment coming due (`PayableDue`, to the Owner)

```
یادآوری {چک or قسط}: {amount} تومان، سررسید {date}، به {payee}
```

- `{date}`: the date written on the cheque or the instalment's due day (Jalali).
- `{amount}`: in Toman, e.g. `۱۲٬۵۰۰٬۰۰۰`.
- About 78 characters: two parts. One SMS for each cheque and each instalment.

### Daily report (`DailyReport`, to the Owner)

Agreed with the developer on 1405/07/27 (2026-10-19), task 10.7. Sent every day at the time the
Owner chooses (22:45 at first; task 10.17) about that same day (BUSINESS_RULES.md §10 *The daily report*).

```
گزارش باشگاه پاسارگاد {month/day}
ورود: {check-ins}
پلن: {plans sold}، تک‌جلسه: {single visits sold}
دریافتی: {received} هزار تومان
نقد: {cash}
کارت: {card}
انتقال: {bank transfer}
```

- `{month/day}`: the Jalali month and day without the year, e.g. `۰۷/۲۷` (`SmsText.MonthAndDay`).
- The amounts are **thousands of Toman**, each rounded on its own to the nearest thousand, 500 rounded
  away from zero (`SmsText.Thousands`): `۱۲٬۳۴۵٬۶۰۰` تومان is written `۱۲٬۳۴۶`. A figure below zero
  (more refunded than taken) carries the app's minus sign with a left-to-right mark before it, as
  `formatMoney` writes it.
- **The `نقد` line is left out on a day with no cash**; `کارت` and `انتقال` are always there.
- No SMS for a day with nothing (every figure zero).
- About 125 characters for a busy day: two parts. Written in full Toman it would be about 136, three
  parts; that is why the developer took the zeros off.

### Subscription receipt (`SubscriptionReceipt`, to the member)

Agreed with the developer on 1405/07/27 (2026-10-19), task 10.9. Sent when a plan becomes fully paid
(BUSINESS_RULES.md §10 *The subscription receipt*).

```
{name} عزیز، اشتراک {sessions} جلسه‌ای شما در باشگاه پاسارگاد از {start} تا {end} ثبت و {price} تومان کامل پرداخت شد. سپاس!
```

A plan queued behind another, whose dates are not settled yet (§4), has its days instead of dates:

```
{name} عزیز، اشتراک {sessions} جلسه‌ای شما در باشگاه پاسارگاد ({days} روز، پس از اشتراک فعلی) ثبت و {price} تومان کامل پرداخت شد. سپاس!
```

- `{start}` and `{end}`: the Jalali month and day **without the year** (the developer chose it), e.g.
  `۰۷/۲۷` (`SmsText.MonthAndDay`).
- `{price}`: the subscription's price in Toman, e.g. `۱٬۲۰۰٬۰۰۰`.
- About 125 characters with a 10-character name, two parts; about 135 for a queued plan, three. The
  developer took «مبلغ» and «پایان» out to keep the first one in two parts (1405/07/27).

### Welcome (`Welcome`, to the member)

Chosen by the developer on 1405/07/27 (2026-10-19), task 10.10. Sent when a member's first plan is
sold (BUSINESS_RULES.md §10 *The welcome*).

```
درود بر {name} عزیز، به باشگاه پاسارگاد خوش اومدی، امیدوارم ساعات خوشی رو توی باشگاه داشته باشی
```

- Rewritten by the developer on 1405/08/01 (2026-10-23) in spoken Persian; the first text was
  «{name} عزیز، به باشگاه پاسارگاد خوش آمدید!». As typed by the developer, with «ب» read as «به» and a
  space after the comma.
- Nothing in it would be wrong for a member moved over from the paper notebook, who gets it too.
- About 99 characters with a 10-character name: two parts (the first text was one).

### Debt reminder (`DebtReminder`, to the member)

Chosen by the developer on 1405/07/27 (2026-10-19), task 10.11. Sent once per debt, when the
member's oldest unpaid sale is the settings' number of days old and their whole debt is at least the
minimum amount (BUSINESS_RULES.md §10 *The debt reminder*).

```
{name} عزیز، مانده حساب شما در باشگاه پاسارگاد {amount} تومان است. لطفاً در مراجعه بعدی تسویه بفرمایید. سپاس!
```

- `{amount}`: the member's whole open account in Toman, newer sales included, e.g. `۱٬۲۵۰٬۰۰۰`.
- Friendly rather than harsh, as asked; a shorter text (without «لطفاً … بفرمایید») was offered and
  would still take two parts, so the developer kept the polite one.
- About 120 characters with a 10-character name: two parts.

### Absence (`Absence`, to the member)

Chosen by the developer on 1405/07/27 (2026-10-19), task 10.12, and rewritten by the developer on
1405/08/01 (2026-10-23). Sent once per absence, to an active member with a usable plan who has not
come for the settings' number of days, counted from the last visit or from the plan's start
(BUSINESS_RULES.md §10 *The absence SMS*).

```
{name} عزیز، جات توی باشگاه پاسارگاد خالیه! {days} روزه که باشگاه نیومدی و منتظر حضور گرمت هستیم!
```

- Friendly, with no offer in it (planned that way by the developer, 1405/07/15). Spoken Persian on
  purpose, unlike the other kinds.
- `{days}` is how long this member has really been away (`Absence.DaysAway`, the same count as
  «دیگر نمی‌آید»), not the settings' number: someone already away 23 days when the kind is turned on
  reads ۲۳. Chosen by the developer over the settings' number, which would say «بیشتر از ۱۰» on the
  very day it is exactly 10.
- About 106 characters with a 10-character name: two parts. The first text (1405/07/27,
  «{name} عزیز، جای شما در باشگاه پاسارگاد خالی است!») was one part; the developer accepted twice the
  cost for this one.

### Welcome back (`WelcomeBack`, to the member)

Chosen by the developer on 1405/08/04 (2026-10-26), task 10.20. Sent half an hour after the
member's first visit after an absence SMS that reached the phone (BUSINESS_RULES.md §10 *The
welcome back*). **Six texts, in turn**: a member's first welcome back is the first, the second the
second, and after the sixth it starts again (`SmsText.WelcomeBackTexts`), so it never feels like
the same automatic message.

```
{name} عزیز، از اینکه به باشگاه پاسارگاد برگشتی خیلی خوشحالیم! هیچی مثل ورزش حال آدم رو خوب نمی‌کنه.
```

```
{name} جان، خوش برگشتی! باشگاه پاسارگاد بدون تو یه چیزی کم داشت. قوی ادامه بده!
```

```
{name} عزیز، دیدن دوباره‌ت توی باشگاه پاسارگاد حالمون رو خوب کرد! همین که اومدی یعنی نصف راه رو رفتی.
```

```
{name} عزیز، برگشتنت رو تبریک می‌گیم! هر جلسه یه قدم به نسخهٔ بهتر خودت نزدیک‌تره.
```

```
سلام {name} عزیز، چه خوب که دوباره اومدی! از امروز دوباره با هم ادامه می‌دیم، قدم به قدم.
```

```
سلام {name} عزیز، چه خوب که دوباره اومدی! جات اینجا همیشه محفوظه، با قدرت ادامه بده.
```

- Drafted by Claude in the developer's spoken style, chosen by the developer: of a first five, the
  fifth («… بدنت ازت ممنونه …») was dropped and two others written in its place.
- Friendly, with no offer in it, like the absence SMS it answers.
- Every one takes two parts with a 10-character name.

### Broadcast (`Broadcast`, to the member)

Decided with the developer on 1405/07/27 (2026-10-19), task 10.13. The one text the code does not
fix: the Owner writes the middle each time, on «پیامک گروهی» (BUSINESS_RULES.md §10 *The
broadcast*).

```
{name} عزیز، {the Owner's text}
```

- The Owner's text is trimmed at both ends and keeps its line breaks (`SmsText.ForBroadcast`).
- **At most 3 parts** (201 characters) with the opt-out line, measured with the longest first name
  among the recipients (`SmsParts`).

### A member picked the trainer (`TrainerRequest`, to the trainer)

Chosen by the developer on 1405/08/07 (2026-10-29), task 15.4c. Sent when a member picks the
trainer in the site app (BUSINESS_RULES.md §15 *A member and their trainer*).

```
{trainer's first name} عزیز، {member's full name} شما را به‌عنوان مربی خود در باشگاه پاسارگاد انتخاب کرده است.
```

- The trainer by first name, as every message names its reader (`SmsText.FirstName`); the member
  in full, so the trainer knows whom to look for. A full name keeps its first 4 words
  (`SmsText.MaxMemberNameWords`), so the message stays two parts.
- «لغو11» stays under it like every message: Kavenegar adds it anyway when a text leaves it out
  (the developer, 1405/08/07).

### A cancelled session (`SessionCancelled`, to the student)

Proposed by Claude and taken with 15.6c's plan on 1405/08/12 (2026-11-03). Sent when the trainer
saves a change of the timetable that cancels sessions the student is in (BUSINESS_RULES.md §15
*A cancelled session*), only for a date within 7 days.

```
{first name} عزیز، سانس {day} {month/day} ساعت {start} شما با مربی {trainer} لغو شد.
{first name} عزیز، سانس {day} {month/day} ساعت {start} شما با مربی {trainer} و {n} سانس دیگر لغو شد؛ همه را در اپ «باشگاه من» ببینید.
```

- The second when the same save cancelled more of the student's sessions, any date ahead: the SMS
  names the nearest, the app lists them all.
- The day as the site app writes it («سه‌شنبه», «پنجشنبه»), the date without the year as in the
  daily report (`۰۸/۱۶`), the start as `۱۸:۳۰`. The trainer keeps the first 3 words of their name
  (`SmsText.MaxTrainerNameWords`). Two parts with 10-character names.

### The coaching period's last days (`CoachingPeriodEnding`, to the student)

Written by Claude and accepted by the developer on 1405/08/24 (2026-11-15), built with 15.7n on
1405/08/28. Sent by the daily run when the student's coaching has at most *N* days left
(BUSINESS_RULES.md §15 *The period's last days*), once per link and last day.

```
{first name} عزیز، {days} روز تا پایان دورهٔ مربی‌گری‌ات با مربی {trainer} مونده. برای ادامه، از اپ باشگاه درخواست تمدید بده:
https://app.pasargadgymplus.ir
باشگاه پاسارگاد
```

- `{days}` is the real days left, the last day counting as one, not the settings' number: a missed
  run says the days that are really left.
- «باشگاه پاسارگاد» stands on a line of its own (`SmsText.GymSignature`), above «لغو11»: the text
  speaks of a trainer, so it says who sends it.
- The trainer keeps the first 3 words of their name (`SmsText.MaxTrainerNameWords`), as in the
  cancelled session's SMS. The settings page's sample trainer is «علی شریفی‌پور».
- **Three parts**: 137 characters with the page's sample names before the address, and two parts
  hold 134. Pointed out to the developer with 15.7n; the wording stays as accepted unless they
  shorten it.
- It points to «درخواست تمدید» in «مربی من», which comes with 15.7o. **The app's address on its
  own line** (`SmsText.SiteAppAddress`), after «بده:», was asked by the developer on 1405/09/25
  (2026-12-16, 15.7r), so the student opens the app from the SMS. Still three parts (a Persian
  text's three parts hold 201 characters).

### A trainer picked (`CoachingWelcome`, to the member)

Written by Claude with 15.7r on 1405/09/25 (2026-12-16), from the developer's ask: welcome the
member, and say the final confirmation comes after the fee is paid and the deposit receipt is
sent to the trainer. Sent when a member picks a trainer in the site app (BUSINESS_RULES.md §15
*A member and their trainer*), only while the request still waits.

```
{first name} عزیز، خوش اومدی! درخواستت برای مربی‌گری {trainer} ثبت شد. بعد از پرداخت شهریه و فرستادن فیش واریز برای مربی، تأیید نهایی انجام می‌شه.
باشگاه پاسارگاد
```

- The trainer keeps the first 3 words of their name (`SmsText.MaxTrainerNameWords`); the settings
  page's sample trainer is «مهدی نوری».
- «باشگاه پاسارگاد» on its own line, as in the period's SMS, since the text speaks of a trainer.
- **Three parts** with the page's sample names (`SmsTextTests`).

### A renewal asked (`RenewalWelcome`, to the member)

Written by Claude with 15.7r on 1405/09/25 (2026-12-16), as the one above. Sent when a member
presses «درخواست تمدید» in «مربی من» (BUSINESS_RULES.md §15 *The coaching period*), only while the
request still waits.

```
{first name} عزیز، خوشحالیم که ادامه میدی! درخواست تمدید دوره‌ات با مربی {trainer} ثبت شد. بعد از پرداخت شهریه و فرستادن فیش واریز برای مربی، تأیید نهایی انجام می‌شه.
باشگاه پاسارگاد
```

- The same rules as the one above; the settings page's sample trainer is «علی شریفی‌پور», as in
  the period's SMS. **Three parts.**

### A student's pick sent (`ScheduleRequest`, to the trainer)

Written by Claude with 15.6d's plan, approved by the developer on 1405/09/25 (2026-12-16). Sent
when a student the trainer let pick their sessions presses «ارسال برای مربی» in «سانس‌های من»
(BUSINESS_RULES.md §15 *The student picks their sessions*), only while the pick still waits.

```
{trainer's first name} عزیز، {student's full name} برنامهٔ سانس‌هایش را در اپ باشگاه چید و منتظر تأیید شماست.
```

- As «انتخاب مربی» above: the trainer by first name, the student in full, cut to 4 words
  (`SmsText.MaxMemberNameWords`). **Two parts** with «لغو11», whatever the names.
- One a day per student and trainer: a second pick the same day reaches the trainer in the app
  only.

### The month's first student (`TopStudent`, to the member)

Written by Claude with 15.7t, approved by the developer on 1405/09/25 (2026-12-16, «بریم»). Sent
the morning after a Jalali month ends, at 10:00, to each student who came first among their
trainer's students (BUSINESS_RULES.md §15 *The month's top students*).

```
{first name} عزیز، تبریک! در {month} نفر اول شاگردان مربی {trainer} شدی؛ {percent}٪ سانس‌ها رو به‌موقع اومدی.
باشگاه پاسارگاد
```

- The month by its name only («آذر»), the trainer cut to 3 words (`SmsText.MaxTrainerNameWords`),
  the share in whole percents, rounded down. The settings page's sample is the month before today's,
  «علی شریفی‌پور» and ۹۲٪.
- **Two parts** with «لغو11», even with the longest names and ۱۰۰٪ (`SmsTextTests`). «همین‌طور
  ادامه بده!» was left out: it made three.
- One per student, trainer and month; the second and third places get none.

### A wallet charged at the desk (`WalletCharge`, to the member)

Approved by the developer with 18.3's plan on 1405/10/03 (2026-12-24). Sent when money is put on a
member's wallet at the desk (BUSINESS_RULES.md §18 *The SMS for a charge*).

```
{name} عزیز، کیف پول شما در باشگاه پاسارگاد {amount} تومان شارژ شد. موجودی پس از شارژ: {balance} تومان. سپاس!
```

When the charge also paid what the member owed (§18 *By itself*, 18.8), approved by the developer on
1405/10/06 (2026-12-27):

```
{name} عزیز، کیف پول شما در باشگاه پاسارگاد {amount} تومان شارژ و {settled} تومان بدهی شما تسویه شد. موجودی: {balance} تومان.
```

- `{balance}`: what the wallet held right after this charge, not when the message goes; in the second text
  what was left after the debt.
- **Two parts** with «لغو11», whatever the amounts (`SmsTextTests`). The settings page's sample is a
  charge of ۵۰۰٬۰۰۰ that makes ۸۰۰٬۰۰۰.
