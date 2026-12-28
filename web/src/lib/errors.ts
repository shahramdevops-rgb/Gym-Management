/**
 * API error code → Persian message.
 *
 * The API never sends Persian text. It sends a stable `code` (`Auth.InvalidCredentials`) and
 * an English `detail` for developers; this file is the only place that decides what a user
 * reads. A test on the .NET side (ErrorCatalogTests) fails when the API gains a code that is
 * missing here, so a new error cannot reach the screen as English or as a bare code.
 */

/** The ProblemDetails fields the frontend reads. See docs/ARCHITECTURE.md, "Errors". */
export interface ApiProblem {
  status?: number | string;
  code?: string;
  detail?: string;
  correlationId?: string;
  errors?: Record<string, { code: string; description: string }[]>;
}

export const errorMessages: Record<string, string> = {
  // General
  "General.ValidationFailed": "لطفاً خطاهای فرم را برطرف کنید.",
  "General.Unexpected": "خطای غیرمنتظره‌ای رخ داد.",
  "General.TooManyRequests": "تعداد تلاش‌ها زیاد است. کمی بعد دوباره امتحان کنید.",
  // No screen sends such an address; a hand-made one is refused (EncodedSlashMiddleware).
  "General.InvalidPath": "این نشانی معتبر نیست.",

  // Login and session
  "Auth.InvalidCredentials": "نام کاربری یا رمز عبور اشتباه است.",
  "Auth.LockedOut":
    "حساب به دلیل تلاش‌های ناموفق زیاد موقتاً قفل شده است. ۱۵ دقیقه دیگر دوباره امتحان کنید.",
  "Auth.UserInactive": "این حساب غیرفعال شده است. با مدیر باشگاه تماس بگیرید.",
  "Auth.RefreshTokenInvalid": "نشست شما به پایان رسیده است. دوباره وارد شوید.",
  "Auth.Unauthenticated": "برای ادامه وارد شوید.",
  "Auth.PasswordChangeRequired": "ابتدا باید رمز عبور خود را تغییر دهید.",
  "Auth.Forbidden": "اجازهٔ انجام این کار را ندارید.",

  // Passwords
  "Auth.UserNameRequired": "نام کاربری را وارد کنید.",
  "Auth.UserNameTooLong": "نام کاربری بیش از حد طولانی است.",
  "Auth.PasswordRequired": "رمز عبور را وارد کنید.",
  "Auth.CurrentPasswordRequired": "رمز عبور فعلی را وارد کنید.",
  "Auth.NewPasswordRequired": "رمز عبور جدید را وارد کنید.",
  "Auth.PasswordTooShort": "رمز عبور باید دست‌کم ۱۲ نویسه باشد.",
  "Auth.PasswordTooLong": "رمز عبور بیش از حد طولانی است.",
  "Auth.PasswordNotEnglish":
    "رمز عبور فقط می‌تواند حروف، رقم و علامت‌های انگلیسی داشته باشد. کیبورد را انگلیسی کنید.",
  "Auth.PasswordContainsUserName": "نام کاربری نباید داخل رمز عبور باشد.",
  "Auth.PasswordContainsGymName":
    "نام باشگاه نباید داخل رمز عبور باشد، حتی با غلط املایی؛ به‌راحتی حدس زده می‌شود.",
  "Auth.PasswordTooSimple": "رمز عبور تکراری یا پشت سر هم است. رمز دیگری انتخاب کنید.",
  "Auth.PasswordTooCommon":
    "این رمز عبور جزو رمزهای رایج و لو رفته است و به‌راحتی حدس زده می‌شود. رمز دیگری انتخاب کنید.",
  "Auth.CurrentPasswordIncorrect": "رمز عبور فعلی اشتباه است.",
  "Auth.PasswordUnchanged": "رمز عبور جدید باید با رمز فعلی فرق داشته باشد.",
  "Auth.PasswordRejected": "این رمز عبور پذیرفته نشد.",

  // Staff accounts
  "Staff.NotFound": "حساب کارمند پیدا نشد.",
  "Staff.ChangedConcurrently": "این حساب هم‌زمان تغییر کرد. دوباره امتحان کنید.",
  "Staff.UserNameTaken": "این نام کاربری قبلاً استفاده شده است.",
  "Staff.Rejected": "اطلاعات حساب پذیرفته نشد.",
  "Staff.UserNameRequired": "نام کاربری را وارد کنید.",
  "Staff.UserNameLength": "نام کاربری باید بین ۳ تا ۵۰ نویسه باشد.",
  "Staff.UserNameInvalidCharacters":
    "نام کاربری فقط می‌تواند حروف انگلیسی، رقم و نویسه‌های - . _ @ + داشته باشد.",
  "Staff.UserNameGuessable":
    "این نام کاربری به‌راحتی حدس زده می‌شود (مثل مدیر، مالک یا تست). نامی مثل نام خود شخص انتخاب کنید.",
  "Staff.FullNameRequired": "نام و نام خانوادگی را وارد کنید.",
  "Staff.FullNameTooLong": "نام بیش از حد طولانی است.",
  "Staff.TemporaryPasswordRequired": "رمز عبور موقت را وارد کنید.",
  "Staff.RoleInvalid": "نقش حساب باید «کارمند» یا «مدیر فروشگاه» باشد.",

  // The online shop (BUSINESS_RULES.md §16)
  "Shop.MobilePhoneInvalid": "شمارهٔ همراه باید موبایل ایران باشد، مثل ۰۹۱۲۱۲۳۴۵۶۷.",
  "Shop.WhatsAppPhoneInvalid": "شمارهٔ واتساپ باید موبایل ایران باشد، مثل ۰۹۱۲۱۲۳۴۵۶۷.",
  "Shop.LandlineInvalid": "شمارهٔ ثابت را با کد شهر و ۱۱ رقم بنویسید، مثل ۰۷۱۳۲۳۴۵۶۷۸.",
  "Shop.HandleInvalid":
    "آیدی فقط حروف انگلیسی، رقم، _ و نقطه دارد و ۳ تا ۳۲ نویسه است؛ @ و لینک لازم نیست.",
  "Shop.ContactInvalid": "یکی از راه‌های تماس درست نوشته نشده است.",
  "Shop.ChangedConcurrently":
    "راه‌های تماس را کس دیگری همین حالا ذخیره کرد. صفحه را تازه کنید و دوباره امتحان کنید.",
  "ShopCategories.NotFound": "این دسته پیدا نشد؛ شاید پاک شده است.",
  "ShopCategories.NameRequired": "نام دسته را بنویسید.",
  "ShopCategories.NameTooLong": "نام دسته حداکثر ۴۰ نویسه است.",
  "ShopCategories.NameAlreadyExists": "دسته‌ای با همین نام هست.",
  "ShopCategories.NotEmpty": "این دسته هنوز کالا دارد؛ اول کالاها را به دستهٔ دیگری ببرید.",
  "ShopCategories.ChangedConcurrently":
    "این دسته را کس دیگری همین حالا تغییر داد. صفحه را تازه کنید و دوباره امتحان کنید.",
  "ShopProducts.NotFound": "این کالا پیدا نشد.",
  "ShopProducts.NameRequired": "نام کالا را بنویسید.",
  "ShopProducts.NameTooLong": "نام کالا حداکثر ۱۲۰ نویسه است.",
  "ShopProducts.NameAlreadyExists": "کالایی با همین نام هست.",
  "ShopProducts.DescriptionTooLong": "توضیح حداکثر ۲٬۰۰۰ نویسه است.",
  "ShopProducts.CategoryRequired": "دستهٔ کالا را انتخاب کنید.",
  "ShopProducts.CategoryNotFound": "این دسته پیدا نشد؛ شاید پاک شده است.",
  "ShopProducts.VariantsRequired": "کالا دست‌کم یک مدل با قیمت و موجودی دارد.",
  "ShopProducts.TooManyVariants": "یک کالا حداکثر ۲۰ مدل دارد.",
  "ShopProducts.VariantLabelRequired": "وقتی کالا بیش از یک مدل دارد، هر مدل نام لازم دارد.",
  "ShopProducts.VariantLabelTooLong": "نام مدل حداکثر ۶۰ نویسه است.",
  "ShopProducts.VariantLabelDuplicate": "دو مدل این کالا یک نام دارند.",
  "ShopProducts.VariantPriceNotPositive": "قیمت باید بیشتر از صفر باشد.",
  "ShopProducts.VariantPriceTooLarge": "قیمت بیش از حد بزرگ است.",
  "ShopProducts.VariantPriceTooManyDecimals": "قیمت را بدون اعشار بنویسید.",
  "ShopProducts.VariantStockOutOfRange": "موجودی عددی از ۰ تا ۹۹۹٬۹۹۹ است.",
  "ShopProducts.VariantNotFound": "یکی از مدل‌ها دیگر نیست. صفحه را تازه کنید.",
  "ShopProducts.TooManyPhotos": "یک کالا حداکثر ۸ عکس دارد.",
  "ShopProducts.PhotoNotFound": "این عکس پیدا نشد؛ شاید پاک شده است.",
  "ShopProducts.PhotoOrderInvalid": "ترتیب عکس‌ها به‌روز نیست. صفحه را تازه کنید.",
  "ShopProducts.ChangedConcurrently":
    "این کالا را کس دیگری همین حالا تغییر داد. صفحه را تازه کنید و دوباره امتحان کنید.",
  "Photos.Unreadable":
    "این فایل خوانده نشد؛ یک عکس معمولی گوشی یا کامپیوتر (جی‌پگ، پی‌ان‌جی یا وب‌پی) بفرستید.",
  "Photos.TooLarge": "عکس حداکثر ۱۰ مگابایت است.",
  "Photos.Required": "عکسی انتخاب نشده است.",

  // The server console's account commands (./server.sh unlock | set-password | rename). They
  // print in English on the server and never reach the web app today, but they are real codes,
  // so they get a message rather than an exception in the catalogue test.
  "Accounts.UserNotFound": "حسابی با این نام کاربری پیدا نشد.",
  "Accounts.UserNameTaken": "این نام کاربری قبلاً استفاده شده است.",
  "Accounts.UserNameInvalid":
    "نام کاربری باید بین ۳ تا ۵۰ نویسه و فقط از حروف انگلیسی، رقم و نویسه‌های - . _ @ + باشد.",
  "Accounts.UserNameGuessable": "این نام کاربری به‌راحتی حدس زده می‌شود. نام دیگری انتخاب کنید.",
  "Accounts.ChangedConcurrently": "این حساب هم‌زمان تغییر کرد. دوباره امتحان کنید.",
  "Accounts.Rejected": "اطلاعات حساب پذیرفته نشد.",

  // Refresh token rules inside the domain. The API reports them as Auth.RefreshTokenInvalid,
  // but they are real codes, so they get a message rather than an exception in the catalogue test.
  "RefreshTokens.Revoked": "نشست شما به پایان رسیده است. دوباره وارد شوید.",
  "RefreshTokens.Expired": "نشست شما به پایان رسیده است. دوباره وارد شوید.",

  // The site's one-time code (BUSINESS_RULES.md §15)
  "SiteAuth.CodeRequired": "کد را وارد کنید.",
  "SiteAuth.CodeWrong": "کد درست نیست.",
  "SiteAuth.CodeExpired": "این کد دیگر معتبر نیست. کد تازه بگیرید.",
  "SiteAuth.CodeTooManyWrongTries": "کد چند بار اشتباه وارد شد. کد تازه بگیرید.",
  "SiteAuth.CodeStillValid": "کد قبلاً برای شما پیامک شده است.",
  "SiteAuth.SendAgainTooSoon": "کد قبلاً برای شما پیامک شده است. اگر نرسید، دو دقیقه صبر کنید.",
  "SiteAuth.PhoneHourlyLimitReached":
    "برای این شماره در یک ساعت گذشته کد زیادی فرستاده شده است. کمی بعد دوباره امتحان کنید.",
  "SiteAuth.GymDailyLimitReached":
    "امروز دیگر نمی‌شود کد فرستاد. فردا دوباره امتحان کنید یا به پذیرش باشگاه بگویید.",
  "SiteAuth.CodeNotSent": "کد فرستاده نشد. چند دقیقه بعد دوباره امتحان کنید.",
  "SiteAuth.PhoneClosedForToday":
    "کد این شماره امروز بیش از حد اشتباه وارد شد. فردا دوباره امتحان کنید یا به پذیرش باشگاه بگویید.",
  "SiteAuth.SessionInvalid": "نشست شما به پایان رسیده است. دوباره وارد شوید.",
  "SiteAuth.SignUpExpired": "زمان ثبت‌نام تمام شد. دوباره کد بگیرید.",
  "SiteAuth.AccountNotFound": "حساب شما پیدا نشد. دوباره وارد شوید.",
  "SiteAuth.SignInConflict": "ورود همزمان دیگری انجام شد. دوباره کد بگیرید و وارد شوید.",

  // Trainers (BUSINESS_RULES.md §15)
  "Trainers.NotFound": "مربی پیدا نشد.",
  "Trainers.PhoneAlreadyExists": "این شماره موبایل قبلاً برای مربی دیگری ثبت شده است.",
  "Trainers.FullNameRequired": "نام مربی را وارد کنید.",
  "Trainers.FullNameTooLong": "نام مربی بیش از حد طولانی است.",
  "Trainers.TitleTooLong": "عنوان حداکثر ۱۰۰ نویسه است.",
  "Trainers.SpecialtyTooLong": "تخصص حداکثر ۳۰۰ نویسه است.",
  "Trainers.CertificatesTooLong": "مدرک‌ها حداکثر ۵۰۰ نویسه است.",
  "Trainers.ExperienceYearsOutOfRange": "سال سابقه عددی از ۱ تا ۷۰ است.",
  "Trainers.PhotoNotFound": "عکس مربی پیدا نشد.",
  "Trainers.AlreadyStopped": "مربی‌گری این شخص قبلاً تمام شده است.",
  "Trainers.AlreadyActive": "این شخص هم‌اکنون مربی است.",
  "Trainers.ChangedConcurrently":
    "این مربی هم‌زمان تغییر کرد. صفحه را تازه کنید و دوباره امتحان کنید.",

  // A member and their trainer (site)
  "Coaching.MemberInactive":
    "عضویت شما در باشگاه غیرفعال است. برای فعال شدن آن به پذیرش باشگاه مراجعه کنید.",
  "Coaching.NotATrainer": "مربی‌گری شما تمام شده است.",
  "Coaching.TrainerNotFound": "این مربی دیگر در باشگاه مربی نیست.",
  "Coaching.TrainerCannotPick": "مربی‌ها نمی‌توانند مربی انتخاب کنند.",
  "Coaching.AlreadyYourTrainer": "این مربی هم‌اکنون مربی شماست.",
  "Coaching.TooManyRequestsToday":
    "امروز به اندازهٔ کافی درخواست مربی داده‌اید. فردا دوباره امتحان کنید.",
  "Coaching.NoPendingRequest": "درخواستی در انتظار پاسخ ندارید.",
  "Coaching.RequestNotFound": "این درخواست پیدا نشد.",
  "Coaching.RequestNoLongerPending": "این درخواست دیگر در انتظار پاسخ نیست. صفحه تازه شد.",
  "Coaching.NoTrainer": "در حال حاضر مربی ندارید.",
  "Coaching.StudentNotFound": "این عضو دیگر شاگرد شما نیست.",
  "Coaching.LinkAlreadyEnded": "مربی‌گری این شاگرد قبلاً تمام شده است.",
  "Coaching.PeriodDaysOutOfRange":
    "دورهٔ مربی‌گری باید بین ۷ تا ۸۴ روز باشد (روزهای باقی‌ماندهٔ شاگردان قبلی از ۱ روز).",
  "Coaching.PeriodNotRunning":
    "این دوره در جریان نیست و ویرایش نمی‌شود؛ اگر تمام شده، آن را تمدید کنید.",
  // «درخواست تمدید» (15.7o)
  "Coaching.RenewalNotYet":
    "درخواست تمدید فقط در روزهای آخر دورهٔ مربی‌گری یا بعد از پایان آن ممکن است.",
  "Coaching.NoRenewalRequest": "درخواست تمدیدی در انتظار پاسخ ندارید.",
  "Coaching.RenewalRequestNotFound": "این درخواست تمدید پیدا نشد.",
  "Coaching.RenewalNoLongerPending": "این درخواست تمدید دیگر در انتظار پاسخ نیست. صفحه تازه شد.",
  "Coaching.SelfPickPerWeekOutOfRange": "تعداد سانس در هفته باید از ۱ تا ۷ باشد.",
  "Coaching.SelfPickNeedsPeriod": "برای این کار اول دورهٔ مربی‌گری این شاگرد را مشخص کنید.",
  // «شاگردان قبلی» (15.7s)
  "Coaching.StudentNotInactive":
    "فقط شاگردی که دورهٔ مربی‌گری‌اش تمام شده و تمدید نشده به شاگردان قبلی می‌رود.",
  // «برترهای ماه» (15.7t)
  "Coaching.TopStudentsMonthInvalid":
    "برترهای این ماه را نمی‌شود دید؛ ماهی تا همین ماه را انتخاب کنید.",

  // The trainer's timetable (site)
  "Timetable.CapacityOutOfRange": "ظرفیت هر سانس باید بین ۱ تا ۵۰ نفر باشد.",
  "Timetable.TimeNotOnStep": "دقیقهٔ سانس فقط می‌تواند ۰۰، ۱۵، ۳۰ یا ۴۵ باشد.",
  "Timetable.OutsideHours": "سانس باید از ساعت ۷ صبح به بعد شروع شود و تا ۱۰ شب تمام شود.",
  "Timetable.EndNotAfterStart": "پایان سانس باید بعد از شروع آن و در همان روز باشد.",
  "Timetable.DuplicateSession": "دو سانس با ساعت شروع و پایان یکسان در یک روز نمی‌شود.",
  "Timetable.TooManySessions": "هر روز حداکثر ۲۰ سانس می‌تواند داشته باشد.",
  "Timetable.InvalidDay": "روز هفته معتبر نیست.",
  "Timetable.PatternStartOutOfRange":
    "الگوی تازه از فردا تا آخرین روز برنامه (۱۲ هفته) می‌تواند شروع شود.",
  "Timetable.DayOutOfRange": "فقط روزهای امروز تا ۱۲ هفتهٔ آینده را می‌توان تغییر داد.",
  "Timetable.SessionStarted": "سانسی که شروع شده را نمی‌توان تغییر داد یا حذف کرد.",
  "Timetable.SessionInThePast": "سانس تازه نمی‌تواند در ساعتی که گذشته شروع شود.",
  "Timetable.NoteTooLong": "یادداشت ثابت سانس حداکثر ۱۰۰ حرف است.",
  "Timetable.DateNoteTooLong": "یادداشت این روز حداکثر ۳۰۰ حرف است.",
  "Timetable.NoteEmpty": "یادداشت خالی است.",
  "Timetable.NoteSessionEnded": "این سانس تمام شده و یادداشتش دیگر تغییر نمی‌کند.",
  "Timetable.NoteNotFound": "این سانس در این روز یادداشتی ندارد.",

  // Students in sessions (site, 15.6b)
  "Bookings.ScheduleDatesOutOfRange":
    "برنامه از امروز به بعد شروع می‌شود و تا آخرین روز برنامهٔ سانس‌ها (۱۲ هفته) تمام می‌شود.",
  "Bookings.ScheduleAfterPeriod":
    "برنامه نمی‌تواند بعد از پایان دورهٔ مربی‌گری ادامه پیدا کند. اول دوره را تمدید کنید.",
  "Bookings.LeaveTooLate": "مرخصی را باید تا روز قبل از سانس درخواست کنید.",
  "Bookings.LeaveAlreadyAsked": "برای این سانس قبلاً درخواست مرخصی داده‌اید.",
  "Bookings.LeaveRequestNotFound": "این درخواست مرخصی دیگر نیست. صفحه تازه شد.",
  "Bookings.LeaveNotWaiting": "این درخواست مرخصی دیگر در انتظار پاسخ نیست. صفحه تازه شد.",
  "Bookings.ScheduleWithoutSessions": "دست‌کم یک سانس هفتگی برای برنامه انتخاب کنید.",
  "Bookings.TooManySlots": "تعداد سانس‌های هفتگی برنامه بیش از حد است.",
  "Bookings.DuplicateSlot": "یک سانس هفتگی دو بار انتخاب شده است.",
  "Bookings.InvalidSlot": "روز یا ساعت یکی از سانس‌های برنامه معتبر نیست.",
  "Bookings.NoSuchSession": "این سانس در برنامهٔ سانس‌های مربی نیست.",
  "Bookings.SessionFull": "این سانس جای خالی ندارد.",
  "Bookings.NotAStudent": "این عضو الان شاگرد شما نیست.",
  "Bookings.NoSchedule": "این شاگرد برنامهٔ ثابتی ندارد.",
  "Bookings.NotInSession": "در این سانس نیستید.",
  "Bookings.SessionStarted": "این سانس شروع شده و دیگر نمی‌توان آن را تغییر داد.",
  "Bookings.NotLeft": "این سانس را با «نمی‌آیم» کنار نگذاشته‌اید.",
  "Bookings.AlreadyInSession": "در این سانس هستید.",
  "Bookings.MoveOutOfSchedule": "فقط به سانسی تا آخرین روز برنامه‌تان می‌توان جابه‌جا شد.",
  "Bookings.AttendanceRangeInvalid": "بازهٔ تاریخ حضور معتبر نیست.",
  "Bookings.AttendanceDayInFuture": "حضور روزهای آینده هنوز معلوم نیست.",
  "Bookings.SelfPickNotAllowed": "مربی‌تان دیگر اجازهٔ چیدن برنامه را نداده است. صفحه تازه شد.",
  "Bookings.SelfPickTooMany": "بیش از تعدادی که مربی اجازه داده سانس انتخاب شده است.",
  "Bookings.SelfPickOnePerDay": "در هر روز فقط یک سانس می‌توان انتخاب کرد.",
  "Bookings.SelfPickNotOffered":
    "یکی از سانس‌ها دیگر در برنامهٔ هفتگی مربی نیست. صفحه تازه شد؛ دوباره انتخاب کنید.",
  "Bookings.PeriodOver": "دورهٔ مربی‌گری تمام شده است؛ تا تمدید دوره، برنامه‌ای چیده نمی‌شود.",
  "Bookings.NoScheduleRequest": "برنامه‌ای در انتظار تأیید مربی ندارید. صفحه تازه شد.",
  "Bookings.ScheduleRequestNotFound": "این برنامهٔ چیده‌شده پیدا نشد. صفحه تازه شد.",
  "Bookings.ScheduleRequestNotWaiting":
    "این برنامهٔ چیده‌شده دیگر در انتظار تأیید نیست. صفحه تازه شد.",

  // Members
  "Members.NotFound": "عضو پیدا نشد.",
  "Members.PhoneAlreadyExists": "این شماره موبایل قبلاً برای عضو دیگری ثبت شده است.",
  "Members.PhoneBelongsToSiteUser":
    "این شماره در سایت ثبت‌نام کرده است؛ با «ثبت به‌عنوان عضو» او را عضو کنید.",
  "Members.SiteUserNotFound": "این کاربر سایت پیدا نشد؛ شاید همین حالا عضو شده باشد.",
  "Members.PhoneInvalid": "شماره موبایل معتبر نیست.",
  "Members.PhoneNotMobile": "شماره باید موبایل باشد؛ شمارهٔ ثابت پذیرفته نمی‌شود.",
  "Members.PhoneNotIranian": "فقط شماره موبایل ایران پذیرفته می‌شود.",
  "Members.PhoneRequired": "شماره موبایل را وارد کنید.",
  "Members.FullNameRequired": "نام و نام خانوادگی را وارد کنید.",
  "Members.FullNameTooLong": "نام بیش از حد طولانی است.",
  "Members.NotesTooLong": "یادداشت بیش از حد طولانی است.",
  "Members.BirthDateRequired": "تاریخ تولد را وارد کنید.",
  "Members.BirthDateInFuture": "تاریخ تولد نمی‌تواند در آینده باشد.",
  "Members.BirthDateTooOld": "تاریخ تولد نمی‌تواند بیش از ۱۲۰ سال پیش باشد.",
  "Members.SearchTooShort": "برای جستجو دست‌کم ۲ حرف وارد کنید.",
  "Members.SearchTooLong": "متن جستجو بیش از حد طولانی است.",
  "Members.Inactive": "این عضو غیرفعال است.",
  "Members.ChangedConcurrently":
    "این عضو هم‌زمان توسط شخص دیگری ویرایش شد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // Pricing (BUSINESS_RULES.md §3)
  "Pricing.PriceNegative": "قیمت نمی‌تواند منفی باشد.",
  "Pricing.PriceTooLarge": "قیمت بیش از حد بزرگ است.",
  "Pricing.PriceTooManyDecimals": "قیمت حداکثر می‌تواند ۲ رقم اعشار داشته باشد.",
  "Pricing.SessionPriceNotSet":
    "قیمت هر جلسه هنوز تعیین نشده است. مدیر باید آن را در صفحهٔ تنظیمات وارد کند.",
  "Pricing.SingleVisitPriceNotSet":
    "قیمت تک‌جلسهٔ آزاد هنوز تعیین نشده است. مدیر باید آن را در صفحهٔ تنظیمات وارد کند.",
  "Pricing.ChangedConcurrently":
    "قیمت‌ها هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // SMS settings (BUSINESS_RULES.md §10 *SMS settings*)
  "Sms.SubscriptionExpiringDaysOutOfRange": "تعداد روز باید از ۱ تا ۳۰ باشد.",
  "Sms.LowSessionsOutOfRange": "تعداد جلسه باید از ۱ تا ۴ باشد.",
  "Sms.LowSessionsSmallPlanMaxOutOfRange": "اندازهٔ پلن ردیف اول باید از ۵ تا ۲۹ جلسه باشد.",
  "Sms.LowSessionsMediumPlanMaxOutOfRange":
    "اندازهٔ پلن ردیف دوم باید بزرگ‌تر از ردیف اول و حداکثر ۳۰ جلسه باشد.",
  "Sms.BirthdayDaysOutOfRange": "تعداد روز باید از ۱ تا ۷ باشد.",
  "Sms.PayableDueDaysOutOfRange": "تعداد روز باید از ۰ تا ۳۰ باشد (۰ یعنی خود روز سررسید).",
  "Sms.DebtReminderDaysOutOfRange": "تعداد روز باید از ۱ تا ۹۰ باشد.",
  "Sms.AbsenceDaysOutOfRange": "تعداد روز باید از ۷ تا ۶۰ باشد.",
  "Sms.CoachingPeriodEndingDaysOutOfRange": "تعداد روز باید از ۳ تا ۱۴ باشد.",
  "Sms.DebtReminderMinAmountOutOfRange":
    "حداقل مبلغ باید ۱٬۰۰۰ تومان یا بیشتر باشد، با حداکثر دو رقم اعشار.",
  "Sms.SendTimeOutOfRange": "ساعت ارسال باید بین ۸:۰۰ و ۲۲:۰۰ و روی ربع ساعت باشد.",
  "Sms.DailyReportSendTimeOutOfRange":
    "ساعت گزارش روزانه باید بین ۸:۰۰ و ۲۳:۴۵ و روی ربع ساعت باشد.",
  "Sms.SettingsIncomplete": "برای روشن کردن این پیامک، همهٔ خانه‌هایش را پر کنید.",
  "Sms.DailyReportPhoneInvalid": "شمارهٔ گزارش روزانه باید یک شمارهٔ موبایل ایران باشد.",
  "Sms.ChangedConcurrently":
    "تنظیمات پیامک هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",
  "Sms.BroadcastNotFound": "این پیامک گروهی پیدا نشد.",
  "Sms.BroadcastTextRequired": "متن پیامک را بنویسید.",
  "Sms.BroadcastTooLong":
    "متن بلند است: پیامک هر عضو، با نامش، باید در ۳ بخش جا شود. متن را کوتاه‌تر کنید.",
  "Sms.BroadcastUnknownAudience": "گیرندگان را انتخاب کنید.",
  "Sms.BroadcastEndedWithinDaysInvalid": "تعداد روز باید عددی از ۱ تا ۳۶۵۰ باشد.",
  "Sms.BroadcastMemberRequired": "عضوی را که پیامک برای اوست انتخاب کنید.",
  "Sms.BroadcastCodeIsOneMembers":
    "این کد فقط برای یک عضو است؛ پیامکش هم فقط به خود او فرستاده می‌شود.",
  "Sms.BroadcastOff": "اول در «تنظیمات پیامک»، پیامک‌ها و پیامک گروهی را روشن کنید.",
  "Sms.BroadcastNoRecipients": "در این گروه کسی نیست؛ پیامکی فرستاده نمی‌شود.",
  "Sms.BroadcastInProgress": "یک پیامک گروهی دیگر هنوز در حال ارسال است. صبر کنید تا تمام شود.",
  "Sms.BroadcastNotStopped": "فقط پیامک گروهیِ متوقف‌شده را می‌شود ادامه داد.",
  "Sms.BroadcastNotSending": "این پیامک گروهی دیگر در حال ارسال نیست.",
  "Sms.BroadcastChangedConcurrently":
    "این پیامک گروهی هم‌زمان تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // Subscriptions
  "Subscriptions.NotFound": "اشتراک پیدا نشد.",
  "Subscriptions.SessionCountTooLow": "تعداد جلسات باید حداقل ۵ باشد.",
  "Subscriptions.SessionCountTooHigh":
    "حداکثر ۳۰ جلسه می‌شود فروخت؛ لطفاً عددی از ۵ تا ۳۰ بنویسید.",
  "Subscriptions.PriceTooLarge": "قیمت این پلن بیش از حد بزرگ است.",
  "Subscriptions.NothingToRenew": "این عضو اشتراکی برای تمدید ندارد.",
  "Subscriptions.ChangedConcurrently":
    "اشتراک‌های این عضو هم‌زمان توسط شخص دیگری تغییر کرد. دوباره امتحان کنید.",
  "Subscriptions.NotStarted": "اشتراک هنوز شروع نشده است.",
  "Subscriptions.NextStartsTomorrow":
    "جلسات اشتراک امروز تمام شد. اشتراک بعدی از فردا قابل استفاده است.",
  "Subscriptions.Expired": "اشتراک به پایان رسیده است.",
  "Subscriptions.NoSessionsLeft": "جلسات این اشتراک تمام شده است.",
  "Subscriptions.Frozen": "اشتراک فریز شده است.",
  "Subscriptions.Cancelled": "اشتراک لغو شده است.",
  "Subscriptions.NotFrozen": "اشتراک فریز نشده است.",
  "Subscriptions.SingleSessionNotFreezable": "اشتراک تک‌جلسه‌ای قابل فریز شدن نیست.",
  "Subscriptions.FreezeLimitReached": "همهٔ روزهای مجاز فریز این اشتراک استفاده شده است.",
  "Subscriptions.CancelReasonRequired": "دلیل لغو را وارد کنید.",
  "Subscriptions.CancelReasonTooLong": "دلیل لغو بیش از حد طولانی است.",
  "Subscriptions.AlreadyUsed": "از این اشتراک استفاده شده است و دیگر نمی‌توان آن را لغو کرد.",
  "Subscriptions.FreeReasonRequired": "بنویسید چرا این پلن رایگان داده می‌شود.",
  "Subscriptions.FreeReasonTooLong": "دلیل پلن رایگان بیش از حد طولانی است.",
  "Subscriptions.FreeOwnerOnly": "فقط مدیر باشگاه می‌تواند پلن رایگان بدهد.",

  // Discount codes (17.8): the first ones are the Owner's form, the rest why a typed code takes nothing off
  "Discounts.CodeInvalid": "کد باید ۳ تا ۲۰ حرف انگلیسی یا عدد باشد، بدون فاصله.",
  "Discounts.KindInvalid": "نوع تخفیف را انتخاب کنید.",
  "Discounts.PercentInvalid": "درصد باید عددی از ۱ تا ۹۹ باشد.",
  "Discounts.AmountInvalid": "مبلغ تخفیف باید از ۱ تا ۱۰۰٬۰۰۰٬۰۰۰ تومان و بدون اعشار باشد.",
  "Discounts.LastDayInPast": "آخرین روز نمی‌تواند پیش از امروز باشد.",
  "Discounts.MaxUsesInvalid": "تعداد باید از ۱ تا ۱۰۰٬۰۰۰ باشد.",
  "Discounts.CodeAlreadyExists": "این کد قبلاً ساخته شده است. کد دیگری بنویسید.",
  "Discounts.CodeNotFound": "این کد تخفیف پیدا نشد. صفحه را تازه کنید.",
  "Discounts.NotFound": "چنین کد تخفیفی نیست. حروف و عددهایش را دوباره نگاه کنید.",
  "Discounts.Stopped": "این کد تخفیف دیگر فعال نیست.",
  "Discounts.Expired": "مهلت این کد تخفیف تمام شده است.",
  "Discounts.NotForThisMember": "این کد تخفیف برای عضو دیگری است.",
  "Discounts.AlreadyUsed": "از این کد تخفیف قبلاً استفاده شده است. هر عضو یک بار می‌تواند.",
  "Discounts.UsedUp": "ظرفیت این کد تخفیف پر شده است.",
  "Discounts.CoversTheWholePrice":
    "این تخفیف به اندازهٔ قیمت این پلن یا بیشتر از آن است. برای پلنی با جلسات بیشتر می‌شود از آن استفاده کرد.",

  // Announcements (17.9): the Owner's form
  "Announcements.TitleRequired": "عنوان اعلان را بنویسید.",
  "Announcements.TitleTooLong": "عنوان اعلان حداکثر ۸۰ حرف است.",
  "Announcements.TextRequired": "متن اعلان را بنویسید.",
  "Announcements.TextTooLong": "متن اعلان حداکثر ۱۰۰۰ حرف است.",
  "Announcements.AudienceInvalid": "انتخاب کنید اعلان برای چه کسانی است.",
  "Announcements.EndedWithinDaysInvalid": "تعداد روز باید از ۱ تا ۳۶۵۰ باشد.",
  "Announcements.MemberRequired": "عضوی را که اعلان برای اوست انتخاب کنید.",
  "Announcements.LastDayInPast": "آخرین روز نمی‌تواند پیش از امروز باشد.",
  "Announcements.LastDayAfterCode": "آخرین روز اعلان نمی‌تواند بعد از آخرین روز کد تخفیفش باشد.",
  "Announcements.CodeIsOneMembers":
    "این کد تخفیف فقط برای یک عضو است. اعلان هم باید فقط برای همان عضو باشد.",
  "Announcements.NotFound": "این اعلان پیدا نشد. صفحه را تازه کنید.",

  // Buying a plan on the site (17.2)
  "OnlinePayments.Closed": "خرید آنلاین هنوز باز نشده است. برای خرید پلن به باشگاه مراجعه کنید.",
  "OnlinePayments.MembersOnly":
    "برای اولین خرید به پذیرش باشگاه بیایید. بعد از آن پلن‌های بعدی را همین‌جا می‌خرید.",
  "OnlinePayments.EarlierPaymentUnsettled":
    "پرداخت قبلی شما به باشگاه رسیده و در حال تأیید بانک است. تا روشن شدن آن دوباره نخرید.",
  "OnlinePayments.TooManyPlansWaiting":
    "۳ پلن در صف دارید و فعلاً بیشتر از این نمی‌شود خرید. وقتی یکی از آن‌ها شروع شد، دوباره می‌توانید پلن بخرید.",
  "OnlinePayments.PlanRecordedMeanwhile":
    "بعد از شروع این پرداخت، پلن دیگری برایتان ثبت شد. این خرید ثبت نشد و پول آن به کارتتان برمی‌گردد.",
  "OnlinePayments.AmountNotPayable":
    "این مبلغ را نمی‌شود آنلاین پرداخت کرد. با باشگاه تماس بگیرید.",
  "OnlinePayments.GatewayUnavailable":
    "درگاه پرداخت پاسخ نداد و پولی کم نشد. چند دقیقهٔ دیگر دوباره تلاش کنید.",
  "OnlinePayments.NotFound": "این خرید پیدا نشد.",
  "OnlinePayments.EarlierPaymentRecorded":
    "پرداخت قبلی شما رسیده بود و پلن آن همین حالا ثبت شد. آن را در «اشتراک من» ببینید؛ لازم نیست دوباره بخرید.",
  // A purchase from the wallet whose answer was lost, sent again after the gym cancelled its plan (18.5)
  "OnlinePayments.BoughtPlanCancelled":
    "این خرید ثبت شده بود و باشگاه بعد از آن پلن را لغو کرده است؛ پولش به کیف پول شما برگشته و دوباره کم نشد. اگر پلن را می‌خواهید، دوباره بخرید.",
  // Paying a debt in the app (17.7)
  "OnlinePayments.DebtClosed":
    "پرداخت آنلاین بدهی فعلاً بسته است. بدهی‌تان را در پذیرش باشگاه پرداخت کنید.",
  "OnlinePayments.DebtOnlyAtTheDesk":
    "یکی از این موارد فقط در پذیرش باشگاه پرداخت می‌شود. تیک آن را بردارید و دوباره بزنید.",
  "OnlinePayments.EarlierDebtPaymentRecorded":
    "پرداخت قبلی شما رسیده بود و همین حالا ثبت شد؛ لازم نیست دوباره بپردازید. آنچه هنوز مانده در همین فهرست است.",
  "OnlinePayments.EarlierDebtPaymentUnsettled":
    "پرداخت قبلی شما به باشگاه رسیده و در حال تأیید بانک است. تا روشن شدن آن دوباره پرداخت نکنید.",
  // From the API when paying from the wallet (18.5); at the bank the buying page raises it itself.
  "OnlinePayments.OfferChanged":
    "شرایط این خرید همین حالا عوض شد و برای این خرید چیزی پرداخت نکرده‌اید. مبلغ و روز شروع تازه را ببینید و اگر می‌خواهید، دوباره پرداخت را بزنید.",

  // Payments
  "Payments.AmountNotPositive": "مبلغ باید بزرگ‌تر از صفر باشد.",
  "Payments.AmountTooLarge": "مبلغ بیش از حد بزرگ است.",
  "Payments.AmountTooManyDecimals": "مبلغ حداکثر می‌تواند ۲ رقم اعشار داشته باشد.",
  "Payments.ReferenceNumberTooLong": "شماره پیگیری بیش از حد طولانی است.",
  "Payments.MethodInvalid": "روش پرداخت معتبر نیست.",
  "Payments.Overpayment": "این پرداخت از باقی‌ماندهٔ این مورد بیشتر می‌شود.",
  "Payments.RefundReasonRequired": "دلیل را وارد کنید.",
  "Payments.RefundReasonTooLong": "دلیل بیش از حد طولانی است.",
  "Payments.TargetNotFound": "این مورد پیدا نشد. صفحه را تازه کنید.",
  "Payments.NotFound": "این پرداخت پیدا نشد. صفحه را تازه کنید.",
  "Payments.CannotBeUndone":
    "فقط پولی که پذیرش برای یک عضو ثبت کرده می‌تواند «دریافت‌نشده» ثبت شود.",
  "Payments.NoLongerStands":
    "این پرداخت همین حالا برگشت خورده یا موردش لغو شده است. صفحه را تازه کنید.",
  "Payments.HandoverChanged":
    "از وقتی این فرم باز شد، پول ثبت‌شده عوض شده است. مبلغ تازه را ببینید و اگر درست است دوباره تأیید کنید.",
  "Payments.OnlyTheOwnerUndoes": "فقط مدیر می‌تواند بگوید این پول دریافت نشده بود.",
  "Payments.HistoryTooFarBack": "کارمندان فقط پرداخت‌های امروز و ۳ روز قبل از آن را می‌بینند.",
  "Payments.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "Payments.InvalidSource": "بابت پرداخت معتبر نیست.",
  "Payments.InvalidPaidFilter": "فیلتر پرداخت معتبر نیست.",

  // The wallet (کیف پول، §18)
  "Wallet.Off": "شارژ کیف پول خاموش است. مدیر باشگاه آن را در تنظیمات روشن می‌کند.",
  "Wallet.ChargeTooSmall": "این مبلغ از کمترین شارژی که باشگاه می‌پذیرد کمتر است.",
  "Wallet.ChargeTooLarge": "این مبلغ از بیشترین شارژی که باشگاه در هر بار می‌پذیرد بیشتر است.",
  "Wallet.BalanceTooLarge": "با این شارژ، موجودی کیف پول از سقفی که باشگاه گذاشته بیشتر می‌شود.",
  "Wallet.AlreadyEntered": "این درخواست قبلاً ثبت شده بود و دوباره ثبت نشد.",
  "Wallet.AlreadyEnteredDifferently":
    "این درخواست قبلاً با مبلغ یا روش دیگری ثبت شده بود و این بار چیزی ثبت نشد.",
  "Wallet.RequestIdRequired": "صفحه را تازه کنید و دوباره ثبت کنید.",
  "Wallet.NotEnoughBalance": "موجودی کیف پول برای این مبلغ کافی نیست.",
  "Wallet.CannotPayForThis": "با کیف پول نمی‌شود پول فروشگاه، آنالیز و متفرقه را پرداخت کرد.",
  "Wallet.OnlyForMembers": "فقط اعضا کیف پول دارند؛ این مورد به نام عضوی ثبت نشده است.",
  "Wallet.LimitsRequired":
    "برای روشن‌کردن کیف پول، کمترین و بیشترین مبلغ شارژ و سقف موجودی را وارد کنید.",
  "Wallet.MinChargeAboveMax": "کمترین مبلغ شارژ نمی‌تواند از بیشترین آن بیشتر باشد.",
  "Wallet.MaxChargeAboveMaxBalance": "بیشترین مبلغ شارژ نمی‌تواند از سقف موجودی بیشتر باشد.",
  "Wallet.MaxBalanceBelowLargestPlan":
    "سقف موجودی نمی‌تواند از قیمت بزرگ‌ترین پلن (۳۰ جلسه) کمتر باشد، وگرنه آن پلن را نمی‌شود با کیف پول خرید.",
  "Wallet.SettingsChangedConcurrently":
    "تنظیمات کیف پول هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",
  "Wallet.OnlineClosed": "شارژ آنلاین کیف پول بسته است. برای شارژ به پذیرش باشگاه بیایید.",
  "Wallet.EarlierChargeRecorded":
    "شارژ قبلی‌تان پرداخت شده بود و همین حالا در کیف پولتان نشست. موجودی تازه را ببینید؛ اگر باز هم می‌خواهید شارژ کنید، دوباره بزنید.",
  "Wallet.EarlierChargeUnsettled":
    "پول شارژ قبلی‌تان رسیده و بانک هنوز آن را تأیید نهایی نکرده است. معمولاً تا چند دقیقهٔ دیگر در کیف پولتان می‌نشیند؛ دوباره شارژ نکنید.",
  "Wallet.BankTransferOnly":
    "در این کیف پول پولی هست که آنلاین پرداخت شده و موجودی‌اش فقط با انتقال بانکی پس داده می‌شود.",
  "Wallet.TrackingNumberRequired": "شماره پیگیری انتقال بانکی را وارد کنید.",
  "Wallet.MoreThanTheDeskTook":
    "پذیرش با این روش این‌قدر در این کیف پول نگذاشته است. مبلغ و روش همان شارژ اشتباه را وارد کنید.",

  // Settling several items at once (تسویه یکجا)
  "Settlements.NoItems": "دست‌کم یک مورد را برای تسویه انتخاب کنید.",
  "Settlements.DuplicateItem": "یک مورد دو بار در تسویه آمده است.",
  "Settlements.DebtChanged":
    "بدهی این عضو در این فاصله تغییر کرد و چیزی ثبت نشد. فهرست تازه را بررسی کنید و دوباره تأیید کنید.",

  // Lockers
  "Lockers.NotFound": "کمد پیدا نشد.",
  "Lockers.Occupied": "این کمد اشغال است و نمی‌توان آن را از سرویس خارج کرد.",
  "Lockers.OutOfService": "این کمد خارج از سرویس است. کمد دیگری انتخاب کنید.",
  "Lockers.ChangedConcurrently":
    "این کمد هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // Attendance
  "Attendance.NoSubscription": "این عضو اشتراکی ندارد.",
  "Attendance.AlreadyCheckedIn": "این عضو هم‌اکنون داخل باشگاه است.",
  "Attendance.ChangedConcurrently": "ورود هم‌زمان با شخص دیگری ثبت شد. دوباره امتحان کنید.",
  "Attendance.LockerTaken": "این کمد را کس دیگری گرفته است. کمد دیگری انتخاب کنید.",
  "Attendance.LockersStillFree":
    "هنوز کمد آزاد هست؛ ورود بدون کمد فقط وقتی است که همهٔ کمدها پر باشند.",
  "Attendance.ReserveFull": "هر ۱۵ جای ورود بدون کمد پر است.",
  "Attendance.SameLocker": "این مراجعه همین حالا همین کمد را دارد.",
  "Attendance.NotFound": "ورود و خروج یافت نشد.",
  "Attendance.NotOpen": "این ورود قبلاً بسته شده است.",
  "Attendance.CancelWindowExpired": "مهلت لغو این ورود گذشته است.",
  "Attendance.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "Attendance.SaleInvalid": "فروش همراه ورود نامعتبر است.",
  "Attendance.CancelChoiceRequired": "مشخص نشده است با خریدهای این مراجعه چه شود.",
  "Attendance.CafeOrderNotOnVisit":
    "یکی از خریدهای بوفه در این فاصله تغییر کرده است. پنجره را ببندید و دوباره امتحان کنید.",
  "Attendance.SaleNotOnVisit":
    "یکی از فروش‌های فروشگاه، آنالیز یا متفرقه در این فاصله تغییر کرده است. پنجره را ببندید و دوباره امتحان کنید.",
  "Attendance.GuestNameRequired": "نام و نام خانوادگی مهمان را وارد کنید.",
  "Attendance.GuestNameTooLong": "نام مهمان حداکثر ۲۰۰ نویسه است.",
  "Attendance.GuestHasUnpaidPurchases":
    "مهمان خرید پرداخت‌نشده دارد. ابتدا با «تسویه یکجا» آن را پرداخت کنید.",
  "Attendance.NotGuestVisit": "این ورود متعلق به مهمان نیست.",
  "Attendance.CardioChargeMissing":
    "این ورود فقط هوازی است: پیش از ثبت خروج، مبلغ هوازی را ثبت کنید (پرداخت‌نشده هم بدهی عضو می‌شود).",
  "Attendance.AfterLastEntry":
    "ورود بسته است: ساعت آخرین ورود امروز گذشته و تا پایان امروز هیچ ورودی ثبت نمی‌شود. خروج، تسویه و بقیهٔ کارها باز است.",

  // The last entry of each day (§7 *Last entry*)
  "LastEntry.TimeOutOfRange": "ساعت آخرین ورود باید بین ۱۲:۰۰ و ۲۲:۵۵ باشد.",
  "LastEntry.TimeNotOnStep": "دقیقهٔ آخرین ورود باید یکی از ۰۰، ۰۵، ۱۰ … ۵۵ باشد.",
  "LastEntry.ChangedConcurrently":
    "ساعت‌های آخرین ورود هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // Gym services (هوازی)
  "ServiceCharges.NotFound": "هزینهٔ خدمات پیدا نشد.",
  "ServiceCharges.KindInvalid": "نوع خدمت معتبر نیست.",
  "ServiceCharges.AmountNotPositive": "مبلغ باید بزرگ‌تر از صفر باشد.",
  "ServiceCharges.AmountTooLarge": "مبلغ بیش از حد بزرگ است.",
  "ServiceCharges.AmountTooManyDecimals": "مبلغ حداکثر می‌تواند ۲ رقم اعشار داشته باشد.",
  "ServiceCharges.VisitNotOpen":
    "این ورود بسته شده است؛ برای اصلاح مبلغ باید آن را با ذکر دلیل ابطال کنید.",
  "ServiceCharges.AlreadyCharged": "برای این ورود قبلاً مبلغ هوازی ثبت شده است.",
  "ServiceCharges.AlreadyVoided": "این مبلغ قبلاً ابطال شده است.",
  "ServiceCharges.AlreadyPaid":
    "برای این مبلغ پرداختی ثبت شده است؛ برای اصلاح آن را با ذکر دلیل ابطال کنید.",
  "ServiceCharges.VoidReasonRequired": "دلیل ابطال را وارد کنید.",
  "ServiceCharges.VoidReasonTooLong": "دلیل ابطال بیش از حد طولانی است.",
  "ServiceCharges.ChangedConcurrently":
    "این مبلغ هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",
  "ServiceCharges.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "ServiceCharges.DescriptionRequired": "نام کالا را وارد کنید.",
  "ServiceCharges.DescriptionTooLong": "نام کالا حداکثر ۱۰۰ نویسه است.",
  "ServiceCharges.QuantityInvalid": "تعداد باید عددی از ۱ تا ۹۹۹ باشد.",
  "ServiceCharges.ShopItemsRequired": "دست‌کم یک کالا وارد کنید.",
  "ServiceCharges.TooManyShopItems": "در هر فروش حداکثر ۵۰ کالا ثبت می‌شود.",
  "ServiceCharges.SaleNotEditable":
    "فروش فروشگاه، آنالیز یا متفرقه ویرایش نمی‌شود؛ آن را با ذکر دلیل ابطال کنید و دوباره ثبت کنید.",

  // Cafe: categories and products (no stock anywhere — BUSINESS_RULES.md §8)
  "ProductCategories.NotFound": "دسته‌بندی پیدا نشد.",
  "ProductCategories.NameAlreadyExists": "دسته‌بندی دیگری با همین نام وجود دارد.",
  "ProductCategories.NameRequired": "نام دسته‌بندی را وارد کنید.",
  "ProductCategories.NameTooLong": "نام دسته‌بندی بیش از حد طولانی است.",
  "ProductCategories.NotEmpty":
    "این دسته‌بندی محصول دارد و حذف نمی‌شود. اول محصول‌ها را به دسته‌بندی دیگری منتقل کنید.",
  "ProductCategories.ChangedConcurrently":
    "این دسته‌بندی هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",
  "Products.NotFound": "محصول پیدا نشد.",
  "Products.NameAlreadyExists": "محصول دیگری با همین نام وجود دارد.",
  "Products.NameRequired": "نام محصول را وارد کنید.",
  "Products.NameTooLong": "نام محصول بیش از حد طولانی است.",
  "Products.CategoryRequired": "دسته‌بندی محصول را انتخاب کنید.",
  "Products.CategoryNotFound": "دسته‌بندی انتخاب‌شده پیدا نشد.",
  "Products.PriceNegative": "قیمت نمی‌تواند منفی باشد.",
  "Products.PriceTooLarge": "قیمت بیش از حد بزرگ است.",
  "Products.PriceTooManyDecimals": "قیمت حداکثر می‌تواند ۲ رقم اعشار داشته باشد.",
  "Products.Inactive": "این محصول غیرفعال است و قابل فروش نیست.",
  "Products.ChangedConcurrently":
    "این محصول هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // Cafe orders (BUSINESS_RULES.md §8)
  "CafeOrders.NotFound": "سفارش پیدا نشد.",
  "CafeOrders.NoItems": "سبد خرید خالی است.",
  "CafeOrders.TooManyItems": "تعداد ردیف‌های سفارش بیش از حد مجاز است.",
  "CafeOrders.QuantityInvalid": "تعداد هر محصول باید بین ۱ تا ۹۹۹ باشد.",
  "CafeOrders.DuplicateProduct": "یک محصول دو بار در سبد آمده است؛ آن را در یک ردیف جمع کنید.",
  "CafeOrders.ProductNotFound": "یکی از محصول‌های سبد دیگر وجود ندارد.",
  "CafeOrders.WalkInMustBePaidInFull":
    "سفارش بدون عضو باید همان لحظه کامل پرداخت شود. برای پرداخت بعدی، عضو را انتخاب کنید.",
  "CafeOrders.PaidMoreThanTheOrder": "مبلغ پرداختی از مبلغ سفارش بیشتر است.",
  "CafeOrders.AlreadyEntered": "این سفارش بار اول ثبت شده بود و دوباره ثبت نشد.",
  "CafeOrders.AlreadyEnteredDifferently":
    "سفارش قبلی با سبد یا پرداخت دیگری ثبت شده بود و این یکی ثبت نشد. «سفارش‌ها» را ببینید؛ اگر این هم فروخته شده، دوباره ثبتش کنید.",
  "CafeOrders.RequestIdInvalid": "صفحه را تازه کنید و دوباره ثبت کنید.",
  "CafeOrders.AlreadyCancelled": "این سفارش قبلاً لغو شده است.",
  "CafeOrders.CancelReasonRequired": "دلیل لغو را وارد کنید.",
  "CafeOrders.CancelReasonTooLong": "دلیل لغو بیش از حد طولانی است.",
  "CafeOrders.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "CafeOrders.VisitNotOpen": "این عضو دیگر داخل باشگاه نیست؛ خرید را از صفحهٔ بوفه ثبت کنید.",
  "CafeOrders.VisitOfAnotherMember": "این مراجعه متعلق به عضو دیگری است.",
  "CafeOrders.ChangedConcurrently":
    "این سفارش هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // Expenses (BUSINESS_RULES.md §9)
  "ExpenseCategories.NotFound": "دسته‌بندی هزینه پیدا نشد.",
  "ExpenseCategories.NameAlreadyExists": "دسته‌بندی هزینهٔ دیگری با همین نام وجود دارد.",
  "ExpenseCategories.NameRequired": "نام دسته‌بندی را وارد کنید.",
  "ExpenseCategories.NameTooLong": "نام دسته‌بندی بیش از حد طولانی است.",
  "ExpenseCategories.ChangedConcurrently":
    "این دسته‌بندی هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",
  "Expenses.NotFound": "هزینه پیدا نشد.",
  "Expenses.AmountNotPositive": "مبلغ باید بزرگ‌تر از صفر باشد.",
  "Expenses.AmountTooLarge": "مبلغ بیش از حد بزرگ است.",
  "Expenses.AmountTooManyDecimals": "مبلغ حداکثر می‌تواند ۲ رقم اعشار داشته باشد.",
  "Expenses.CategoryRequired": "دسته‌بندی هزینه را انتخاب کنید.",
  "Expenses.CategoryNotFound": "دسته‌بندی انتخاب‌شده پیدا نشد.",
  "Expenses.DateInFuture": "تاریخ هزینه نمی‌تواند بعد از امروز باشد.",
  "Expenses.DescriptionRequired": "شرح هزینه را وارد کنید.",
  "Expenses.DescriptionTooLong": "شرح هزینه بیش از حد طولانی است.",
  "Expenses.ReferenceNumberTooLong": "شمارهٔ مرجع بیش از حد طولانی است.",
  "Expenses.AlreadyVoided": "این هزینه باطل شده است و دیگر تغییر نمی‌کند.",
  "Expenses.VoidReasonRequired": "دلیل ابطال را وارد کنید.",
  "Expenses.VoidReasonTooLong": "دلیل ابطال بیش از حد طولانی است.",
  "Expenses.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "Expenses.ChangedConcurrently":
    "این هزینه هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",
  "Expenses.LinkedToPayable":
    "این هزینه از پرداخت یک چک یا قسط ثبت شده است. برای تغییرش، آن چک یا قسط را در «چک و قسط» به در انتظار برگردانید.",

  // Cheques and instalments (BUSINESS_RULES.md §9 *Cheques and instalments*)
  "Payables.NotFound": "چک یا قسط پیدا نشد.",
  "Payables.AmountNotPositive": "مبلغ باید بزرگ‌تر از صفر باشد.",
  "Payables.AmountTooLarge": "مبلغ بیش از حد بزرگ است.",
  "Payables.AmountTooManyDecimals": "مبلغ حداکثر می‌تواند ۲ رقم اعشار داشته باشد.",
  "Payables.PayeeRequired": "نام گیرنده را وارد کنید.",
  "Payables.PayeeTooLong": "نام گیرنده بیش از حد طولانی است.",
  "Payables.DescriptionRequired": "شرح را وارد کنید.",
  "Payables.DescriptionTooLong": "شرح بیش از حد طولانی است.",
  "Payables.CategoryRequired": "دسته‌بندی هزینه را انتخاب کنید.",
  "Payables.CategoryNotFound": "دسته‌بندی انتخاب‌شده پیدا نشد.",
  "Payables.InstallmentNumbersRequired": "شمارهٔ قسط و تعداد کل قسط‌ها را وارد کنید.",
  "Payables.InstallmentNumbersOnlyForInstallments": "چک شمارهٔ قسط ندارد.",
  "Payables.InstallmentCountOutOfRange": "تعداد کل قسط‌ها باید بین ۱ و ۳۶۰ باشد.",
  "Payables.InstallmentNumberOutOfRange": "شمارهٔ قسط باید بین ۱ و تعداد کل قسط‌ها باشد.",
  "Payables.ChequeNotDueYet": "چک پیش از تاریخش پاس نمی‌شود.",
  "Payables.AlreadyPaid": "این مورد پرداخت شده است. برای تغییرش، اول آن را به در انتظار برگردانید.",
  "Payables.AlreadyCancelled": "این مورد باطل شده است و دیگر تغییر نمی‌کند.",
  "Payables.NotPaid": "فقط چک یا قسطِ پرداخت‌شده به در انتظار برمی‌گردد.",
  "Payables.CancelReasonRequired": "دلیل ابطال را وارد کنید.",
  "Payables.CancelReasonTooLong": "دلیل ابطال بیش از حد طولانی است.",
  "Payables.RevertReasonRequired": "دلیل برگشت را وارد کنید.",
  "Payables.RevertReasonTooLong": "دلیل برگشت بیش از حد طولانی است.",
  "Payables.ChangedConcurrently":
    "این مورد هم‌زمان توسط شخص دیگری تغییر کرد. صفحه را دوباره باز کنید و دوباره امتحان کنید.",

  // SMS
  "Notifications.NotPending": "این پیامک دیگر در صف ارسال نیست.",
  "Notifications.NotSent": "وضعیت تحویل فقط برای پیامکِ ارسال‌شده ثبت می‌شود.",
  "Notifications.DeliveryRefunded":
    "هزینهٔ این پیامک برگشت داده شده و وضعیت تحویلش دیگر تغییر نمی‌کند.",
  "Notifications.NotFound": "این پیامک پیدا نشد.",
  "Notifications.NotResendable":
    "فقط پیامکی که ناموفق بوده، وضعیتش نامعلوم است یا کاوه‌نگار لغوش کرده دوباره فرستاده می‌شود. فهرست را تازه کنید.",
  "Notifications.NotCancelledByProvider":
    "فقط پیامکی که کاوه‌نگار لغوش کرده خودکار دوباره فرستاده می‌شود.",
  "Notifications.AutoResendsUsedUp": "این پیامک به تعداد مجاز خودکار دوباره فرستاده شده است.",
  "Notifications.OutsideSendingHours": "پیامک فقط بین ساعت ۸:۰۰ تا ۲۲:۰۰ فرستاده می‌شود.",
  "Notifications.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "Notifications.ChangedConcurrently":
    "این پیامک هم‌زمان تغییر کرد. فهرست را تازه کنید و دوباره امتحان کنید.",

  // Reports
  "Reports.DateRangeRequired": "تاریخ شروع و پایان گزارش را انتخاب کنید.",
  "Reports.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "Reports.RangeTooLong": "بازهٔ گزارش حداکثر یک سال (۳۶۶ روز) است.",

  // Audit
  "Audit.InvalidDateRange": "بازهٔ تاریخ نامعتبر است.",
  "Audit.ConflictingUserFilter": "یا یک کاربر را انتخاب کنید یا «سیستم» را، نه هر دو را.",

  // Paging
  "Paging.PageInvalid": "شمارهٔ صفحه نامعتبر است.",
  "Paging.PageSizeInvalid": "تعداد ردیف‌های هر صفحه نامعتبر است.",
};

