using System.Globalization;
using System.Text;

using Gym.Domain.Common;
using Gym.Domain.Common.Text;
using Gym.Domain.Payables;

namespace Gym.Domain.Notifications;

/// <summary>
/// The whole text of each SMS (BUSINESS_RULES.md §10 <i>Sending</i>, <c>docs/sms-texts.md</c>), with
/// its values written the way the app shows them: Persian digits, a Jalali date as <c>۱۴۰۵/۰۷/۲۰</c>,
/// an amount with <c>٬</c> between thousands.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the wording is here and not in a setting.</b> Kavenegar refused the templates, so the gym
/// sends free text from its own line (1405/07/16). The developer chose to keep the agreed wording in
/// the code: it rarely changes, and a change is then a release that tests have checked, not a box
/// the Owner could leave half written.
/// </para>
/// <para>
/// <b>A member is named by the first name only</b> (<see cref="FirstName"/>, task 10.13), and a long
/// payee is cut short (<see cref="Fit"/>), as it was in the templates' blanks, so one long name
/// cannot make a message cost several parts.
/// </para>
/// <para>
/// <b>Every text ends with <see cref="OptOut"/> on its own line</b> (1405/07/26). Kavenegar adds it
/// to every message from the gym's line anyway; written here, the history keeps the text exactly as
/// it reached the phone.
/// </para>
/// </remarks>
public static class SmsText
{
    /// <summary>The longest text the kinds can make: a 100-character name or payee and the wording.</summary>
    public const int MaxLength = 500;

    /// <summary>The most characters a first name or a payee keeps.</summary>
    public const int MaxValueLength = 100;

    /// <summary>
    /// The title a first name may start with: «سید محمد احمدی» is named «محمد» (the developer,
    /// 1405/07/27). The gym is for men only, so «سیده» never comes.
    /// </summary>
    public const string SayyedTitle = "سید";

    /// <summary>A payee keeps its first 9 words, as the template's payee blank allowed.</summary>
    public const int MaxPayeeWords = 9;

    /// <summary>
    /// A member's full name in the trainer's SMS keeps its first 4 words (task 15.4c), so a long name
    /// cannot make the message a third part.
    /// </summary>
    public const int MaxMemberNameWords = 4;

    /// <summary>A trainer's full name in the student's SMS keeps its first 3 words (task 15.6c).</summary>
    public const int MaxTrainerNameWords = 3;

    /// <summary>The days of the week as the site app writes them, by <see cref="DayOfWeek"/> (Sunday first).</summary>
    private static readonly string[] DayNames = ["یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه"];

    /// <summary>The Persian thousands separator (U+066C), as <c>formatMoney</c> in the frontend writes it.</summary>
    public const char ThousandsSeparator = '٬';

    /// <summary>The Persian decimal separator (U+066B).</summary>
    public const char DecimalSeparator = '٫';

    /// <summary>The word for a cheque and an instalment in the Owner's reminder.</summary>
    public const string ChequeWord = "چک";

    public const string InstallmentWord = "قسط";

    /// <summary>
    /// The opt-out line every message ends with, exactly as Kavenegar writes it: English digits, no
    /// space. Written differently, Kavenegar may not see it and add its own.
    /// </summary>
    public const string OptOut = "لغو11";

    /// <summary>The left-to-right mark (U+200E) and the minus sign (U+2212), as <c>formatMoney</c> in the frontend writes them.</summary>
    public const string MinusSign = "\u200E\u2212";

    // ---- The four kinds (docs/sms-texts.md) ----

    /// <summary>
    /// The subscription running out: the end date, not the days left, and the sessions still left on
    /// the day it is written (the developer, 1405/08/01, task 10.17). Two SMS parts, as before it.
    /// </summary>
    public static string ForRunningOut(string fullName, DateOnly endDate, int sessionsLeft) =>
        WithOptOut($"{FirstName(fullName)} عزیز، اشتراک شما در باشگاه پاسارگاد {Date(endDate)} به پایان می‌رسد و فقط {Number(sessionsLeft)} جلسه از آن مانده است.");

