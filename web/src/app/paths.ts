/** Route paths, named once so guards, links and redirects cannot disagree about a URL. */
export const paths = {
  /** The locker map, "ورود با کمد": the first screen for everyone (BUSINESS_RULES.md §7). */
  home: "/",
  login: "/login",
  changePassword: "/change-password",
  staff: "/staff",
  /** The gym's trainers, "مربیان", who sign in on the site (BUSINESS_RULES.md §15 *Trainers*). */
  trainers: "/trainers",
  status: "/status",
  members: "/members",
  newMember: "/members/new",
  member: (id: string) => `/members/${id}`,
  editMember: (id: string) => `/members/${id}/edit`,
  /** People who signed up on the site and never came, "کاربران سایت" (BUSINESS_RULES.md §16 *Site users*). */
  siteUsers: "/site-users",
  settings: "/settings",
  attendance: "/attendance",
  /** The gym's history, "تاریخچه": check-ins, payments and هوازی (BUSINESS_RULES.md §12). */
  history: "/history",
  cafe: "/cafe",
  cafeOrders: "/cafe/orders",
  cafeMenu: "/cafe/menu",
  expenses: "/expenses",
  /** The cheques the gym gave and its instalments, "چک و قسط" (BUSINESS_RULES.md §9 *Cheques and instalments*). */
  payables: "/payables",
  /** The Owner's discount codes, "کدهای تخفیف" (BUSINESS_RULES.md §3 *Discount codes*, 17.8). */
  discountCodes: "/discount-codes",
  /** What the Owner tells the members in their app, "اعلان‌ها" (BUSINESS_RULES.md §19, 17.9). */
  announcements: "/announcements",
  /** Which SMS the gym sends and when, "تنظیمات پیامک" (BUSINESS_RULES.md §10). */
  smsSettings: "/sms-settings",
  /** Every SMS sent, its cost and its resend, "پیامک‌ها" (BUSINESS_RULES.md §10 *The SMS history*). */
  smsMessages: "/sms",
  /** The broadcast's card on «تنظیمات پیامک», where one is written and sent (task 10.15). */
  smsBroadcast: "/sms-settings#broadcast",
  /** Today at a glance on the Owner's phone, "خلاصهٔ امروز" (BUSINESS_RULES.md §12 *Today's summary*). */
  todaySummary: "/today",
  /** The Owner's dashboard, "داشبورد" (BUSINESS_RULES.md §12 *Dashboard*). */
  dashboard: "/dashboard",
  /** Who changed what and when, "گزارش تغییرات" (BUSINESS_RULES.md §11 *The audit screen*). */
  auditLogs: "/audit-logs",
  /** The shop's contact ways, "راه‌های تماس" (BUSINESS_RULES.md §16 *The shop admin*). */
  shopContacts: "/shop/contacts",
  /** The shop's products, "کالاها" (§16 *Products*, 16.3). */
  shopProducts: "/shop/products",
  shopNewProduct: "/shop/products/new",
  shopProduct: (id: string) => `/shop/products/${id}`,
  /** The shop's categories, "دسته‌بندی‌ها" (§16 *Products*: one level). */
  shopCategories: "/shop/categories",
  /** Where a shop admin lands, and where every gym page sends them (ADR 0011): the products. */
  shopHome: "/shop/products",
} as const;