/** Shown when the server could not be reached at all. */
export const networkErrorMessage = "ارتباط با سرور برقرار نشد. اتصال را بررسی کنید.";

/**
 * Shown when the proxy answered for an API that is not up (roadmap 13.2g): Caddy's 502 while the
 * API restarts during a release, or a 503 or 504 on the way there. It passes in a minute, so the
 * desk is told to wait and try again rather than that something unexpected went wrong.
 */
export const serverRestartingMessage =
  "سرور در حال راه‌اندازی دوباره است؛ چند لحظه دیگر دوباره امتحان کنید.";

const serverRestartingStatuses = new Set([502, 503, 504]);

function isProblem(value: unknown): value is ApiProblem {
  return typeof value === "object" && value !== null;
}

/**
 * The Persian sentence for a failed request. An unknown code still gets a Persian sentence,
 * plus the correlation id, which is what the Owner can quote when reporting it.
 */
export function errorMessage(problem: unknown): string {
  if (problem instanceof TypeError) {
    return networkErrorMessage;
  }

  if (isProblem(problem) && problem.code !== undefined) {
    const message = errorMessages[problem.code];
    if (message !== undefined) {
      return message;
    }
  }

  if (isProblem(problem) && serverRestartingStatuses.has(Number(problem.status))) {
    return serverRestartingMessage;
  }

  const correlationId = isProblem(problem) ? problem.correlationId : undefined;

  return correlationId === undefined
    ? errorMessages["General.Unexpected"]!
    : `${errorMessages["General.Unexpected"]} کد پیگیری: ${correlationId}`;
}

/**
 * Per-field Persian messages from a 400's `errors`, keyed by the JSON property name, which is
 * the same name the form field uses. The first error of each field is enough to show.
 */
export function fieldErrors(problem: unknown): Record<string, string> {
  if (!isProblem(problem) || problem.errors === undefined) {
    return {};
  }

  const result: Record<string, string> = {};
  for (const [field, errors] of Object.entries(problem.errors)) {
    const first = errors[0];
    if (first !== undefined) {
      result[field] = errorMessages[first.code] ?? first.description;
    }
  }

  return result;
}