    public static string ForFewSessionsLeft(string fullName, int sessionsLeft) =>
        WithOptOut($"{FirstName(fullName)} عزیز، فقط {Number(sessionsLeft)} جلسه از اشتراک شما در باشگاه پاسارگاد مانده است.");

    /// <summary>
    /// Always sent 1 to 7 days early, so one text: the date without the year, the free visit on it
    /// (BUSINESS_RULES.md §7 <i>Birthday visit</i>) and «پیشاپیش تولدت مبارک» (chosen by the
    /// developer, 1405/07/27, task 10.8; the developer's spoken wording since 1405/08/01).
    /// </summary>
    /// <param name="birthday">This year's birthday, as <c>SmsAudience.BirthdayToGreet</c> found it.</param>
    public static string ForBirthday(string fullName, DateOnly birthday) =>
        WithOptOut($"{FirstName(fullName)} عزیز سلام، {MonthAndDay(birthday)} روز تولدته؛ اون روز مهمون باشگاه پاسارگاد هستی و ورودت رایگانه. پیشاپیش تولدت مبارک رفیق!!");

    /// <summary>To the Owner: the kind, the amount, the date and the payee.</summary>
    public static string ForPayableDue(PayableKind kind, decimal amount, DateOnly dueDate, string payee)
    {
        ArgumentNullException.ThrowIfNull(payee);

        var word = kind == PayableKind.Cheque ? ChequeWord : InstallmentWord;

        return WithOptOut($"یادآوری {word}: {Amount(amount)} تومان، سررسید {Date(dueDate)}، به {Fit(payee, MaxPayeeWords)}");
    }

    /// <summary>
    /// To the Owner: the day's check-ins, plans and single visits sold, and «دریافتی» with its
    /// methods, in thousands of Toman (decided with the developer, 1405/07/27, task 10.7). The cash
    /// line is left out on a day with no cash, and «درگاه» on a day nobody paid online (§17, task 17.4);
    /// card and transfer are always there.
    /// </summary>
    public static string ForDailyReport(DailyReportFigures figures)
    {
        ArgumentNullException.ThrowIfNull(figures);

        var lines = new List<string>
        {
            $"گزارش باشگاه پاسارگاد {MonthAndDay(figures.Day)}",
            $"ورود: {Number(figures.CheckIns)}",
            $"پلن: {Number(figures.PlansSold)}، تک‌جلسه: {Number(figures.SingleVisitsSold)}",
            $"دریافتی: {Thousands(figures.Received)} هزار تومان",
        };

        if (figures.Cash != 0m)
        {
            lines.Add($"نقد: {Thousands(figures.Cash)}");
        }

        lines.Add($"کارت: {Thousands(figures.Card)}");
        lines.Add($"انتقال: {Thousands(figures.BankTransfer)}");

        if (figures.Online != 0m)
        {
            lines.Add($"درگاه: {Thousands(figures.Online)}");
        }

        return WithOptOut(string.Join('\n', lines));
    }

    /// <summary>
    /// To the member when a plan is fully paid (task 10.9): its sessions, its dates without the year
    /// (chosen by the developer, 1405/07/27) and the price paid.
    /// </summary>
    public static string ForSubscriptionReceipt(
        string fullName, int sessions, DateOnly startDate, DateOnly endDate, decimal price) =>
        WithOptOut($"{FirstName(fullName)} عزیز، اشتراک {Number(sessions)} جلسه‌ای شما در باشگاه پاسارگاد از {MonthAndDay(startDate)} تا {MonthAndDay(endDate)} ثبت و {Amount(price)} تومان کامل پرداخت شد. سپاس!");

    /// <summary>
    /// The receipt of a plan queued behind another (BUSINESS_RULES.md §4): its dates move if the plan
    /// before it ends early or is frozen, so it gives its length instead of a promise.
    /// </summary>
    public static string ForQueuedSubscriptionReceipt(string fullName, int sessions, int days, decimal price) =>
        WithOptOut($"{FirstName(fullName)} عزیز، اشتراک {Number(sessions)} جلسه‌ای شما در باشگاه پاسارگاد ({Number(days)} روز، پس از اشتراک فعلی) ثبت و {Amount(price)} تومان کامل پرداخت شد. سپاس!");

