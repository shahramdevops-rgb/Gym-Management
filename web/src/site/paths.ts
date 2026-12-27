/** The site app's addresses (roadmap 15.3). Few, and none shared with the panel's. */
export const sitePaths = {
  home: "/",
  signIn: "/sign-in",
  signUp: "/sign-up",
  /** The member picks a trainer (15.4). */
  trainers: "/trainers",
  /** One trainer's page: photo, details, hours (14.1). */
  trainer: (trainerId: string) => `/trainers/${trainerId}`,
  trainerPattern: "/trainers/:trainerId",
  /** The trainer's «تمام سانس‌های من» (15.6a). */
  timetable: "/timetable",
  /** The trainer's «شاگردان من», a page of its own since 1405/08/20; the active students since 15.7p. */
  students: "/students",
  /**
   * The trainer's «شاگردان غیرفعال» (15.7p). A static segment, so React Router puts it before
   * `studentPattern`'s `:memberId`.
   */
  inactiveStudents: "/students/inactive",
  /** The trainer's «شاگردان قبلی» (15.7s), static as `inactiveStudents`. */
  pastStudents: "/students/past",
  /** A student's profile, opened from their name (15.7p). */
  studentProfile: (memberId: string) => `/students/${memberId}/profile`,
  studentProfilePattern: "/students/:memberId/profile",
  /** The trainer's «برنامهٔ ثابت» of one student (15.6b). */
  student: (memberId: string) => `/students/${memberId}`,
  studentPattern: "/students/:memberId",
  /** The member's «سانس‌های من» (15.6b). */
  mySessions: "/sessions",
  /** The trainer's «حضور امروز» (15.7). */
  today: "/today",
  /** The trainer's «حضور» of one student, by Jalali month (15.7). */
  studentAttendance: (memberId: string) => `/students/${memberId}/attendance`,
  studentAttendancePattern: "/students/:memberId/attendance",
  /** The member's «حضور من», by Jalali month (15.7j). */
  myAttendance: "/my-attendance",
  /** «اشتراک و سوابق من»: the member's area of one who is also a trainer (15.7r). */
  membership: "/membership",
  /** The member's «کیف پول من» (18.5): the balance and everything that moved it. */
  wallet: "/wallet",
  /** «پرداخت بدهی» (17.7), opened from «بدهی من». */
  debt: "/debt",
  /** The member's «اعلان‌ها», opened from the bell (17.9). */
  announcements: "/announcements",
  /** «خرید پلن» (17.3); the public page's `/app/buy` leads here. */
  buy: "/buy",
  /**
   * The same, opened on a number of sessions, and on the discount code typed for them (17.8): back from
   * charging the wallet for that plan (18.6).
   */
  buySessions: (sessions: number, code?: string) =>
    `/buy?sessions=${sessions}${code === undefined ? "" : `&code=${encodeURIComponent(code)}`}`,
  /** The same with an announcement's code typed (17.9); the member still chooses the sessions. */
  buyWithCode: (code: string) => `/buy?code=${encodeURIComponent(code)}`,
  /** What became of one purchase (17.3): where the member lands when they are back from the bank. */
  purchase: (purchaseId: string) => `/purchases/${purchaseId}`,
  purchasePattern: "/purchases/:purchaseId",
  /** The same of a charge of the wallet (18.6): the word tells the page what it is before the gym does. */
  charge: (chargeId: string) => `/purchases/${chargeId}?charge=1`,
  /** The same of a debt paid at the bank (17.7). */
  debtPayment: (paymentId: string) => `/purchases/${paymentId}?debt=1`,
  /** The same for a return that names no payment of the gym (`OnlinePayments:ResultUrl`). */
  purchases: "/purchases",
} as const;

/**
 * The gym's public page, linked at the foot of the home (asked by the developer, 2026-11-03).
 * Its own host on the server, the address its canonical link names; in development the copy
 * `npm run dev:site` serves beside the app (web/vite.site.config.ts).
 */
export const gymSiteAddress = import.meta.env.PROD
  ? "https://pasargadgymplus.ir/"
  : "/public-site/";
