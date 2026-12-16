import { StudentListPage } from "./StudentList";

/**
 * The trainer's «شاگردان قبلی» (BUSINESS_RULES.md §15 *Past students*, roadmap 15.7s): the inactive
 * students the trainer moved here with «به قبلی‌ها», the ones they feel will not renew, opened from
 * their card under «شاگردان غیرفعال» on the home, with their own search. Still the trainer's students:
 * «بازگرداندن» takes one back to «شاگردان غیرفعال», and a «تمدید» straight to «شاگردان من».
 */
export function PastStudentsPage() {
  return <StudentListPage part="past" />;
}