    /// <summary>
    /// To the member when their first plan is sold (task 10.10): nothing in it that would be wrong
    /// for a member moved over from the paper notebook (chosen by the developer, 1405/07/27). The
    /// developer's warmer wording since 1405/08/01, two SMS parts.
    /// </summary>
    public static string ForWelcome(string fullName) =>
        WithOptOut($"درود بر {FirstName(fullName)} عزیز، به باشگاه پاسارگاد خوش اومدی، امیدوارم ساعات خوشی رو توی باشگاه داشته باشی");

    /// <summary>
    /// To the member whose debt has been owed for a while (task 10.11): their whole open account,
    /// asked politely (chosen by the developer, 1405/07/27).
    /// </summary>
    /// <param name="owed">The whole open account, in Toman.</param>
    public static string ForDebtReminder(string fullName, decimal owed) =>
        WithOptOut($"{FirstName(fullName)} عزیز، مانده حساب شما در باشگاه پاسارگاد {Amount(owed)} تومان است. لطفاً در مراجعه بعدی تسویه بفرمایید. سپاس!");

    /// <summary>
    /// To the member with a usable plan who has stopped coming (task 10.12): friendly, with no offer
    /// in it. Since 1405/08/01 the developer's warmer wording with the real days away, two SMS parts.
    /// </summary>
    /// <param name="daysAway">Whole days since the absence began (<c>Absence.DaysAway</c>), not the settings' number.</param>
    public static string ForAbsence(string fullName, int daysAway)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(daysAway);

        return WithOptOut($"{FirstName(fullName)} عزیز، جات توی باشگاه پاسارگاد خالیه! {Number(daysAway)} روزه که باشگاه نیومدی و منتظر حضور گرمت هستیم!");
    }

    /// <summary>
    /// The welcome back's six texts (task 10.20), each with <c>{0}</c> for the first name, chosen by
    /// the developer on 1405/08/04. A member gets them in turn (<see cref="ForWelcomeBack"/>), so the
    /// gym never sends the same automatic text twice in a row.
    /// </summary>
    public static readonly IReadOnlyList<string> WelcomeBackTexts =
    [
        "{0} عزیز، از اینکه به باشگاه پاسارگاد برگشتی خیلی خوشحالیم! هیچی مثل ورزش حال آدم رو خوب نمی‌کنه.",
        "{0} جان، خوش برگشتی! باشگاه پاسارگاد بدون تو یه چیزی کم داشت. قوی ادامه بده!",
        "{0} عزیز، دیدن دوباره‌ت توی باشگاه پاسارگاد حالمون رو خوب کرد! همین که اومدی یعنی نصف راه رو رفتی.",
        "{0} عزیز، برگشتنت رو تبریک می‌گیم! هر جلسه یه قدم به نسخهٔ بهتر خودت نزدیک‌تره.",
        "سلام {0} عزیز، چه خوب که دوباره اومدی! از امروز دوباره با هم ادامه می‌دیم، قدم به قدم.",
        "سلام {0} عزیز، چه خوب که دوباره اومدی! جات اینجا همیشه محفوظه، با قدرت ادامه بده.",
    ];

    /// <summary>
    /// To the member on their first visit after an absence SMS (task 10.20): the text whose turn it is,
    /// starting again after the last.
    /// </summary>
    /// <param name="turn">How many welcome backs the member already has, whatever became of them.</param>
    public static string ForWelcomeBack(string fullName, int turn)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(turn);

        var text = WelcomeBackTexts[turn % WelcomeBackTexts.Count];

        return WithOptOut(string.Format(CultureInfo.InvariantCulture, text, FirstName(fullName)));
    }

    /// <summary>
    /// The broadcast (task 10.13): the member's first name, then the Owner's own text, which the
    /// caller has already trimmed (<c>SmsBroadcast</c>).
    /// </summary>
    public static string ForBroadcast(string fullName, string ownerText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerText);

        return WithOptOut($"{FirstName(fullName)} عزیز، {ownerText}");
    }

    // ---- The values ----

    /// <summary>
    /// The member's first name (BUSINESS_RULES.md §10 <i>Sending</i>, task 10.13): the first word of
    /// the full name, or the word after it when the first is <see cref="SayyedTitle"/>, cut at
    /// <see cref="MaxValueLength"/> characters. A name of one word is used whole, «سید» alone too.
    /// </summary>
    public static string FirstName(string fullName)
    {
        ArgumentNullException.ThrowIfNull(fullName);

        var words = fullName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return string.Empty;
        }

        // Normalized, so «سيد» typed with the Arabic ye is the title too.
        var first = words.Length > 1 && PersianText.Normalize(words[0]) == SayyedTitle ? words[1] : words[0];

        return first.Length <= MaxValueLength ? first : first[..MaxValueLength];
    }

    /// <summary><c>2026-10-19</c> → <c>۰۷/۲۷</c>: the daily report and the receipt leave the year out.</summary>
    public static string MonthAndDay(DateOnly date)
    {
        var (_, month, day) = JalaliCalendar.Parts(date);

        return ToPersianDigits(string.Create(CultureInfo.InvariantCulture, $"{month:D2}/{day:D2}"));
    }

    /// <summary>
    /// An amount in Toman as thousands of Toman, rounded to the nearest thousand, 500 rounded away from
    /// zero: <c>12345600</c> → <c>۱۲٬۳۴۶</c>, <c>-1500</c> → <c>−۲</c>. A figure below zero (more
    /// refunded than taken) carries the app's minus sign, with the left-to-right mark before it so it
    /// stays in front of the number in a right-to-left line, as <c>formatMoney</c> writes it.
    /// </summary>
    public static string Thousands(decimal amount)
    {
        var thousands = decimal.Round(amount / 1000m, MidpointRounding.AwayFromZero);
        var grouped = Math.Abs(thousands).ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ThousandsSeparator);

        return (thousands < 0 ? MinusSign : string.Empty) + ToPersianDigits(grouped);
    }

    /// <summary><c>2026-10-12</c> → <c>۱۴۰۵/۰۷/۲۰</c>.</summary>
    public static string Date(DateOnly date)
    {
        var (year, month, day) = JalaliCalendar.Parts(date);

        return ToPersianDigits(string.Create(CultureInfo.InvariantCulture, $"{year:D4}/{month:D2}/{day:D2}"));
    }

    /// <summary><c>2</c> → <c>۲</c>.</summary>
    public static string Number(int value) => ToPersianDigits(value.ToString(CultureInfo.InvariantCulture));

    /// <summary>
    /// <c>12500000</c> → <c>۱۲٬۵۰۰٬۰۰۰</c>; a fraction stays as it is, without its trailing zeros:
    /// <c>1500000.50</c> → <c>۱٬۵۰۰٬۰۰۰٫۵</c>. In Toman, like every amount in the app.
    /// </summary>
    public static string Amount(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        var whole = decimal.Truncate(amount);
        var grouped = whole.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ThousandsSeparator);

        var fraction = (amount - whole).ToString(CultureInfo.InvariantCulture).TrimEnd('0');
        if (fraction.Length > 0 && fraction != "0.")
        {
            // "0.5" → "٫5"
            grouped += DecimalSeparator + fraction[2..];
        }

        return ToPersianDigits(grouped);
    }

    /// <summary>
    /// Shortens a payee: runs of white space become one space, only the first
    /// <paramref name="maxWords"/> words are kept, and what is left is cut at
    /// <see cref="MaxValueLength"/> characters (decided with the developer, 1405/07/14: simply cut).
    /// </summary>
    public static string Fit(string value, int maxWords)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWords);

        var words = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var kept = string.Join(' ', words.Take(maxWords));

        return kept.Length <= MaxValueLength ? kept : kept[..MaxValueLength].TrimEnd();
    }

    /// <summary>
    /// To the trainer a member picked on the site (task 15.4c, BUSINESS_RULES.md §15 <i>A member and
    /// their trainer</i>): the trainer by first name, the member by full name, so the trainer knows
    /// whom to look for (chosen by the developer, 1405/08/07).
    /// </summary>
    public static string ForTrainerRequest(string trainerFullName, string memberFullName) =>
        WithOptOut($"{FirstName(trainerFullName)} عزیز، {Fit(memberFullName, MaxMemberNameWords)} شما را به‌عنوان مربی خود در باشگاه پاسارگاد انتخاب کرده است.");

    /// <summary>
    /// To the trainer whose student picked their own sessions on the site (task 15.6d, BUSINESS_RULES.md
    /// §15 <i>The student picks their sessions</i>): as <see cref="ForTrainerRequest"/>, the trainer by
    /// first name and the student by full name; written by Claude from the developer's «فلانی
    /// برنامه‌اش را چید», accepted with the plan (1405/09/25).
    /// </summary>
    public static string ForScheduleRequest(string trainerFullName, string memberFullName) =>
        WithOptOut($"{FirstName(trainerFullName)} عزیز، {Fit(memberFullName, MaxMemberNameWords)} برنامهٔ سانس‌هایش را در اپ باشگاه چید و منتظر تأیید شماست.");

    /// <summary>
    /// To the student whose trainer cancelled a session they were in (task 15.6c, BUSINESS_RULES.md §15
    /// <i>Timetable and attendance</i>): the nearest date cancelled, its day of the week and time, and
    /// how many more the same save cancelled, which the app lists.
    /// </summary>
    /// <param name="others">The other sessions of the student the same save cancelled, any date.</param>
    public static string ForSessionCancelled(string memberFullName, string trainerFullName, DateOnly date, TimeOnly start, int others)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(others);

        var session = $"سانس {DayName(date)} {MonthAndDay(date)} ساعت {Time(start)} شما با مربی {Fit(trainerFullName, MaxTrainerNameWords)}";

        return WithOptOut(others == 0
            ? $"{FirstName(memberFullName)} عزیز، {session} لغو شد."
            : $"{FirstName(memberFullName)} عزیز، {session} و {Number(others)} سانس دیگر لغو شد؛ همه را در اپ «باشگاه من» ببینید.");
    }

    /// <summary>
    /// The line above the opt-out in the coaching period's SMS (task 15.7n): the student reads who
    /// sends it, since the message speaks of a trainer, not of the gym.
    /// </summary>
    public const string GymSignature = "باشگاه پاسارگاد";

    /// <summary>
    /// To the student whose coaching period has a few days left (task 15.7n, BUSINESS_RULES.md §15
    /// <i>The coaching period</i>): the real days left and the trainer's name, and where to ask for a
    /// renewal (written by Claude, accepted by the developer 1405/08/24).
    /// </summary>
    /// <param name="daysLeft">The coaching's days left, its last day counting as one; not the settings' number.</param>
    public static string ForCoachingPeriodEnding(string memberFullName, string trainerFullName, int daysLeft)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(daysLeft);

        return WithOptOut(
            $"{FirstName(memberFullName)} عزیز، {Number(daysLeft)} روز تا پایان دورهٔ مربی‌گری‌ات با مربی {Fit(trainerFullName, MaxTrainerNameWords)} مونده. برای ادامه، از اپ باشگاه درخواست تمدید بده:\n{SiteAppAddress}\n{GymSignature}");
    }

    /// <summary>
    /// The site app's address, on a line of its own in the coaching period's SMS (the developer,
    /// 1405/09/25, task 15.7r), so the student opens «مربی من» and its «درخواست تمدید» with one tap.
    /// With its scheme, so every phone's messaging app makes it a link.
    /// </summary>
    public const string SiteAppAddress = "https://app.pasargadgymplus.ir";

    /// <summary>The second sentence of both welcomes (the developer's words, 1405/09/25, task 15.7r).</summary>
    private const string FinalConfirmation = "بعد از پرداخت شهریه و فرستادن فیش واریز برای مربی، تأیید نهایی انجام می‌شه.";

    /// <summary>
    /// To the member who picked a trainer on the site (task 15.7r, BUSINESS_RULES.md §15 <i>A member
    /// and their trainer</i>): the welcome, and that the trainer confirms once the fee is paid and the
    /// receipt sent to them (written by Claude from the developer's words, 1405/09/25).
    /// </summary>
    public static string ForCoachingWelcome(string memberFullName, string trainerFullName) =>
        WithOptOut(
            $"{FirstName(memberFullName)} عزیز، خوش اومدی! درخواستت برای مربی‌گری {Fit(trainerFullName, MaxTrainerNameWords)} ثبت شد. {FinalConfirmation}\n{GymSignature}");

    /// <summary>
    /// To the member who asked their trainer for a renewal (task 15.7r, BUSINESS_RULES.md §15 <i>The
    /// coaching period</i>): the same, for staying on.
    /// </summary>
    public static string ForRenewalWelcome(string memberFullName, string trainerFullName) =>
        WithOptOut(
            $"{FirstName(memberFullName)} عزیز، خوشحالیم که ادامه میدی! درخواست تمدید دوره‌ات با مربی {Fit(trainerFullName, MaxTrainerNameWords)} ثبت شد. {FinalConfirmation}\n{GymSignature}");

    /// <summary>
    /// To the member who came first among their trainer's students of the Jalali month just over (task
    /// 15.7t, BUSINESS_RULES.md §15 <i>The month's top students</i>): the month, the trainer and the
    /// share of sessions on time (written by Claude, accepted by the developer 1405/09/25; two parts).
    /// </summary>
    /// <param name="month">The Jalali month, 1 to 12.</param>
    /// <param name="percent">The share on time, in whole percents rounded down.</param>
    public static string ForTopStudent(string memberFullName, string trainerFullName, int month, int percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);

        return WithOptOut(
            $"{FirstName(memberFullName)} عزیز، تبریک! در {JalaliCalendar.MonthName(month)} نفر اول شاگردان مربی {Fit(trainerFullName, MaxTrainerNameWords)} شدی؛ {Number(percent)}٪ سانس‌ها رو به‌موقع اومدی.\n{GymSignature}");
    }

    /// <summary>
    /// To the member whose wallet was charged at the desk (task 18.3, BUSINESS_RULES.md §18
    /// <i>The SMS for a charge</i>): the amount, and what the wallet held right after it (approved by the
    /// developer, 1405/10/03; two parts). When the charge paid what the member owed (§18 <i>By itself</i>),
    /// it says how much of it went there.
    /// </summary>
    /// <param name="amount">What was put on it, in Toman.</param>
    /// <param name="settledDebt">What the charge paid at once of the member's debts; zero when they owed nothing.</param>
    /// <param name="balanceAfter">
    /// The balance just after this charge, not when the SMS goes: the text says «پس از شارژ», so it
    /// stays true for a message sent the next morning, whatever was spent since.
    /// </param>
    public static string ForWalletCharge(string fullName, decimal amount, decimal settledDebt, decimal balanceAfter) =>
        WithOptOut(settledDebt > 0
            ? $"{FirstName(fullName)} عزیز، کیف پول شما در باشگاه پاسارگاد {Amount(amount)} تومان شارژ و {Amount(settledDebt)} تومان بدهی شما تسویه شد. موجودی: {Amount(balanceAfter)} تومان."
            : $"{FirstName(fullName)} عزیز، کیف پول شما در باشگاه پاسارگاد {Amount(amount)} تومان شارژ شد. موجودی پس از شارژ: {Amount(balanceAfter)} تومان. سپاس!");

    /// <summary><c>2026-11-07</c> → <c>شنبه</c>.</summary>
    public static string DayName(DateOnly date) => DayNames[(int)date.DayOfWeek];

    /// <summary><c>13:05</c> → <c>۱۳:۰۵</c>.</summary>
    public static string Time(TimeOnly time) =>
        ToPersianDigits(time.ToString("HH:mm", CultureInfo.InvariantCulture));

    private static string WithOptOut(string text) => $"{text}\n{OptOut}";


    private static string ToPersianDigits(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(char.IsAsciiDigit(character) ? (char)('۰' + (character - '0')) : character);
        }

        return builder.ToString();
    }
}
