# Gym Management — Roadmap

How to use this file:
- Each task (for example `0.1`) is sized for one Claude Code session.
- Start a task with `/next-task 0.1`. Run `/clear` between tasks.
- A task is finished only when its "Done when" check passes and its tests are green.
- From Phase 1 on, every phase ends with a UI task, so each feature is visible in the Persian app as soon as its API is done.

Milestones:
- **MVP 1 (Phases 0–6):** front desk runs live: members, plans, subscriptions, payments, lockers, attendance.
- **MVP 2 (Phases 7–9):** cafe, expenses, owner dashboard.
- **Complete (Phases 10–12):** SMS, audit UI, hardening, portfolio polish.

Release order (decided by the developer on 1405/07/26, 2026-10-18):
1. **Done 2026-10-20:** the SMS release, 10.6 to 10.15, from `main`, as one complete version
   (`20261020-0246-099e551`, 10.6), Kavenegar live with every kind off until the Owner turns them on.
   **Done 2026-10-23:** 10.16 (sending again what Kavenegar cancelled), 10.17 (three changes to
   the SMS settings) and 10.18 (new wording for the absence, welcome and birthday SMS), as one
   small release from `main` (`20261023-2305-6bcb031`, 10.18).
2. Then Phase 13's look and mobile (13.1 and 13.2) as a release of its own. **Merged into `main`
   on 2026-10-23 (1405/08/01)**, asked by the developer, with the SMS work of 10.7 to 10.18 brought
   into the new look (*Merged with the SMS work* under Phase 13). **Done 2026-10-25 (1405/08/03),
   00:43:** released with 14.5 (the panel out of search results) as `20261025-0043-0d08196`,
   frontend only (*Release `20261025-0043-0d08196`* under Phase 13). The Docker/apt, rootless and
   edge nights keep their own nights.
3. The public site (Phase 14) has no link to the panel; it is built on its own branch and released
   on its own, when the developer chooses, never inside the SMS release.
4. **Restart done 2026-10-20, 03:21**, the same night as the SMS release, by the developer's choice
   once the release was seen healthy: `./backup.sh run` first, `sudo reboot`, back in about a
   minute with all three containers healthy on their own and `/var/run/reboot-required` gone.
   **Still open:** 19 packages to upgrade, Docker among them (`docker-ce`, `containerd.io`,
   `docker-compose-plugin`, …), which restarts every container: `./backup.sh run`, then
   `sudo apt upgrade`, then a reboot if asked, on a night of its own, not with a release.

## The panel is closed (1405/08/03, 2026-10-25)
**Closed by the developer** after the release `20261025-0043-0d08196`: every task of Phases 0 to
13 is done and on the server, with 14.5. From here the work is the public site (Phase 14). The
panel is opened again only for a new feature or a change the developer asks for; such a task gets
its own number in the phase it belongs to, plan first, as before. Releases keep the rules of
docs/DEPLOYMENT.md (late at night, `./backup.sh run` first).

Still open around the panel (none of it code, or waiting for someone else):
- **Gym PC backups:** `deploy/pull-backup.ps1` on the gym's computer, once it is set up (6.5,
  *First release over real data*). Until then the dumps are on the server and in `D:\GymBackups`
- **Server night:** the 19 apt upgrades with Docker (item 4 above)
- ~~**The Owner** fills in «تنظیمات پیامک»~~ **Done** by 1405/08/03 (the developer said so); the
  line's account still has to stay charged (10.6)
- **Optional:** releases by registry pull instead of `scp` (6.4); the edge Caddy shared with
  another site, only if that site moves onto this server
- ~~**GitHub history**~~ **Done 1405/08/03:** the `Co-Authored-By: Claude` (189) and
  `Claude-Session:` (14) lines removed from the old messages by rewriting `main`, files, authors and
  dates unchanged; every commit id changed, so ids written before that day are old ones:
  docs/git-history-map.md. Old history kept in `D:\gymbackups\gym-git-before-rewrite-20261025.bundle`.
  Commits from 2026-10-25 are `Shahram Azghandi <shahramdevops@gmail.com>`

Next: **members and trainers on the site (Phase 15):** 15.0 is done (ADR 0010 accepted
  1405/08/03); 15.1, 15.2, 15.3 (a and b), 15.4 (a, b and c) and 15.5 (a and b) are done on their
  merged and released as Release 1 (`20261030-0329-ad005a3`, 1405/08/08, a quiet launch); the next
  step is **15.6, the trainer's timetable**. Phase 14's 14.1 to 14.3 still wait for the
  gym's trainers, links and photos; 14.4 closed with 15.3b
- **Queued: the online shop and site users (Phase 16)**, asked by the developer on 1405/08/19
  (2026-11-10); 16.0 done (ADR 0011 accepted 1405/08/19); **16.1** built 1405/08/19 on
  `task/16.1-site-users` (site users and the phone search), merged, not released; **16.2** built
  1405/08/20 on `task/16.2-shop-admin` (the shop admin and the contact ways), not released; next
  16.3. The
  eNamad first (1405/08/20): 16.2 to 16.4 and 16.9 make a showcase to apply with, the rest is built
  while it is reviewed
- **Next: buying a plan online (Phase 17)**, asked by the developer on 1405/10/03 (2026-12-24), the
  eNamad applied for beside it; 17.0 (ADR 0012, §17) and 17.1 (the prices on the site) merged on
  1405/10/03 and released that evening with 14.1 (`20261224-1947-ca917168`); 17.2, the payment core,
  built the same day on `task/17.2-payment-core`, 17.3, buying in the app, on
  `task/17.3-buy-in-app` on top of it, and 17.4, online plans in the panel, on
  `task/17.4-online-in-panel` on top of that; the three merged on 1405/10/04, with buying closed, not
  released; then 17.5, which waits for the gateway (the eNamad arrived on 1405/10/06). 17.6, several plans
  in the line, merged on 1405/10/06, not released. 17.9, announcements in the members' app, built the same
  day, not released; 17.10, a code sent by SMS, merged on 1405/10/07, not released
- **The wallet (Phase 18)**, asked by the developer on 1405/10/03 (2026-12-24), built on its own branch
  and merged into `main` on 1405/10/06 (2026-12-27) on the developer's word, not released: 18.0 to 18.6,
  18.8 (what it pays by itself), 18.9 (with a discount code) and 18.10 (in the members' list). Both its
  switches are off until the Owner turns them on. 18.11, what is cancelled goes to the wallet, built the
  same day, merged on 1405/10/07, not released. No code is left in either phase

---

## Phase 0 — Foundation

### 0.1 Repository and solution skeleton
- [x] `git init`, `.gitignore` (dotnet and node), `.editorconfig`, `global.json` pinning .NET 10
- [x] Solution with Gym.Domain, Gym.Application, Gym.Infrastructure, Gym.Api
- [x] Test projects: Gym.Domain.Tests, Gym.Api.IntegrationTests
- [x] Project references following the dependency rule
- [x] `Directory.Build.props`: nullable enabled, implicit usings, warnings as errors
- [x] `Directory.Packages.props`: central package management

Done when: `dotnet build` succeeds with zero warnings.

### 0.2 Local infrastructure
- [x] `docker-compose.yml`: postgres:18 (named volume, health check) and Seq
- [x] Connection string in `appsettings.Development.json` without the password; password in user-secrets
- [x] Short README section: how to start local infrastructure

Done when: `docker compose up -d` shows both containers healthy.

### 0.3 Persistence foundation
- [x] `IAppDbContext` in Application; `AppDbContext` in Infrastructure
- [x] Npgsql and snake_case naming
- [x] Base `Entity` (Guid v7 id, CreatedAt/By, UpdatedAt/By)
- [x] Interceptor setting audit timestamps (user id stubbed until Phase 1)
- [x] Initial migration applied
- [x] `/health` endpoint including a database check

Done when: the migration applies and `/health` returns healthy.

### 0.4 API plumbing
- [x] `AddApplication()` and `AddInfrastructure()` extension methods
- [x] Serilog: console and Seq, request logging, correlation id
- [x] OpenAPI document and Scalar UI (Development only)
- [x] `TimeProvider.System` registered
- [x] CORS policy for the Vite dev server (Development only)

Done when: Scalar opens and request logs appear in Seq.

### 0.5 Errors and validation
- [x] `Result`, `Result<T>`, `Error`, `ErrorType` in Domain/Common
- [x] `ToHttpResult()` mapping to ProblemDetails (includes the error `code`)
- [x] Global `IExceptionHandler`
- [x] FluentValidation and a generic `ValidationFilter<T>` (field errors include error codes)
- [x] Unit tests for Result and error mapping

Done when: an invalid request returns a 400 ProblemDetails with field errors and codes.

### 0.6 Test harness
- [x] Domain tests: xUnit v3 and Shouldly
- [x] Integration fixture: WebApplicationFactory, Testcontainers Postgres, migrations, Respawn
- [x] First integration test: `/health` returns 200

Done when: `dotnet test` is green with Docker running.

### 0.7 Frontend skeleton (Persian, RTL)
- [x] Vite + React + TypeScript in `web/`, ESLint, Prettier, Vitest
- [x] `<html lang="fa" dir="rtl">`, self-hosted Vazirmatn font
- [x] Tailwind CSS and shadcn/ui, Radix `DirectionProvider` set to RTL
- [x] React Router and TanStack Query
- [x] Generated API types (openapi-typescript) and client (openapi-fetch); npm script to regenerate
- [x] Dev proxy `/api` → API
- [x] `lib/format.ts`: Persian digits, money, Jalali date display; `lib/normalize.ts`: Persian/Arabic character and digit normalization; unit tests for both
- [x] RTL app shell (header, right-side navigation) with a status page calling `/health`

Done when: `npm run dev` shows a Persian RTL page reporting the server health, and `npm test` passes.

### 0.8 CI and first decision record
- [x] GitHub Actions: backend restore, build, test; frontend lint, test, build
- [x] `docs/adr/0001-modular-monolith-clean-architecture.md`
- [x] README skeleton

Done when: CI passes on GitHub.

---

## Phase 1 — Identity, Access and Audit

### 1.1 Identity and Owner seeding
- [x] `User : IdentityUser<Guid>` with `IsActive`, `MustChangePassword`, `FullName`
- [x] Roles Owner and Staff
- [x] Idempotent Owner seeding from configuration
- [x] Tests: seeding twice creates one Owner

### 1.2 Login and access tokens
- [x] Login endpoint with lockout
- [x] JWT access token (15 minutes)
- [x] Rate limiting on login
- [x] Tests: wrong password, lockout, inactive user rejected

### 1.3 Refresh tokens and logout
- [x] RefreshToken entity (hash, family, expiry, revoked, replaced by)
- [x] Refresh endpoint with rotation and reuse detection
- [x] HttpOnly cookie
- [x] Logout revokes the token
- [x] Tests: rotation works, reused token revokes the family

### 1.4 Current user, policies, change password
- [x] `ICurrentUser`
- [x] Policies `OwnerOnly`, `StaffOrOwner`
- [x] Change password endpoint
- [x] Forced password change gate
- [x] Interceptor fills CreatedBy/UpdatedBy
- [x] Tests: user who must change password is blocked from other endpoints

### 1.5 Staff management API
- [x] Owner: create staff, deactivate (revokes tokens), reactivate, reset password
- [x] Tests: staff cannot create staff; deactivated staff cannot refresh

### 1.6 Audit log
- [x] AuditLog entity and table
- [x] Audit `SaveChangesInterceptor` with sensitive-field exclusions
- [x] Tests: update writes old and new values; password hash never appears

### 1.7 UI: login and staff
- [x] Login page
- [x] Access token in memory, silent refresh on 401, logout
- [x] Forced change-password screen
- [x] Route guards by role; navigation shows only allowed items
- [x] Error code → Persian message map (`lib/errors.ts`)
- [x] Owner: staff list, create, deactivate, reset password

Done when: you can log in as the seeded Owner in the Persian app, change the password, and create a staff account.

---

## Phase 2 — Members

### 2.1 Member creation and update
- [x] Member entity and configuration, including `NormalizedFullName` for search
- [x] Phone normalization service (libphonenumber, accepts Persian and Arabic digits)
- [x] Persian text normalizer (Arabic ي/ك → Persian ی/ک, spaces, zero-width non-joiner)
- [x] Unique phone index
- [x] Create and update endpoints with validation
- [x] Tests: the same phone in different formats (including Persian digits) is rejected as a duplicate

### 2.2 Member queries and lifecycle
- [x] Deactivate and reactivate
- [x] Get by id
- [x] Paged list
- [x] Search by partial name and by phone
- [x] Tests: searching "علي" finds "علی"; phone search normalizes input

### 2.3 UI: members
- [x] Home: search by phone or name
- [x] Member list with paging
- [x] Create and edit member form (Zod validation, Persian messages)
- [x] Member profile page (basic info; later phases add sections)

Done when: staff can find, create, and edit members in the app.

### 2.4 Member birth date (and the first Jalali date input)
Added 1405/06/31. Rules: BUSINESS_RULES.md §2 *Birth date*, §13. Depends on nothing; can be done first.
This task brings the app's **first Jalali date input and its first Jalali→Gregorian conversion** — today
`web/src/lib/format.ts` only converts one way, for display. Both `react-multi-date-picker` and
`date-fns-jalali` are already on the approved list in ARCHITECTURE.md but are not installed yet.
- [x] `Member.BirthDate` (`DateOnly?`), validated inside the entity against the gym's today: not in the future (`Members.BirthDateInFuture`), not over 120 years ago (`Members.BirthDateTooOld`). `Create`/`Update` take `today`; the handler passes `IGymCalendar.Today()`
- [x] Migration `AddMemberBirthDate`: `date NULL` by convention, plus a check constraint with a **fixed** lower bound (`birth_date IS NULL OR birth_date >= DATE '1900-01-01'`) — `CURRENT_DATE` is not immutable and Postgres refuses it in a CHECK
- [x] Create and update commands, validators, and `MemberResponse` (record, `Projection` and `From`; the new parameter goes before the defaulted `HasUnpaidSubscription`)
- [x] Jalali↔ISO conversion added to `web/src/lib/format.ts` (the file that owns date translation), with `date-fns-jalali`
- [x] Shared `JalaliDateField` in `web/src/components/FormField.tsx` using `react-multi-date-picker`: Persian calendar, RTL, clearable, holds an ISO value, accepts Persian and English digits
- [x] Member create and edit forms, and the birth date shown on the member profile. Not searchable, not in the list
- [x] `npm run gen:api` after the API is up
- [x] Tests: future date and the 120-year edge rejected; empty stays `null`; create and edit through the API with and without a date; a conversion test (۱۳۷۰/۰۵/۱۲ → `1991-08-03`)

Done when: staff can record a birth date with a Persian calendar, leave it empty, and see it on the profile.

---

## Phase 3 — Plans

**Superseded by 6.5.6** (the Owner, 1405/07/05): the gym no longer sells from a list of plans.
Everything below was built and then removed; it stays here as the record of what existed.

### 3.1 Plans API
- [x] Plan entity (duration, session count or unlimited, price, active)
- [x] Create, update, activate, deactivate (Owner only), list
- [x] Validation rules
- [x] Tests: staff cannot create plans; inactive plans cannot be sold

### 3.2 UI: plans
- [x] Owner plans screen: list, create, edit, activate/deactivate

---

## Phase 4 — Subscriptions and Payments

> Tasks 4.4-4.6 were finished on branch `task/4.4-payments` but that branch sat unmerged:
> `main` stopped at 4.3 (`ae09fec`) and the whole Phase 5 chain branched from the same
> commit, so the member profile had no subscription card and no payment history even
> though the code existed. Merged into the Phase 5 line in `51b93aa`. The migration chain
> forked after `AddSubscriptions` and reconverges in timestamp order; the integration
> tests apply every migration to a fresh Postgres, which is what proves the chain is sound.
> `main` itself is still at 4.3 and has yet to receive any of this.

### 4.1 Subscription domain model
- [x] Subscription entity with snapshot fields
- [x] `ConsumeSession`, `RestoreSession`, `Freeze`, `Unfreeze`, `Cancel`
- [x] Calculated status and remaining sessions
- [x] Extensive unit tests with FakeTimeProvider (dates, freeze, unlimited plans, status precedence)

### 4.2 Assign and renew
- [x] Assign endpoint (starts today or queued)
- [x] Renew endpoint
- [x] `xmin` concurrency token and session check constraint
- [x] Tests: renewal before expiry is queued; inactive plan or member rejected

### 4.3 Freeze, unfreeze, cancel endpoints
- [x] Owner-only endpoints
- [x] Unfreeze shifts queued subscriptions
- [x] Tests: max freeze days enforced; queued subscription shifted

### 4.4 Payments
- [x] Payment entity with the one-target check constraint
- [x] Register payment (partial allowed, overpayment rejected)
- [x] Calculated payment status
- [x] Tests: Unpaid → Partial → Paid

### 4.5 Refunds and member history
- [x] Refund and void (Owner only)
- [x] Member subscription history
- [x] Member payment history
- [x] Tests: refund cannot exceed net paid; status recalculates

### 4.6 UI: subscriptions and payments
- [x] Member profile: current subscription card (status, Jalali dates, sessions left, payment status)
- [x] Assign and renew subscription dialog
- [x] Register payment dialog
- [x] Subscription and payment history tabs
- [x] Owner: freeze, unfreeze, cancel, refund actions

Done when: staff can sell a subscription and take payment from the member profile.

### 4.7 Open accounts: member debt, and who may cancel or refund
Added 1405/06/31 after the developer reported the subscription row's buttons and then decided the
gym runs open accounts. Rules: BUSINESS_RULES.md §0, §4 *Cancel*, §5 *Member debt*, §7.
- [x] Member debt calculated from non-cancelled subscriptions (`Price − net paid` per item), with a per-item breakdown endpoint
- [x] Member profile: the total, opening into the item-by-item breakdown; debt shown in the members list
- [x] Check-in returns the outstanding total; the front desk shows it as a warning and still records the visit
- [x] Cancel refused unless `UsedSessions = 0` and the status is Upcoming/Active/Frozen (`Subscriptions.AlreadyUsed`)
- [x] Refund refused once a session has been used (`Payments.RefundAfterUse`)
- [x] Subscription history row shows only the actions that are possible: no buttons at all on a finished, settled subscription; "ثبت پرداخت" stays for as long as anything is owed, whatever the status
- [x] Tests: debt adds up across several subscriptions and ignores cancelled ones; cancel and refund refusals; a finished unpaid subscription still takes a payment

Done when: the front desk can see what a member owes, broken down by item, take money against any
of it, and the actions that are no longer allowed are gone from the screen rather than failing when
pressed.

### 4.8 One money field for the whole app
Added 1405/06/31. Rules: BUSINESS_RULES.md §13. Frontend only, no API change. Worth doing before 5.7,
whose cardio amount uses this field. `MoneyField` in `web/src/components/FormField.tsx` already groups
digits as you type; what is missing is the amount in words, an empty-allowed variant, and the two
forms that still do their own thing.
- [x] `amountInPersianWords` in `web/src/lib/format.ts`, hand-written (no package): «پانصد هزار تومان». Tests for zero, single digits, 1,000, 500,000, millions and the billion boundary
- [x] `MoneyField` shows the words under the input (wired into `aria-describedby`), and gains an optional (empty-allowed) mode that says «بدون مبلغ». It is controlled now, like `JalaliDateField`: a field that shows what the amount *means* has to know what the amount is
- [x] `PlanForm` moves from a plain `FormField` to `MoneyField`, so every typed amount behaves the same. The plan edit form now shows a stored `900000` as ۹۰۰٬۰۰۰ instead of a raw run of zeros
- [x] `normalizePrice` (plans) and `normalizeAmount` (payments) collapse into `normalizeMoney` in `web/src/lib/money.ts` — the deliberate duplication documented in `payments/schemas.ts` ends here, because the cardio field is the third caller. `priceProblem` and `amountProblem` stay apart: they answer to different error codes
- [x] Amounts stay strings end to end **on the way in and on screen**: `formatMoney` formats the decimal string without a `Number()` round trip, `subtractMoney` does "price − net paid" exactly in `bigint` hundredths, and `isPositiveMoney` replaces the `Number(debt) > 0` comparisons. The one gap left is not frontend-fixable: the API serializes `decimal` as a JSON number, so `JSON.parse` has already made it a double before any screen sees it — see docs/LEARNING.md 4.8
- [x] Tests: words under each money input, an empty optional amount submits as null, plan price still round-trips Persian digits and separators

Done when: every place an amount is typed looks and behaves the same, and the amount in words appears
under it. Done: 375 frontend tests pass (`npm test`), 49 of them new across `lib/money.test.ts`,
`lib/format.test.ts` and `components/FormField.test.tsx`.

---

## Phase 5 — Lockers and Attendance

### 5.1 Lockers API
- [x] Locker entity, Owner setup endpoints
- [x] Locker list with derived occupancy
- [x] Tests: cannot put an occupied locker out of service

### 5.2 Check-in
- [x] Attendance entity with both partial unique indexes
- [x] Transactional check-in use case
- [x] No-locker warning
- [x] Tests: expired, frozen, exhausted, inactive member, already inside

Superseded in 6.5.5: the desk chooses the locker instead of a random pick, the no-locker warning
becomes a reserve place, the 72 lockers are fixed and seeded instead of created, and check-in moves
from search and profile to the lockers screen.

### 5.3 Check-out, cancel, lists
- [x] Check-out
- [x] Cancel check-in within the window
- [x] "Currently inside" list with locker numbers
- [x] Attendance history by member and by date range
- [x] Tests: cancel restores the session; cancel after the window fails

### 5.4 Concurrency tests
- [x] Two parallel check-ins for the same member: one succeeds, one gets 409, one session consumed
- [x] Race for the last free locker: no locker assigned twice
- [x] Fix any issues found

### 5.5 Background jobs
- [x] Hangfire with PostgreSQL storage, dashboard restricted to Owner (Development-only for now — see docs/LEARNING.md 5.5)
- [x] Nightly auto-checkout job
- [x] Tests: job closes open attendances and frees lockers

### 5.6 UI: front desk
- [x] One-click check-in from search results and profile, showing the locker number and warnings
- [x] Check-out and cancel check-in
- [x] "Currently inside" board (auto-refresh)
- [x] Member attendance history tab (a stacked section, not a `<Tabs>` widget — see docs/LEARNING.md 5.6)
- [x] Owner lockers screen with live occupancy

Done when: the full front desk flow works in the app: search → check-in → locker shown → check-out.
Verified against the real API (dev server + Vite proxy, unmocked backend) and with 23 new Testing
Library tests that render the real components; not verified with an interactive browser click-through
in this session — see docs/LEARNING.md 5.6.

### 5.7 Cardio (هوازی) and gym service charges
Added 1405/06/31. Rules: BUSINESS_RULES.md §7 *Gym services*, §5, §12. Depends on 4.7 (a service
charge is the third thing a member can owe money for) and reads better after 4.8 (the amount uses the
shared money field). Built before 4.7 it still works, but the amount will not appear in any debt total.
4.7 and 4.8 are both done, so the optional «مبلغ هوازی» box is `<MoneyField />` and the amount it
submits goes through `normalizeMoney`.
- [x] `ServiceCharge` entity and `service_charges` table: `MemberId`, `AttendanceId`, `Kind` (enum, only `Cardio` today), `Amount` (`numeric(18,2)`, > 0), `ChargedOn` (`DateOnly`), `RecordedByUserId`, void fields (`VoidedAt`, `VoidReason`, `VoidedByUserId`), `xmin`
- [x] Partial unique index `(attendance_id, kind) WHERE voided_at IS NULL`: one live charge per visit per kind
- [x] Record and change the amount only while the visit is open and nothing has been paid against it; after check-out or the first payment, only void-with-a-reason. Staff or Owner
- [x] Cancelling a check-in voids that visit's charges with a reason
- [x] `Payment` gains `ServiceChargeId`; the one-target check constraint becomes "exactly one of subscription, cafe order, service charge" (migration on `payments`)
- [x] Member debt and its breakdown include non-voided service charges
- [x] UI: an optional «مبلغ هوازی» field on the open visit in the member profile and on the "currently inside" board; a هوازی column in the attendance history
- [x] Tests: charge refused on a closed or cancelled visit; second live charge for the same visit refused; cancel check-in voids it; an unpaid charge shows in the member's debt; a paid charge cannot be edited, only voided

Decided during the task (BUSINESS_RULES.md §5, §7): voiding a charge that has been paid **refunds**
the money in the same transaction, one refund per payment method in credit — the developer reviewed
and rejected a wallet, so the gym cannot hold money against a name. Voiding is **Staff or Owner**, a
documented exception to §1. There is no service-charge refund endpoint: a correction is a void plus a
fresh charge. "Revenue by source gains services" is left to Phase 9, which is where reports are built.

Done when: staff can put a treadmill amount on a member who is inside the gym, the member owes it
until it is paid, and a charge entered by mistake is voided rather than erased. Done: 772 backend
tests and 387 frontend tests pass.

---

## Phase 6 — First Deployment (MVP 1 live)

Shape and reasoning: `docs/adr/0003-deployment-topology.md`. One Docker Compose stack
(API, Postgres, Caddy) on one rented Iranian VPS, reachable from the internet over a real domain.
The binding constraint is RAM, not disk. The ADR was written against 2 cores / 2 GB / 50 GB; the
server actually rented (2026-09-24) is 2 cores, 4 GB and 60 GB, which changes only the memory
values in `.env`.

### 6.0 Deployment decisions and prerequisites

Written up step by step, with the reasoning, in `docs/SERVER-SETUP.md`.

- [x] `docs/adr/0003-deployment-topology.md`
- [x] Server provisioned: Ubuntu 26.04.1 LTS, 2 cores, 4 GB RAM, 60 GB disk, 2 GB swapfile
      (`vm.swappiness=10`)
- [x] Deploy user `gym` (sudo, in the `docker` group)
- [x] `/opt/gym` and `.env` (mode 600, owned by `gym`) with the 4 GB memory values
- [x] Docker Engine and the Compose v2 plugin from Docker's own repository
- [x] Both domains resolve to the server, CDN proxy off. It took two days and the fault was the
      same one twice: the nameservers recorded at the registry were not the ones actually
      serving the zone. `pasargadgymplus.com` came up on 2026-09-24 once its delegation was
      pointed at the pair that holds its zone. The `.ir` stayed `NXDOMAIN` for another day —
      IRNIC had `grass/tornado.parspack.net` on record, those servers did not answer for the
      domain, and a registry will not publish a delegation whose nameservers are lame. The
      provider's support moved it to `ocean/seedling.parspack.net` on 2026-09-25 and it
      resolved within the hour. Public resolvers are the only trustworthy check here: probing
      the nameserver IPs directly from a home connection returned contradictory answers twice
      and sent the diagnosis the wrong way both times.
      Two loose ends, neither urgent: the in-zone `NS` records still name `grass/tornado` while
      the registry delegates to `ocean/seedling`, and `www` has an A record that Caddy does not
      serve. Both are settled in task 6.5.0, along with `panel.`
- [x] SSH key-only login (root login off, `KbdInteractiveAuthentication` off too), `ufw`
      allowing 22/80/443 only, fail2ban reading the systemd journal
- [x] Outbound HTTPS left open: the Phase 10 SMS panel is called from this host
- [x] `timedatectl` reports a synchronised clock — JWT validation uses `ClockSkew = TimeSpan.Zero`,
      so clock drift rejects valid tokens. Host timezone set to `Asia/Tehran` so `backup.sh`
      filenames and logs agree with the gym's day
- [x] Inbound 80 confirmed reachable from outside (some providers block it until an identity
      check), so Let's Encrypt validation will work once DNS resolves

Done when: `ssh` with a key works, `ufw status` shows only 22/80/443, and the clock is synchronised.

All three verified on the server on 2026-09-24. The one item still open is DNS, which depends on
the provider serving the zones; it is not a blocker for anything except the certificate, and the
certificate is 6.4's first step.

### 6.1 Production image and compose
- [x] Multi-stage `src/Gym.Api/Dockerfile`: SDK build stage, `mcr.microsoft.com/dotnet/aspnet:10.0`
      runtime, `USER $APP_UID`
- [x] Frontend built in its own stage (`npm ci && npm run build`); Caddy serves the output
      (`web/Dockerfile`)
- [x] `Asia/Tehran` resolves inside the runtime image: `InvariantGlobalization=false` needs ICU and
      `Gym:TimeZone` needs tzdata. The existing startup validation of `Gym:TimeZone` is the check —
      a container missing either cannot start
- [x] `docker-compose.prod.yml`: `api`, `postgres`, `caddy`. Postgres publishes **no** host port.
      `restart: unless-stopped`, `mem_limit` per service, `logging: json-file` with
      `max-size: 10m` and `max-file: 3`
- [x] No Seq in production (ADR 0003): Serilog writes to the console and Docker rotates it
- [x] `Caddyfile` (`deploy/Caddyfile`): automatic HTTPS, serves the React build, proxies `/api` and
      `/health`, security headers. No `basic_auth` for `/hangfire`: the dashboard is
      Development-only (Program.cs), so nothing is proxied to it. An Owner-only dashboard is its
      own task, and 6.4's "job visible in Hangfire" is checked in the logs or the database instead
- [x] Postgres tuned for 2 GB: `shared_buffers=256MB`, `effective_cache_size=768MB`,
      `max_connections=50`. The sizes come from `.env`; `deploy/env.example` lists the 4 GB values
- [x] Hangfire `WorkerCount = 2`: the default 20 held 24 of those 50 connections while idle

Done when: the stack comes up on the server, the Persian app loads over HTTPS with a valid
certificate, and `/health` reports healthy.

Verified locally (2026-09-24) with `DOMAIN=localhost`: all three containers healthy, `/health` 200
through Caddy, deep links served by the SPA, `/assets/*` cached as immutable, login sets the Secure
refresh cookie, `/hangfire` and `/openapi` reach only the SPA, and the stack idles at about 225 MB.
Still to do on the real server: Let's Encrypt issuance (needs 80/443 inbound and Let's Encrypt
reachable from the data centre).

### 6.2 Release process
- [x] Images built on the development machine, not the server: `docker build`, `docker save`,
      `scp`, `docker load` (`deploy/release.sh`). Not a disk limit — 2 GB of RAM cannot run
      `dotnet publish` or `npm run build` beside a live Postgres
- [x] The previous image tag kept on the server, so a bad release rolls back with one command
      (`./server.sh rollback`; the newest three images are kept)
- [x] `dotnet ef migrations bundle --self-contained -r linux-x64`, copied and run before the new
      API container starts (migrations never run at application startup — see ARCHITECTURE.md).
      Runs as the `migrate` service of `docker-compose.prod.yml`
- [x] Secrets as environment variables from `/opt/gym/.env` (mode 600, **owned by the user you
      deploy as** — Compose reads it as that user and a release rewrites its `TAG` line).
      `server.sh` refuses a file others can read, or one it cannot read and write, and names the
      `chown` to run. Creating the file on the server is a 6.0 step
- [x] `AllowedHosts` set to the real domain instead of `*`
- [x] `UseForwardedHeaders` with Caddy as the known proxy — moved forward from task 11.2. Behind
      Caddy the login rate limit otherwise partitions on Caddy's own address and every user shares
      one bucket; on an internet-facing host that is a defect, not a future cleanup
      (`ForwardedHeadersConfiguration`, tested in `ForwardedHeadersTests`)
- [x] `deploy/` scripts so a release is one command from the development machine

Done when: a code change reaches the server, migrations included, by running one script.

Rehearsed locally (2026-09-24) with stand-ins for `ssh` and `scp`: release, second release,
rollback, and a rollback with nothing recorded, against a real Compose stack. Not yet proven
against the real server: the ssh/scp transfer and a `.env` with a real mode 600. That is 6.4's
first deploy, so the "Done when" line is confirmed there, not here.

### 6.3 Backups
- [x] Nightly `pg_dump -Fc` on the server into `/opt/gym/backups`, 120 daily copies kept
      (`deploy/backup.sh run`; each dump is checked with `pg_restore --list` before it is kept).
      Installing the cron line is a server step (docs/DEPLOYMENT.md, "Backup and restore")
- [x] The gym's computer **pulls** the newest dump on a schedule (Windows Task Scheduler, `scp`,
      a read-only SSH key) onto its own disk and onto an attached flash drive. Pull, not push:
      the gym machine is behind NAT and the server cannot reach it (`deploy/pull-backup.ps1`).
      Creating the `gymbackup` account and registering the task are one-time setup steps in the README
- [x] `/opt/gym/.env` copied once, separately, kept by the Owner — not on the shared flash drive
      with the daily dumps (written into the README; the copying itself happens at go-live, 6.4)
- [x] Restore rehearsed into a scratch database and written into the README. What the gym holds
      is a dump file, not a running second database, so the restore step is the part that has to
      be proven (`backup.sh restore-scratch` and `restore`)

Done when: a dump taken on the server restores into a scratch database and the app runs against it.

Rehearsed locally (2026-09-24) on a real Compose stack: three members created through the API,
a dump taken, the members destroyed, `restore --yes` run, and the three members, the changed
owner password and a healthy `/health` came back. `restore-scratch` loaded the same dump into a
separate database (3 members, 16 migrations). `pull-backup.ps1` ran on Windows PowerShell 5.1 with
stand-ins for `ssh`/`scp`. Still to prove on the real server: cron, the `gymbackup` account and
key, and the real ssh pull. Not rehearsed: restoring a dump older than the current migrations
(the script runs the bundle afterwards, but that path was not exercised).

### 6.4 Go live
- [x] Deploy, seed the Owner, change the password on first login
- [x] Persian smoke-test checklist: login → create member → sell subscription → take payment →
      check-in → locker shown → check-out → nightly job visible in Hangfire
- [x] `free -h` and `docker stats` after 24 hours — on 2 GB of RAM this is the number that matters
- [x] Deployment guide in the README
- [x] Reboot the server deliberately and watch the whole stack come back by itself. Only then
      decide whether to turn on `unattended-upgrades`' automatic reboot (04:00, gym closed)
- [ ] If `ghcr.io` turns out to be reachable from the server, move releases to a pull model in
      GitHub Actions. Not assumed: the save/load script is the baseline. Docker Hub *is*
      reachable from this data centre (checked 2026-09-24), so a registry pull is worth
      measuring against the ~1 GB `scp` — but only after go-live, and the save/load path stays

Done when: the front desk runs a real day on the deployed system.

Live since 2026-09-25 on `pasargadgymplus.com`, certificate issued by Let's Encrypt on the first
try. The Owner walked the Persian checklist on the deployed system and found nothing wrong. A
deliberate `sudo reboot` brought the whole stack back with no manual step — the browser shows
its own "site can't be reached" while the machine is down, which nothing on the machine can fix;
a friendly page during an API-only restart is a Phase 13 item (done as a message in 13.2g).

Memory after 15 hours of real use, on 4 GB: Caddy 60.7 MiB of its 128 MiB limit (47%, down from
47.4% at boot — the limit stays), API 318 MiB of 768 MiB, Postgres 112 MiB of 1.5 GiB, 3.0 GiB
still available and **swap untouched at 0 B**. No container was killed and restarted. The
`unattended-upgrades` automatic reboot is still off; there is no reason to hurry it.

The one item left open is the `ghcr.io` question, which is an optimisation and deliberately not
a condition of go-live.

#### Real data from 1405/07/10 (2026-10-02): the server is now highly sensitive
Member registration (عضوگیری) starts with release **`20261002-1941-3059c81`** (previous:
`20261001-0400-0dc7f27`). Before it, the trial data was backed up (moved to `backups/trial/` on the
server) and wiped once, with the SQL kept in the README ("The server holds real data"). The Owner
starts clean: only the Owner account, every locker in service, both prices empty, the eight seeded
expense categories, no cafe products. The Owner re-enters the prices and the staff accounts, and
the staff add the cafe products.

From this release on, every member, payment and visit on the server is the gym's real record:
- **Never** wipe the server, truncate a table, or restore a dump over it
- **Never** write a migration that refuses or drops existing rows; it carries them forward
- `./backup.sh run` before **every** release, and check that the gym PC's copy is recent
- Every server step is written out, explained and confirmed first; nothing is run "to try"
- `./server.sh rollback` swaps the code only, never the schema. A rollback to a release older than
  the newest migration runs old code against a newer database, so think before using it. The first
  real release already includes `MakeMemberBirthDateRequired`, which `20261001-0400-0dc7f27` predates

#### First release over real data: `20261004-0511-2793a16` (2026-10-04)
Previous: `20261002-1941-3059c81`. It carries 6.5.25 to 6.5.32 (the history page, guest visits and
the guest debt list, settlements kept together, cardio-only visits, the miscellaneous and
multi-item shop sales) and the birth-date dropdowns, with seven migrations: `GuestVisits`,
`AddHistoryIndexes`, `AddPaymentSettlementId`, `AddAttendanceCardioOnly`, `AddMiscellaneousSale`,
`AddSubscriptionCreatedAtIndex`, `AllowGuestServiceCharges`. Each one only adds or loosens: new
columns are nullable or defaulted, the new checks hold for every old row, and the settlement
backfill only fills the new column. Tests before release: 214 domain, 1300 integration and 791
frontend, zero warnings.

How it went, as the procedure for the next one:
- Server state checked first: right `TAG`, API and Postgres healthy, 50 GB free
- `./backup.sh run` → `gym-20261004-050157.dump` (131 KB). The gym PC was out of reach, so the
  dump was copied to the developer's machine (`D:\GymBackups`, outside the repository) with `scp`
  and both copies' `sha256sum` compared equal. The gym PC's own pull still has to run.
- Row counts before the release: members 13, subscriptions 14, attendances 12, payments 13,
  service_charges 0, cafe_orders 0, expenses 0, products 28
- `deploy/release.sh gym@94.184.45.96` from Git Bash, with the key loaded once into `ssh-agent`

**Rollback warning:** a rollback to `3059c81` is safe only until the first guest visit or
miscellaneous sale is written. Old code cannot read an attendance or service charge without a
member, so after that the way out is a fix forward, not `./server.sh rollback`.

#### Release `20261010-2323-3428fa7` (1405/07/18, 2026-10-10, late at night)
Previous: `20261006-0505-73e6c33`. It carries 6.5.34 to 6.5.36, Phase 10's code (10.1 to 10.5, the
provider still `Fake`, so nothing can be sent), 11.1, 11.2 and 11.3, with seven migrations:
`AddNotifications`, `AddSmsSettings`, `MemberLastVisitIndex`, `CardioOnlyWithoutPlan`,
`SendSmsAsText`, `AddSmsDeliveryCancelled`, `AddPaymentsCafeOrderForeignKey`. Released while the
SMS line waits for Kavenegar's registration, so seven migrations do not pile up for another week;
switching SMS on later is an `.env` change, not a release (10.6).
- Tests before it: 704 domain, 1480 integration, 1017 frontend, `npm run e2e` green; zero warnings
- Server checked first: `TAG` `73e6c33`, API and Postgres healthy, 50 GB free, 2.8 GiB available
- Read-only checks: no payment pointing to a missing cafe order (the new foreign key's condition),
  last migration `AddPayables`. Rows: members 78, subscriptions 78, attendances 176, payments 108,
  service_charges 9, cafe_orders 26, expenses 0, products 28, audit_logs 2590
- `./backup.sh run` → `gym-20261010-232136.dump` (335 KB), copied to `D:\GymBackups` with `scp`,
  both `sha256sum` equal
- After it: the panel and `/health` answer 200, the CSP, Permissions-Policy and
  Cross-Origin-Opener-Policy headers are served, no error in the API log, the seven migrations
  listed, every row count unchanged (audit_logs 2596: sign-ins), every SMS switch off

**Rollback warning:** `./server.sh rollback` to `73e6c33` would run old code against the new schema.
The way out of a problem in this release is a fix forward.

#### Menu marks for that release (asked by the developer the same night)
- [x] A menu item carries its own mark (`badge` with its text and an optional last day, replacing
      `newUntil`): «اعضا» «به‌روز شد» and «گزارش تغییرات» «جدید» through 1405/07/25 (2026-10-17);
      «پیامک‌ها» and «تنظیمات پیامک» «آزمایشی» with no date, until SMS goes live (10.6). The
      developer asked for «جدید آزمایشی»; measured in the real menu, «تنظیمات پیامک» then broke onto
      two lines, so the developer chose «آزمایشی». The expired marks on the dashboard and «چک و قسط»
      removed
- [x] Tests: the marks on 25 Mehr, only the SMS marks from 26 Mehr, Staff sees «به‌روز شد» and no
      Owner mark. 1018 frontend tests green, lint, `format:check` and production build pass
- [x] Released in `20261010-2339-7ebfb0d` (previous `20261010-2323-3428fa7`), the same night.
      `./backup.sh run` first → `gym-20261010-233932.dump`, copied to `D:\GymBackups`, both
      `sha256sum` equal. No migration. After it: the panel and `/health` answer 200, the live bundle
      carries the three marks and the 1405/07/25 date, no error in the API log, row counts unchanged
      but one new payment recorded between the two releases, the SMS switch off. A rollback to
      `3428fa7` is safe: the schema did not change between them

### 6.5.0 Panel subdomain and a public placeholder

Decided 2026-09-25, and it has to land **before** the canonical domain moves to the `.ir`. Today
the bare domain answers with the staff login form, which is the wrong front door for a gym and
gets indexed by search engines. The panel belongs on its own host:

```
pasargadgymplus.ir         the gym's public face (a placeholder page until there is a real site)
panel.pasargadgymplus.ir   this application
```

A subdomain rather than a path, for four reasons: the refresh cookie stays off the public host;
Caddy can give the panel its own rate limits or an IP allowlist without touching the public
site; the public site can be static files that keep working while the API is down; and the
panel gets `X-Robots-Tag: noindex` on its own. This is separation, not security — the real
protections are the login rate limit, lockout, fail2ban and the firewall, all already in place.

Timing is the whole point: switching the canonical domain signs every user out and makes staff
learn a new address, so the move to the `.ir` and the move to `panel.` happen in the same
change. One disruption, not two.

- [x] A record for `panel.` alongside the apex, same server, proxy off (done 2026-09-25, TTL 300)
- [x] A second Caddy site for the apex serving a static placeholder (`web/public-site`, copied
      into the image at `/srv-public`); the panel site keeps everything it has now plus
      `X-Robots-Tag: noindex`. A third block redirects `www.` as well — it has an A record
- [x] The `.com` redirects to the **public page**, not to the panel. Decided while building it,
      against what this task first said: whoever types the gym's second domain is a visitor, not
      a member of staff, and sending the public to a staff login form is the thing this task
      exists to stop. The cost is that staff who type the old address by habit reach the public
      page, which is why they are told the new one first
- [x] Smoke-tested locally on the real production stack with `DOMAIN=localhost`: the panel serves
      the app with `noindex` and `/health` through to the API, the public page serves its file and
      font and returns 404 for `/health`, and both `www.` and the second domain return 301 to the
      public page with the path kept
- [x] `DOMAIN=panel.pasargadgymplus.ir`, `PUBLIC_DOMAIN=pasargadgymplus.ir` and
      `REDIRECT_DOMAIN=pasargadgymplus.com` in `/opt/gym/.env`, then `up -d`. Released the image
      first, on its own: with the old `.env` it changed nothing anybody could see, so a broken
      build would have shown up before the disruptive step rather than during it
- [x] The staff address is `https://panel.pasargadgymplus.ir`. The system is still in trial use,
      so the Owner chose not to wait for a quiet hour — being signed out costs a login

Done when: the gym's domain serves the gym, the application answers on its own host, and both are
on real certificates.

Switched on 2026-09-25 and verified from outside against the live server: the panel serves the
app (200, `<title>مدیریت باشگاه</title>`) with `X-Robots-Tag: noindex, nofollow`, the apex serves
the placeholder (200), `www.` and the `.com` both 301 to the apex, and all four names present a
valid Let's Encrypt chain. `/health` answers 200 on the panel and **404 on the public domain** —
the public page really is served from static files with no path to the API, which is the property
that keeps the gym's website up while the application is not.

`panel.pasargadgymplus.com` deliberately does not exist (NXDOMAIN). A second name for the panel
would need its own certificate and Caddy site for no gain, and would reintroduce exactly the
problem this task removed: a staff member who typed it would get a separate session and be signed
out of the other one.

---

## Phase 6.5 — Front desk follow-ups (found during the first real use, 2026-09-25)

These came out of the Owner using the deployed system for the first time. They are features,
not polish: the front desk meets all of them every day. Numbered 6.5 rather than folded into
Phase 7 because they should land before the cafe adds more to the same screens.

### 6.5.1 Lockers for the front desk
Rule change, decided by the Owner on 2026-09-25: a staff member could not open the lockers
screen at all, because `LockersEndpoints` puts the whole group behind `Policies.OwnerOnly`. But
the person who sees a broken locker is the one at the desk, not the Owner.

- [x] BUSINESS_RULES.md §0: split the "Plans, lockers setup, staff accounts" row. Creating a
      locker stays Owner-only; listing lockers and taking one out of / back into service become
      Staff too. Plans and staff accounts are unchanged
- [x] Split the endpoint group: `GET /` and `GET /{id}` and the two service endpoints allow
      Staff, `POST /` stays `OwnerOnly`. One explicit policy per endpoint, never a group default
      that quietly widens later
- [x] A column on the lockers screen naming the member who currently holds each locker, so
      "whose is locker 1?" is answered without opening attendance. Occupancy is derived from the
      open attendance and never stored (BUSINESS_RULES.md §6), so the member's name comes from
      the same join
- [x] The create button is hidden for Staff. The API enforces it too — the hidden button is
      about not offering what would fail, not about security
- [x] Tests: Staff can list and take out of service; Staff creating a locker is 403; the holder
      column is empty for a free locker and names the member for an occupied one

### 6.5.2 The "currently inside" board: one row, one line
Two problems on one screen. `ServiceChargeBox` is a 147-line component rendered inside a table
cell, and its amount / payment / void forms expand **in place**, so a row can triple in height.
The cafe will want the same slot, and a column per service does not scale.

- [x] A row is always one line. The هوازی cell shows a summary only (amount plus payment badge);
      every form moves into a side panel or dialog opened from that row
- [x] Session progress per row: used / total with a bar, in the shape of the reference design.
      An unlimited subscription shows "نامحدود" and no bar — a bar needs a denominator
- [x] Expiry date per row, so the desk sees an expiring subscription at check-in rather than
      after it lapses. **No status badge**, decided while building it: check-in refuses a
      subscription that is not usable today, so the badge would read "فعال" on every row of this
      board. What the desk cannot otherwise see is how close the subscription is to running out,
      so the row is marked instead — 3 or fewer sessions left, or 5 days to expiry
      (BUSINESS_RULES.md §7, thresholds chosen by the Owner). Status belongs on the members list,
      where expired and unsubscribed members appear together
- [x] `CurrentlyInsideResponse` carries none of this yet (member, locker, time, charges only):
      extend the projection rather than firing a query per row
- [x] Built the bar as a shared component (`components/SessionsBar.tsx`) for Phase 9 to reuse.
      The status badge already existed (`SubscriptionStatusBadge`) and was not duplicated
- [x] While here: the "عضو جدید" button on the member search screen has no colour, unlike the
      one on the members list. One primary-button component, used by both

Done when: a staff member can manage lockers without the Owner, and a row on the board never
grows taller than one line.

### 6.5.3 Single-session entry (تک‌جلسه‌ای): the rules and the API
Asked for by the Owner on 2026-09-25: someone walks in with no subscription and wants to pay for one
visit. Check-in refuses them today, because it requires an `Active` subscription. Decided with the
Owner to model a single visit as an **ordinary subscription** sold from one dedicated plan
(BUSINESS_RULES.md §3, §4). That keeps the attendance table, lockers, هوازی, debt, payments and
refunds working untouched — but it means the subscription must be made invisible to the five rules
that order a member's calendar, or selling a single visit will silently rewrite what the member
already bought.

- [x] BUSINESS_RULES.md §0, §3, §4, §7 and §12 written up before any code (planning session,
      2026-09-25)
- [x] `Plan.Kind` (`Membership` / `SingleSession`); validation forcing `DurationDays = 1` and
      `SessionCount = 1` for the single-session kind; partial unique index so a second
      single-session plan cannot exist
- [x] `Subscription.IsSingleSession`, snapshotted at sale. Migration: the column defaulting to
      `false` for existing rows, plus a check constraint tying the flag to `duration_days = 1` and
      `total_sessions = 1`
- [x] Migration: recreate the `SubscriptionConstraints.NoOverlap` exclusion constraint with
      `AND NOT is_single_session` in its `WHERE`. Hand-written SQL, like the original in
      `AddSubscriptions`
- [x] `SubscriptionSchedule.NextStartDate`: a single-session sale starts today and reads nothing.
      And the `EndDate >= today` query in `SubscriptionSeller` skips single-session rows, so a
      membership sold to someone who dropped in today still starts today instead of tomorrow
- [x] `SubscriptionSchedule.InEffectToday` and `Subscription.CloseExhaustedEarly`: membership rows
      only. A single-session sale closes nothing early and pulls no queued subscription forward
- [x] Freeze refuses a single-session subscription; unfreeze shifts queued memberships only
- [x] Renew reads the latest membership subscription and ignores single-session rows
- [x] Tests (domain): selling a single visit to a member with an `Exhausted` membership leaves that
      membership's `EndDate` alone; with a renewal queued, the renewal does not move; the start date
      is today whatever the calendar holds; freeze and renew are refused
- [x] Tests (integration): two single-session sales on the same day both succeed, and the member
      checks in twice with a check-out between; a single visit sold alongside a frozen membership is
      accepted; two overlapping **memberships** are still refused by the constraint; a second
      single-session plan is refused

Done when: a member with no subscription — or with a frozen, expired or exhausted one — can be sold a
single visit and checked in, and nothing about their own subscription changes. Closed 2026-09-26
with the whole suite green and zero warnings. Two things were decided while building and need
review: among active subscriptions a single visit is consumed before a membership (it is worth
nothing tomorrow, the membership's sessions keep), and both new column defaults were kept rather
than dropped, because every hand-written INSERT that predates them would otherwise fail.

6.5.4 was being built in the same working tree at the same time and took three things the entry
screen needed from this task's surface: `IsSingleSession` on `CurrentlyInsideResponse`, the `Kind`
filter on `GET /api/plans`, and the `npm run gen:api` regeneration. They belong to 6.5.4's list,
noted here so the split is not mistaken for something 6.5.3 forgot.

Follow-up, 2026-09-26: §3 says the Owner creates the single-session plan "from the plans screen",
and the entry screen tells the desk exactly that when it is missing — but the plan form had no
way to choose the kind, so the Owner could not create it at all. The create form now has a
"پلن تک‌جلسه‌ای (ورود آزاد)" box that locks the duration and sessions at 1 and sends
`kind: "SingleSession"`; it is switched off, with the reason, once that plan exists. The edit form
shows the kind but cannot change it, and the plan list marks the plan with a badge.

### 6.5.4 UI: the entry screen
The member search screen (`HomePage`) is already the desk's entry point and already has a check-in
button per row, but it dead-ends as soon as the person has no usable subscription. This finishes that
screen rather than adding a second place that searches members, which would leave staff choosing
which one to open.

- [x] One search box, as now, and one primary action per row: "ورود", exactly as before. **The
      state is not worked out in the browser** — the screen asks the API to check the person in and
      reacts to its answer. Deriving "can this person come in today" in React would be a second
      copy of BUSINESS_RULES.md §4 and §7 living where nobody maintains it, and it is the copy that
      would be wrong. Changed from the plan while building; the guarantee it was after is stronger
      this way, because the single-visit offer cannot appear for someone the API just let in
- [x] Found, nothing usable: the refusal opens a panel with the reason, "ورود تک‌جلسه‌ای" and its
      price as the primary action, and "فروش اشتراک" beside it
- [x] Not found: register the member on the same screen (name, phone, birth date, notes — the whole
      `MemberForm`), and the new member goes straight into check-in, whose refusal opens the same
      panel
- [x] The board shows "تک‌جلسه‌ای" instead of the session bar, and no "needs attention" mark
      (BUSINESS_RULES.md §7). `CurrentlyInsideResponse` carries `IsSingleSession` for it
- [x] When the single-session plan has not been created yet, or is inactive, the panel says which
      in Persian and offers no button. `GET /api/plans?kind=SingleSession` finds that one plan —
      there is exactly one and it can sit on any page, so paging was not a way to find it
- [x] `npm run gen:api`, which 6.5.3 deliberately left to this task, plus the two frontend fixtures
      that then needed `kind` and `isSingleSession`
- [x] Tests: all four cases reach check-in; a successful check-in never offers a single visit; an
      exhausted pack does; a refusal selling a visit would not fix (already inside) stays an
      ordinary error

Done when: a walk-in visitor is inside with a locker, paid for, without the desk opening a second
screen. Closed 2026-09-26: 922 backend tests and 403 frontend tests green, zero warnings. One
thing decided while building and needing review: the sale and the check-in are two requests, not
one transaction — if the sale lands and the check-in fails, the member has a paid visit for today
and the ordinary "ورود" button finishes the job, which is visible and recoverable.

### 6.5.5 The locker map: the desk chooses the locker
Rule change, decided by the Owner on 1405/07/05 (2026-09-27), with photos of the real lockers.
Until now check-in took a random free locker, the Owner created lockers one by one, and the
lockers screen was a paged table. Now the gym's 72 lockers are fixed, drawn exactly as they stand
(1–30 outside the changing room; 31–66 on the inside wall and 67–72 in a separate cabinet), and
the desk gives a member the locker it chooses, by clicking it, the way a cinema seat is booked.
Check-in happens **only** there. BUSINESS_RULES.md §1, §6 and §7 have the rules.

One task, not an API task followed by a UI task: check-in now needs a locker in its request and
the create-locker endpoint disappears, so an API change on its own would leave the running web
app broken.

- [x] BUSINESS_RULES.md §1, §6, §7 written up before any code (planning session, 2026-09-27)
- [x] **Fixed lockers.** `LockerSeed` (72 rows with fixed ids, 1–72) applied with `HasData`, like
      `ExpenseCategorySeed`; `Locker.Count = 72` in Domain; `ck_lockers_number_range` (1–72).
      The integration `DatabaseFixture` puts the lockers back after every Respawn reset, as it
      does for the expense categories. The server's test data is wiped before release (the
      Owner's call), so no existing rows need reconciling
- [x] **No creating lockers.** Remove `Application/Lockers/CreateLocker/*`, `POST /api/lockers`,
      `Locker.Create` / `CheckNumber`, the create-only errors (`Lockers.NumberInvalid`,
      `Lockers.NumberAlreadyExists`) and their Persian messages, and the DI registrations
- [x] **Check-in takes the chosen place.** A body `CheckInCommand(Guid? LockerId)` on
      `POST /api/members/{memberId}/attendance/check-in`; `null` asks for a reserve place.
      `CheckInHandler` drops `EF.Functions.Random()` and checks `Lockers.NotFound`,
      `Lockers.OutOfService`, `Attendance.LockerTaken`; with no locker, `Attendance.LockersStillFree`
      or the lowest free reserve place, else `Attendance.ReserveFull`. A unique violation on
      `OneOpenPerLocker` maps to `Attendance.LockerTaken` instead of the generic
      `ChangedConcurrently`
- [x] **Reserve places in the database.** `Attendance.ReserveSlot` (`smallint`, nullable), check
      constraint 1–15, partial unique index where `checked_out_at IS NULL`, and a check that an
      open visit has exactly one of `locker_id` / `reserve_slot`. `Attendance.CheckIn` takes one
      or the other
- [x] **Move to another locker.** `Attendance.MoveToLocker(lockerId)` (`NotOpen`, `SameLocker`;
      clears the reserve place) and `POST /api/attendance/{id}/move-locker` with a handler in
      `Application/Attendances/MoveLocker/` that checks the target like check-in does
- [x] Every new error code in `web/src/lib/errors.ts` (`ErrorCatalogTests` checks it), then
      `npm run gen:api`
- [x] **The map layout** (`features/lockers/layout.ts`): zones → groups (wall, free-standing
      cabinet) → cabinets → columns of three, top to bottom. Drawn `dir="ltr"` like the wall. A
      test that every number 1–72 appears exactly once
- [x] **`LockerMap`**, reusable: each locker a door-shaped button, green free, red occupied (the
      holder's name as its tooltip), grey hatched out of service; a legend with counts; a "pick"
      mode that enables free lockers only, for moving
- [x] **`LockersPage` rewritten.** All lockers (`PageSize=100`) and the currently-inside list
      (`PageSize=100`), both refreshing every 15 s, joined by locker number. At most 72 + 15 = 87
      visits are open at once, so one page always holds them all. The create form, `LockersTable`,
      `Pager` and `useCreateLocker` go
- [x] **Free locker → `LockerCheckInDialog`.** Search by name or mobile (`useMemberList`,
      debounced like `HomePage`); a member already inside is marked "داخل باشگاه — کمد n" and
      choosing them shows an error; confirm → check-in with `lockerId` → the locker large plus
      `VisitSummary`; no usable subscription → `SingleVisitOffer`, with `useSellSingleVisit`
      taking the `lockerId`; not found → register with `MemberForm` and carry on; and "خارج از
      سرویس" for the locker itself
- [x] **Occupied locker → `LockerVisitDialog`.** Member linked to the profile, time in,
      `SessionsBar`, `VisitSummary` (debt item by item), `ServiceChargeBox` (هوازی),
      `VisitCafeBox` (cafe), check-out and cancel through the existing `CheckInOutDialog`, and
      "جابه‌جایی کمد" through `LockerMap` in pick mode. Out-of-service locker → bring back into
      service. No location text in any box
- [x] **Reserve places**: one small control ("ورود بدون کمد n از ۱۵") opening 15 boxes. A used box
      shows the member's name and opens `LockerVisitDialog`; an empty one opens check-in only when
      every locker is full, and otherwise says why not
- [x] **Check-in leaves the other screens.** `CheckInOutDialog` loses its `checkIn` kind (that
      logic moves to `LockerCheckInDialog`); `HomePage` / `MembersTable` and `MemberProfilePage`
      lose the check-in button but keep the locker and check-out for someone inside; "ثبت این شخص"
      on the search screen registers and opens the profile. The "currently inside" board shows
      "رزرو" for a reserve place
- [x] Tests (domain): `MoveToLocker` on a closed visit, to the same locker, from a reserve place;
      `CheckIn` with a locker or a reserve place
- [x] Tests (integration): exactly 72 lockers 1–72 after migrating; the create endpoint is gone;
      check-in gets the chosen locker; occupied → `LockerTaken`; out of service →
      `OutOfService`; reserve while a locker is free → `LockersStillFree`; all full → reserve
      works and the sixteenth gets `ReserveFull`; two check-ins racing for one locker → one wins,
      one `LockerTaken`; move (ok, target taken, closed visit, reserve → locker); every new
      constraint refused by raw SQL. Rewrite the old tests that created lockers or expected a
      random pick or a no-locker warning (5.1, 5.2, 5.4, 6.5.1)
- [x] **The map is the first screen** (the Owner, 1405/07/05): the first item in the menu, named
      "ورود با کمد", and the page every user lands on after logging in. The member search screen
      that held "ورود به باشگاه" no longer checks anyone in, so it is renamed "جستجوی عضو" and moves
      down the menu. Links and redirects that assumed search was home (`paths.home`, the
      catch-all redirect, the post-login redirect) follow
- [x] **Staff use the whole map** (BUSINESS_RULES.md §6): the screen stays in every user's menu,
      and each new endpoint (check-in with a locker, move-locker) names a policy that allows Staff
      explicitly, never a group default (the lesson of 6.5.1)
- [x] Tests (integration, roles): a Staff user checks in with a chosen locker, takes a reserve
      place, moves a visit, and takes a locker out of service and back; none of it is 403
- [x] Tests (frontend): the layout; the map draws two zones and 72 doors with the right colours
      and labels; signed in as Staff, every action on the map is offered; a free locker opens the search; an inside member is marked and refused; check-in
      sends `lockerId`; the occupied box shows هوازی, cafe, check-out, cancel and move; the reserve
      places are tucked away and locked while a locker is free; `HomePage`, `MemberProfilePage`
      and `CurrentlyInsidePage` tests updated
- Mobile is out of scope on purpose: how the map opens on a phone is decided with 13.1

Done when: at the desk, clicking locker 12, finding the member and confirming checks them in with
locker 12; هوازی and a cafe item are added from the same locker; the visit moves to locker 40; and
check-out with the key ticked turns 40 green again — all from the lockers screen, with no locker
ever chosen at random.

Built (2026-09-27). Decided with the developer while building: responses say `usesReservePlace`
outright instead of the screen reading it off a missing locker (old closed visits have neither);
`attendances` got an `xmin` token, so a move racing a check-out is refused rather than moving a
closed visit (check-out, cancel and move answer `Attendance.ChangedConcurrently`); the map is `/`,
the member search moved to `/search`, and `/lockers` is gone (an old link lands on the map). The
"done when" scenario runs as Staff in `LockerMapStaffTests`. Done: 405 domain, 809 integration and
575 frontend tests pass.

### 6.5.6 Custom plans and two fixed prices (پلن شخصی و قیمت‌های ثابت)
Rule change, decided by the Owner on 1405/07/05 (2026-09-27). The gym stops selling from a list of
plans. Each member's plan is built at the desk — any number of days (1–365) and at least 5
sessions, no upper limit, the two unrelated — and every session costs the same, so a plan's price
is `sessions × SessionPrice`. A single visit (walk-in or guest) costs `SingleVisitPrice`. Both
prices are set by the Owner on a settings screen, so they follow inflation without a deployment and
the desk never types a price. BUSINESS_RULES.md §0, §1, §3 and §4 have the rules; this replaces
Phase 3 and the single-session plan of 6.5.3.

One task, not API then UI: selling a subscription changes its request body, so an API change alone
would break the running web app.

- [x] BUSINESS_RULES.md §0, §1, §3, §4 rewritten before any code (planning session, 2026-09-27).
      Proposed by Claude and approved with the plan: both prices start unset and selling is
      refused until the Owner sets them; renew sells the same days and sessions at today's price;
      Staff read the prices, only the Owner changes them; a plan reads as its numbers
- [x] **Domain.** `Plans/` deleted. `Pricing/PriceList` (one row, `TheId`, both prices nullable,
      `Update`, `CheckPrice`). `Subscription` loses `PlanId`; `TotalSessions` is required (no
      unlimited); `CreateMembership(days, sessions, sessionPrice, start)` and
      `CreateSingleVisit(price, today)` replace `Create(plan)`. `SubscriptionSchedule.StartDateFor`
      is gone: a single visit takes today and never sees the calendar
- [x] **Application.** `Plans/` and `PlanNames` deleted. `Pricing/GetPrices`,
      `Pricing/UpdatePrices` (version check + `xmin`). `AssignSubscriptionCommand(DurationDays,
      SessionCount)`; `Subscriptions/SellSingleVisit`; `SubscriptionSeller.SellMembershipAsync` /
      `SellSingleVisitAsync` share the lock and the save. Responses carry the numbers
      (`PlanSummary` on debt items and payment history) instead of a plan name
- [x] **Database.** Migration `CustomPlansAndPriceList`: drops `plans` and `subscriptions.plan_id`;
      `total_sessions` NOT NULL; `ck_subscriptions_total_sessions_range` becomes
      `is_single_session OR total_sessions >= 5`; `price_lists` with one seeded row, a check that
      its id is the fixed one, and non-negative prices. The integration fixture restores the row
      after each reset
- [x] **API.** `PlansEndpoints` deleted. `GET /api/pricing` (Staff and Owner), `PUT /api/pricing`
      (Owner); `POST /api/members/{id}/subscriptions/single-visit`. Each names its policy
- [x] **Web.** `features/plans` deleted with its route and menu item. «تنظیمات» (Owner only): two
      `MoneyField`s. The sale form takes days and sessions and shows `n جلسه × price = total` before
      confirming; the single-visit offer reads its price from the settings and posts to the new
      endpoint. `planLabel()` names a subscription «۳۰ روز · ۱۲ جلسه» or «تک‌جلسه‌ای» everywhere.
      The unlimited-session branches are gone. `npm run gen:api`
- [x] Tests (domain): price = sessions × rate, days do not change it, 4 sessions refused, 1,000
      allowed, days 0/366 refused, prices unset refused, overflow refused; single visit;
      `PriceList` rules
- [x] Tests (integration): pricing endpoints (Staff reads, Staff PUT 403, audit, stale version,
      field codes, seeded row, second row refused); sale at the current rate, price change leaves a
      past sale alone, renew at today's price, single visit sold at its price / refused while unset;
      every constraint by raw SQL. The ~25 files that inserted a `Plan` use `TestPlans` instead
- [x] Tests (frontend): settings page (Staff refused, save sends both prices and the version,
      stale version, empty price), sale form (digits, preview, fewer than 5, price unset), the
      single-visit offer, `planLabel`

**Release step:** the server's test data must be wiped before this migration runs — it refuses
subscriptions with fewer than 5 sessions or none (the Owner's call, as in 6.5.5). After release the
Owner opens «تنظیمات» and sets both prices; until then the desk can sell nothing.

Done when: the Owner sets 75,000 a session and 150,000 a visit; the desk sells «۴۵ روز · ۱۲ جلسه»
for 900,000 without typing a price; the Owner raises the session price and that sale still costs
900,000; a walk-in is let in from the locker map for 150,000.

Built (2026-09-28). Found while building: the settings form is keyed by `version`, so its "saved"
message lived one level up or it vanished with the rebuild. Done: 389 domain, 785 integration and
532 frontend tests pass, zero warnings.

### 6.5.7 Sell at the locker: the sale and the check-in in one step
Asked by the Owner, 1405/07/06 (2026-09-28). A member with no usable subscription had to be sold a
plan on their profile and then brought back to the map to choose the locker a second time. Now the
check-in box sells the plan (or the single visit) right under the refusal, and the same press checks
them in with the locker already clicked. The Owner's rule: a subscription sold at the locker always
comes with the locker — one person does these steps one after another, so a sale without the locker
is never what they meant. BUSINESS_RULES.md §7 *Check-in* and *Confirming at the front desk*.

- [x] BUSINESS_RULES.md §7 written first: the sale is part of the check-in's transaction; the plan
      form is offered only when a new plan would start today; a person registered in the box goes
      straight to the sale; payment is left to the visit's box
- [x] **Application.** `CheckInCommand` takes an optional `Sale` (`SingleVisit`, or `Membership`
      with days and sessions) and `CheckInValidator` checks it, reporting `durationDays` and
      `sessionCount` under the same codes as the profile's sale. `SubscriptionSeller` gains
      `AddMembershipAsync` / `AddSingleVisitAsync`, the same sale inside a transaction the caller
      holds; `CheckInHandler` sells, saves inside its transaction, then checks in, so a refused
      check-in (locker taken, plan not starting today) rolls the sale back. New code
      `Attendance.SaleInvalid`
- [x] **API.** The check-in endpoint validates its body. Found on the way: `ValidationFilter` threw
      (500) when the body was missing, because minimal APIs run filters even after binding failed;
      it now leaves the framework's 400
- [x] **Web.** `PlanForm` (days, sessions, price preview) shared by the profile's sale and the
      check-in box. `SaleAtCheckInOffer` (was `SingleVisitOffer`): single visit, and a plan form
      that opens in place when `canSellPlanForToday`; otherwise the profile link as before. Both
      sales go through `useCheckIn({ sale })`; the two-request `useSellSingleVisit` is gone. A
      person registered in the box goes straight to the offer. `npm run gen:api`
- [x] Tests (integration): plan sold and checked in with the chosen locker, starting today; after
      an expired plan; locker taken → 409 and nothing sold; behind a frozen plan → refused and
      nothing sold; exhausted on its first day → `NextStartsTomorrow` and nothing sold; price unset;
      field codes; inactive member; single visit sold and checked in, locker taken, numbers with a
      single visit, member already inside; cancel check-in keeps the plan; the filter's empty body
- [x] Tests (frontend): single visit in one request with the sale; plan sold in place with the
      price shown and the same locker; a refused sale shown in the form; a frozen plan leaves plans
      to the profile; a registered person goes straight to the sale

The standalone `POST /api/members/{id}/subscriptions/single-visit` stays (its tests pin the
single-session rules), but the web app no longer calls it.

Done when: a walk-in with no plan is sold «۳۰ روز · ۱۲ جلسه» from the locker they clicked and is
inside without the desk going back to the map; payment is collected later from that locker's box.

### 6.5.8 Cancel check-in: ask before cancelling هوازی and cafe
Asked by the Owner, 1405/07/06. Before this, cancel check-in always voided the visit's هوازی and
never touched its cafe orders (BUSINESS_RULES.md §7 *Gym services*, §8). Now the desk decides, one
purchase at a time. BUSINESS_RULES.md §7 *Cancel check-in*.
- [x] Nothing bought during the visit: one question, as before, then it is cancelled
- [x] هوازی or cafe on the visit: the box lists the هوازی and **each cafe order with its own
      tick** (the developer's answer to the open question: one per purchase, not one for both),
      with its amount and what was paid, all unticked. Unticked stays on the member's account.
      With anything ticked, a second question names what goes and tells the desk, briefly: hand
      back what you collected for it; nothing collected, nothing to do (plus the recorded figure
      when there is one). "بازگشت" returns to the ticks
- [x] **API.** `CancelCheckInCommand(bool? VoidCardio, Guid[]? CafeOrderIds)`, both required
      (`Attendance.CancelChoiceRequired`, 400); an order that is not a standing order of the visit
      refuses the whole cancellation (`Attendance.CafeOrderNotOnVisit`, 422). The handler voids
      and cancels in the check-in's transaction; the refund of a cafe order moved into
      `CafeOrderRefunder`, shared with cancelling at the till
- [x] **Web.** `CancelCheckInConfirm` reads the visit's purchases from the "inside" list, so the
      locker map, the board and the profile ask the same way; `useCancelCheckIn` sends the choice
      and refreshes debt, payments and cafe. `npm run gen:api`
- [x] BUSINESS_RULES.md §7 and §8 rewritten first
- [x] Tests (integration): هوازی ticked → voided and refunded; unticked → still owed; one order of
      two ticked → only it cancelled, card refund as card; an order of another visit or already
      cancelled → 422 and nothing changed; choice missing or an order named twice → 400; هوازی
      ticked with none → fine. Every existing cancel call now sends "keep everything"
- [x] Tests (frontend): nothing bought → no ticks, one question; each purchase its own unticked
      box; nothing ticked → no second question; ticks → second question with the refund reminder
      and only the ticked ones sent; "بازگشت" keeps the ticks; a refusal shown in Persian

Done when: a member who took a drink and used the treadmill is cancelled with only the treadmill
ticked; the desk is told to hand back what was collected for it, and the drink stays on the account.

Built (2026-09-28). Found while building: an API left running from an earlier session held the old
build on :5134, which would also have fed `gen:api` the old endpoint. Done: 389 domain, 809
integration and 540 frontend tests pass, zero warnings, lint and typecheck clean.

### 6.5.9 A frozen member who comes in is unfrozen
Asked by the Owner, 1405/07/06. Replaces "a frozen member is sold a single visit and the freeze is
not touched" (BUSINESS_RULES.md §4 *Freeze*).
- [x] Check-in on a frozen plan unfreezes it in the same transaction, by the ordinary unfreeze
      rules (frozen days added, the allowance respected, queued plans shifted), then uses a session.
      `SubscriptionSchedule.FrozenToResume` / `Unfreeze` (Domain) hold the rule; the Owner's
      `UnfreezeSubscriptionHandler` now calls the same `Unfreeze`
- [x] Anything usable today is still used first and the freeze is left alone: a single visit, or
      another plan active today
- [x] A plan that turns out expired once unfrozen: `Subscriptions.Expired`, nothing saved, still
      frozen for the Owner (proposed in planning, not objected to)
- [x] A check-in that carries a sale never unfreezes: it uses what it sold or is refused, so a plan
      sold at the locker is never queued behind one unfrozen a moment later
- [x] Cancel check-in gives the session back but leaves the plan unfrozen (the developer's answer);
      the Owner freezes it again, and freeze days add up, so none are lost
- [x] The box warns before confirming that the plan is frozen and will be unfrozen (the
      developer's answer, from the plan the profile card shows), and afterwards says it was, with
      the days added (`AttendanceResponse.UnfrozenDays`). The manual unfreeze stays Owner-only
- [x] BUSINESS_RULES.md §1, §4 and §7 rewritten first
- [x] Tests (domain): which frozen plan is resumed; the queue shifted by the added days, capped by
      the allowance; single visits and earlier plans untouched; same day moves nothing
- [x] Tests (integration, as Staff): unfrozen, extended and a session used; the queued plan
      shifted; the allowance cap; expired once unfrozen → 422 and still frozen; a single visit held
      or sold with the check-in is used and the freeze stays; a plan sold behind a frozen plan →
      refused and still frozen; cancel keeps it unfrozen
- [x] Tests (frontend): the warning before confirming and the notice after; no warning when a
      single visit is held for today; no word of a freeze on an ordinary check-in

Done when: a member whose plan the Owner froze walks in, the desk clicks a locker and is told the
plan is frozen, confirms, and the member is inside with a session used and the frozen days added to
the plan's end.

Built (2026-09-28): 398 domain, 817 integration and 542 frontend tests pass, zero warnings, lint and
build clean (the chunk-size note predates this task).

### 6.5.10 Who had a locker today (تاریخچه امروز کمد)
Asked by the developer, 1405/07/06. BUSINESS_RULES.md §6 *Who had a locker today*.
- [x] `GET /api/lockers/{id}/today`, both roles: the visits checked in to that locker since the
      gym's midnight, oldest first, with the member's name, check-in, check-out and cancellation.
      Not paged; `Lockers.NotFound` for an unknown locker
- [x] A visit counts for the locker it holds now; a moved visit is listed under its new locker
      only (the developer's answer: the old locker is only in the audit log)
- [x] Cancelled check-ins are listed, marked «لغو شده» (the developer's answer)
- [x] The free locker's box offers «تاریخچه امروز این کمد» before a member is chosen only; the
      button beside «بله، ورود ثبت شود» / «انصراف» was removed later (the developer's answer:
      once a member is chosen, the box is only about confirming). Each name links to the
      member's profile; «بازگشت» returns to the search. Not offered for a reserve place
- [x] BUSINESS_RULES.md §1 and §6 written first
- [x] Tests (integration, as Staff): two visits oldest first with names; a visit a minute before
      midnight left out; another locker's visit left out; a cancelled check-in listed; a moved visit
      only under its new locker; unknown locker 404; no token 401
- [x] Tests (frontend): the list with profile links, times and the cancelled mark, fetched only
      when asked; not offered at the confirmation; the empty
      state; no button on a reserve place; `formatTime`

Done when: the desk clicks a free locker, asks who had it today, sees this morning's members with
their times, and opens one of them's profile from the list.

### 6.5.11 Guest visit (ورود مهمان)
Asked by the developer, 1405/07/07 (2026-09-29). BUSINESS_RULES.md §1, §6, §7 *Guest visit*, §7 *Gym
services* and §8, written first (this session). Replaces marking a locker «خارج از سرویس» for a
relative who takes a key without paying.
- [x] BUSINESS_RULES.md §1, §6, §7 and §8 written first
- [x] Domain: `Attendance` gets `MemberId?`, `SubscriptionId?` and `GuestName?`, with new factories
      `CheckInGuest` and `CheckInGuestOnReservePlace`. The name is trimmed and required, at most
      `Member.FullNameMaxLength`, and normalized like a member's
- [x] Domain: `CafeOrder` may name a guest visit and no member, and stay unpaid. A walk-in with
      neither a member nor a visit is still paid in full
- [x] Migration `GuestVisits`:
      - `member_id` and `subscription_id` become nullable
      - new column `guest_name varchar(200)`
      - checks `(member_id IS NULL) <> (guest_name IS NULL)` and
        `(member_id IS NULL) = (subscription_id IS NULL)`
      - `ck_cafe_orders_visit_has_member` is dropped, not replaced: a check sees only its own row and
        cannot tell a guest's visit from a member's (agreed with the developer, 1405/07/10)
      - also `ck_attendances_guest_name_not_blank`
      - the existing partial unique indexes stay
- [x] `POST /api/attendance/guest-check-in` `{ guestName, lockerId? }`, `StaffOrOwner`:
      - the locker goes through `LockerChoice.CheckAsync`
      - with no locker, a reserve place under §6. Move the reserve-place pick out of
        `CheckInHandler` into a shared helper
      - the same unique-violation mapping as check-in
- [x] `POST /api/attendance/{id}/settle-guest` pays every unpaid order of a guest visit in one
      transaction, one payment per order, as `SettleMemberDebt` does
- [x] Check-out, and a cancel that leaves an unpaid order unticked, are refused on a guest visit
      with `Attendance.GuestHasUnpaidCafe`. Auto-checkout still closes the visit
- [x] هوازی on a guest visit is refused with `ServiceCharges.GuestVisit`
- [x] Places that assume a visit has a member or a subscription:
      - `AttendanceResponse`: member and subscription become nullable, plus `GuestName`
      - `CurrentlyInsideResponse`: the same; its projection's `.First()` becomes null-safe
      - `LockerResponse`: gains the guest's name. `IsOccupied` counts a member or a guest, and
        the holder's debt for a guest is the visit's unpaid cafe
      - `LockerVisitResponse`
      - `VisitCafeOrders` (`MemberId!.Value`)
      - `CancelCheckInHandler`: no member lock and no `RestoreSession` for a guest
      - `CreateCafeOrderHandler`: an open guest visit with no member makes a guest order
      - the cafe order list shows the guest's name and filters unpaid guest orders
- [x] Fix `SetLockerOutOfServiceHandler.FindHolderAsync`. Its inner join to members would read a
      guest-held locker as free and take it out of service
- [x] `npm run gen:api`, then the frontend:
      - `useGuestCheckIn`
      - in `LockerCheckInDialog`, the «ورود مهمان» button leads to a full-name step and then the
        result, for a locker and for a reserve place
      - a `"guest"` state in `lockerState.ts`, drawn in the colour of a new `--guest` token in
        `index.css` (light and dark), with its own legend line and the «بدهکار» ribbon for
        unpaid cafe
- [x] A guest variant of `LockerVisitDialog`:
      - the name and «مهمان», with no profile link
      - no sessions and no هوازی
      - the cafe box with «تسویه یکجا»
      - check-out disabled until everything is paid; move and cancel as for a member
- [x] `CheckInOutDialog` and `CancelCheckInConfirm` handle a member or a guest. The till can pick a
      guest who is inside. `CurrentlyInsideTable`, `ReservePlaces` and `LockerTodayHistory` show
      the guest's name without a link. New error codes go in `lib/errors.ts`
- [x] Tests (domain): guest factories and name validation; a guest visit's cafe order
- [x] Tests (integration, as Staff):
      - guest check-in on a locker and on a reserve place
      - refusals: locker taken, out of service, lockers still free, reserve full, blank or long name
      - the database checks
      - move, and auto-close with unpaid orders kept
      - check-out and cancel refused while unpaid, allowed after `settle-guest`
      - هوازی refused
      - an order from the till joins the guest visit
      - the guest shown on the map, the board and today's history
      - out of service refused while a guest holds the locker
- [x] Tests (frontend):
      - guest check-in from a locker and from a reserve place
      - the guest colour, label and ribbon
      - the guest's box: pay everything, then check out
      - a guest row on the board
      - picking a guest at the till
- [x] Found on the way (1405/07/10):
      - `IAppDbContext.LockAttendanceAsync`: a guest has no member row to lock, so the visit's row
        serializes their check-out, cancel and «تسویه یکجا» against an order or a payment for them
      - `TodayByHour` leaves guests out and `LockerUsage` counts them (§7 *Guest visit*)
      - `LockerResponse.OccupiedByMemberDebt` is now `HolderDebt`, since it covers a guest too
      - the cafe order list's `unpaidGuest` filter, «فقط پرداخت‌نشده — مهمان» on the orders page
      - a cafe order refreshes the locker map, so «بدهکار» follows it at once

Done when: a relative walks in, the desk clicks a free locker, chooses «ورود مهمان» and types their
name. The locker turns the guest colour with the name on it. The relative buys a drink from the till
under their name, and the locker shows «بدهکار». At the door, the desk settles the drink, takes the
key and checks them out.

### 6.5.12 The desk panel: birthdays and renewal opportunities (تولد، فرصت تمدید)
Asked by the developer, 1405/07/07. BUSINESS_RULES.md §6 *The desk panel*.
- [x] BUSINESS_RULES.md §1 and §6 written first (with 6.5.13–6.5.15's rules)
- [x] `CurrentlyInsideResponse` gains `MemberBirthDate` and `HasQueuedRenewal` (a non-cancelled,
      non-frozen, non-single-session subscription of the same member starting after today: the SQL
      form of `Upcoming`), still one SQL statement
- [x] Frontend: the thresholds and `daysUntil` move to `features/attendance/renewal.ts` with
      `renewalDue`; `isJalaliBirthday` in `lib/format.ts` (30 Esfand falls back to 29 Esfand in a
      common year)
- [x] `DeskPanel` in the map's empty top-right corner: «تولدت مبارک» and «فرصت تمدید», each hidden
      when empty. Pointing at an entry blinks its locker; clicking opens the locker's box
- [x] Tests (integration): birth date returned; queued renewal true, false once cancelled, false
      with none
- [x] Tests (frontend): `isJalaliBirthday`, `renewalDue`; the panel's lists, hidden when empty,
      blink on hover, box on click

Done when: a member with two sessions left walks in, and the desk sees their name under
«فرصت تمدید», points at it, sees locker 19 blink, and tells them to renew.

### 6.5.13 Long stay bar on the door (خیلی وقته داخله)
BUSINESS_RULES.md §6 *Long stay*. Frontend only: `checkedInAt` is already in the visits list.
- [x] `stayProgress(checkedInAt, now)` in `features/lockers/longStay.ts`: the fill from 0 to 1
      over 3 hours and `isLong` from 3 hours; a check-in ahead of the browser's clock reads as 0
- [x] `useNow(60_000)` in `lib/useNow.ts`: one timer on `LockersPage`, which builds the progress
      per locker from the visits list and passes it to `LockerMap` (`stays`) and `ReservePlaces`
      (`now`). The move dialog's map passes none and shows no bar
- [x] `StayBar`: a thin bar along the bottom of an occupied door and a used reserve place, filling
      from the right in the door's red, wholly the warning colour from 3 hours
- [x] The door's accessible label (and its hover title) says «بیش از ۳ ساعت»; so does a reserve
      place's. Nothing is written on the door
- [x] Tests (frontend): `stayProgress` at 0, 1.5 h, 2 h 59 m, 3 h, 5 h and a clock behind the
      server; the page with fake timers: half full at 1.5 h, turning to the warning when a minute
      passes at 2 h 59 m (no new request), the same warning on a reserve place

Done when: a member checked in at 9:00 is still on locker 14 at noon, and the desk sees the bar
along its door turn orange without anything being written over the name.
(Its colours were changed in 6.5.16: green to red as it fills, and a faint blink once long.)

Built (2026-09-29): 1234 backend (domain and integration) and 596 frontend tests pass, zero
warnings, lint and build clean.

### 6.5.14 Today by hour, under the map (ورود امروز ساعت به ساعت)
BUSINESS_RULES.md §6 *Today by hour*.
- [x] BUSINESS_RULES.md §6 first: the average is over only the days of the 4 that had a check-in
      (a closed day is left out, not counted as zero), the developer's choice
- [x] Migration `AddAttendanceCheckedInAtIndex`: `ix_attendances_checked_in_at` (shared with 6.5.15)
- [x] `GET /api/attendance/today-by-hour`, both roles (`TodayByHourHandler`): 24 hours in the
      gym's time zone, today's count and the same weekday's average over the previous 4 weeks,
      plus how many days the average covers; cancelled excluded. Five small range queries, the
      moments put into hours in C#
- [x] `TodayByHourChart` under the reserve places, plain SVG: a bar for today, a dashed line at
      the average, hours right to left, the current hour marked, only the busy span of hours; a
      hidden table for a screen reader. Polls every minute and refreshes on any check-in or cancel
- [x] Tests (integration): hours bucketed in the gym's zone around midnight; cancelled excluded
      from today and the average; the average over open days only, ignoring week 5 and another
      weekday; no past days; both roles and 401. (Frontend) the busy span, `gymHour`, the labels,
      no average, nothing yet, a failed request, refetch after a check-in

Done when: at 18:10 on a Wednesday the desk sees today's bar at 18 above the dashed line of the
last four Wednesdays, and knows the evening is busier than usual.

Built (2026-09-29): 1256 backend (398 domain, 858 integration) and 634 frontend tests pass, zero
warnings, lint, type check and build clean.

### 6.5.15 Locker usage map (نقشهٔ استفادهٔ کمدها)
BUSINESS_RULES.md §6 *Locker usage map*.
- [x] BUSINESS_RULES.md §6 first: 7 days is today and the 6 before, 30 picked by default, five
      shades of one colour relative to the most used locker, amber for unused, the lock kept, and
      what the view leaves out (the developer's answers, 1405/07/07)
- [x] `GET /api/lockers/usage?days=7|30|90` (default 30, anything else 400), both roles
      (`LockerUsageHandler`): every locker with a correlated count of its visits between the gym's
      midnight at the start of the period and the one after today, cancelled excluded, counted for
      the locker they hold now. One SQL statement; no migration (6.5.14's index serves it)
- [x] `usageLevel` in `features/lockers/usage.ts`; `--door-use` and `--door-unused` tokens in both
      palettes; `usageDoorClass` in `doorStyle.ts`
- [x] «نقشهٔ استفاده» switch beside the name search; `UsageLegend` (period picker, the five shades
      with the most uses, unused) replaces the counts; `LockerMap`'s `usage` draws `UsageDoor`s, a
      picture rather than a button. The desk panel, the name search and the reserve places go while
      it is on. Read only while on, not polled, the previous period kept while the next loads
- [x] Tests (integration): counts and every locker listed, the 7-day edges on the gym's clock, 30
      and 90 reaching back, cancelled excluded (inserted and through the API), a moved visit, the
      default, 400 for other days, both roles and 401. (Frontend) `usageLevel`; the shades, counts
      and labels; nothing of who is inside and nothing clickable; the period; switching back; not
      asked for while off; a failed request

Done when: the Owner turns on «نقشهٔ استفاده», picks ۹۰ روز, sees locker 67 dashed amber with
«استفاده نشده» while its neighbours are deep violet, and goes to look at its door.

Built (2026-09-29): 1270 backend (398 domain, 872 integration) and 645 frontend tests pass, zero
warnings, lint, type check and build clean.

### 6.5.16 The desk screen's new look, dark (ظاهر تیره صفحه ورود با کمد)
BUSINESS_RULES.md §6 *The desk screen's look*, *Finding a member on the map*, and the changed
*Long stay* and debtor rules. Frontend only, no new package. The first piece of Phase 13.2: the
dark palette is defined once for the whole app, and only this screen switches it on for now.
- [x] BUSINESS_RULES.md §6 written first: the look, the name search, the debtor tag and the
      green-to-red long-stay bar
- [x] `.dark` tokens in `index.css` (the shadcn set plus the door's own); `useDarkScreen()` puts
      `dark` on `<html>` while the screen is open, so its boxes (portalled dialogs) are dark too
- [x] Doors as in the developer's sketch, a hover lift, a one-time pulse on a changed door; the
      cabinet frames go, a wider gap between cabinets keeps them apart
- [x] `DebtorTag` replaces the corner band; `StayBar` mixes green into red by the fill and blinks
      faintly once long, still under `motion-reduce`
- [x] The title alone at the top; the stats strip (`LockerStats`, now the map's legend) with the
      name search at the other end of its row; the desk
      panel restyled; the reserve places drawn as doors from the same classes (`doorStyle.ts`).
      The 72-mark strip and the "last refreshed" mark were tried and dropped
- [x] The clock (time and the date in words) moved to the top of the side menu (`SidebarClock`),
      on every screen
- [x] Room kept for 6.5.14 (the chart goes under the reserve-places row) and 6.5.15 (its switch
      goes on the stats strip); every colour comes from tokens so both read in the dark
- [x] Tests (frontend): the dark class on and off with the screen; the bar's mix at half and full
      and the blink only when long; name search matches, fades the rest, finds nobody by a
      number, normalizes ي/ك and the half-space, opens the reserve places; the changed-door pulse

Built (2026-09-29): 613 frontend tests pass; lint, type check and build clean. Backend untouched.

### 6.5.17 A birthday door celebrates (جشن تولد روی کمد)
BUSINESS_RULES.md §6 *The desk panel*, changed: the birthday member's door is no longer left
plain. Frontend only.
- [x] BUSINESS_RULES.md §6 changed first
- [x] `Celebration`: a turning ring of party colours (a conic gradient on a registered
      `--party-angle`, masked to the edge) and falling confetti, behind the number and name; a
      soft pink glow on the door; still under `motion-reduce`
- [x] The door's label (and hover title) says «امروز تولدش است»; a used reserve place celebrates too
- [x] The panel's birthday list stays plain, like the renewal list, with «امروز تولدشه» beside
      each (the ring and confetti were tried on it and removed by the developer: the door is enough)
- [x] Tests (frontend): the birthday door celebrates and says so, another door does not; a
      reserve place celebrates too

Built (2026-09-29): 614 frontend tests pass; lint, type check and build clean.

### 6.5.18 A plan's days follow its sessions (روزهای پلن از تعداد جلسات)
Rule change, decided by the Owner on 1405/07/07 (2026-09-29). The desk no longer types a plan's
days: it types the sessions and the days follow — 5 to 10 sessions last 30 days, 11 to 20 last 45,
21 to 140 last 70. Fewer than 5 or more than 140 is refused. The price is unchanged: sessions ×
the session price. BUSINESS_RULES.md §3 and §4 have the rules. This replaces the 6.5.6 rule that
days were 1 to 365 and had nothing to do with the sessions.

- [x] BUSINESS_RULES.md §3, §4, §7 changed first. Decided with the developer: renew sells the
      same sessions for the days today's table gives; the database enforces the table too, since
      nothing has been released and the server holds no real sales
- [x] **Domain.** `Subscription.DurationTable` (the one copy of the table), `MaxSessionCount = 140`,
      `DurationDaysFor(sessions)`; `CreateMembership(member, sessions, price, start)` loses its days.
      `MaxDurationDays` and `Subscriptions.DurationInvalid` are gone; `Subscriptions.SessionCountTooHigh`
      is new
- [x] **Application / API.** `AssignSubscriptionCommand(SessionCount)` and `CheckInSale(Kind,
      SessionCount)`: `durationDays` is no longer in either request body (an old client that
      still sends it has it ignored). Renew reads only the latest plan's sessions
- [x] **Database.** Migration `PlanDaysFollowSessions`: `ck_subscriptions_total_sessions_range`
      becomes 5 to 140; `ck_subscriptions_duration_days_range` is replaced by
      `ck_subscriptions_duration_days_for_sessions`, whose `CASE` is written from `DurationTable`
- [x] **Web.** `PlanForm`: the sessions box first; the days box beside it fills itself in and is
      locked; `planDaysFor` mirrors the table for display only. `npm run gen:api`
- [x] Tests (domain): days at every boundary (5, 10, 11, 20, 21, 140), 4 and 141 refused, price
      unchanged; helpers moved from 12 sessions to 10 so they keep their 30-day dates
- [x] Tests (integration): assign and check-in-with-sale send only sessions and get the table's
      days; 141 refused on the field; days sent by an old client ignored; renew; both constraints
      by raw SQL. Raw-SQL rows in other tests moved from 30 days · 12 sessions to 30 · 10
- [x] Tests (frontend): the days box fills itself for every boundary and is disabled; only
      `sessionCount` is sent from the profile and from the locker; more than 140 refused

**Release step:** the server holds only test data; wipe it before this migration runs, as for
6.5.6, or the new constraint refuses the old rows. (Locally, `TRUNCATE subscriptions CASCADE`
was enough; members, users, lockers and prices were kept.)

Done when: the desk types ۱۲ sessions and sees «۴۵ روز» filled in and the price, cannot change
the days, and the member's plan reads «۱۲ جلسه - ۴۵ روزه» (sessions first, asked by the developer while
building; every screen, through `planLabel`).

**Released** from `0514e28` on 2026-09-29, together with everything since `7644b75` (the expenses
screen, released 2026-09-27 but not recorded here): 6.5.5 to 6.5.18 and four migrations. The
server's trial data was wiped first (docs/DEPLOYMENT.md, *Record: the go-live wipe*), the wipe and all migrations were
rehearsed on a throwaway Postgres beforehand, and the local trial data was then restored onto the
server.

### 6.5.19 One member list, and a roomier locker box (فهرست اعضا با جستجو، کادر کمد اشغال)
Asked by the developer on 1405/07/07 (2026-09-29), from a screenshot of an occupied locker's box.
Web only; no API change. BUSINESS_RULES.md §6 and §7 updated.

- [x] **The member search screen is gone.** `/search`, its menu item and `MemberSearchPage` are
      removed; an old `/search` link lands on «اعضا». The member list has the same box above it:
      the search sits in the URL beside the status filter and the page (`/members?q=…&status=…`),
      a search nobody matches offers «ثبت این شخص» with the name or phone already typed, and
      someone inside can be checked out from their row
- [x] **Occupied locker box.** The sessions bar moves up beside the name, where the header was
      empty, with «N جلسه مانده» under it. «تاریخچه امروز این کمد» joins the buttons at the
      bottom (not for a reserve place), with «بازگشت» back to the visit
- [x] **The plan box.** «اعتبار تا» becomes «دوره اعتبار»: first and last day («… تا …») and the
      days left, red at the desk panel's 5-day renewal threshold. It takes the place of «جلسات
      باقی‌مانده», which the locker box drops (its header shows the sessions); after a check-in and
      before a check-out the sessions line stays, below the period
- [x] Tests (frontend): the search tests moved to `MembersPage.test.tsx` (plus search with a status
      filter, paging keeps the search, the old link); locker box: sessions in the header, the
      period and its days left, the history and back, none for a reserve place; the menu has no
      «جستجوی عضو»

Done when: «اعضا» finds a member by name or phone and registers one nobody matches, and an
occupied locker's box shows «۴ از ۱۲» beside the name, «۱۴۰۵/۰۶/۱۰ تا ۱۴۰۵/۰۷/۰۸ · ۵ روز مانده»
next to the plan, and opens the locker's day from its own button.

### 6.5.20 Debtors filter on the member list (فیلتر بدهکاران)
Asked by the developer on 1405/07/07 (2026-09-29). BUSINESS_RULES.md §2 updated. No migration.

- [x] **API.** `GET /api/members?debtorsOnly=true` lists only members who owe something. Debt is
      calculated, never stored (§5), so the filter is a condition in the query
      (`MemberDebt.OwesSomething`: some non-cancelled subscription, non-voided charge or
      non-cancelled cafe order whose price is above its net paid), applied before the count and
      the paging. It combines with `isActive` and the search
- [x] **Web.** A «بدهکار» toggle beside «همه / فعال / غیرفعال», kept in the URL as `debt=1`;
      pressing it again clears only it. An empty result says «عضو بدهکاری نیست.»
- [x] Tests (integration): partly paid and unpaid listed, fully paid, no subscription and a
      cancelled one left out; paging counts debtors only; with `isActive=false`; with a search;
      a هوازی charge alone lists the member and a voided one does not; an unpaid cafe order
      lists the member and a cancelled one does not
- [x] Tests (frontend): the toggle sends `DebtorsOnly` and writes `?debt=1`; with a status both are
      sent and pressing again keeps the status; the empty message

Done when: pressing «بدهکار» on «اعضا» leaves only the rows with an amount owed, the count above
the table counts only them, and «غیرفعال» + «بدهکار» lists inactive members who still owe.

### 6.5.21 One theme, light (یک تم، روشن)
Asked by the developer on 1405/07/08 (2026-09-30). BUSINESS_RULES.md §6 *The desk screen's look*
updated. Frontend only; undoes the dark half of 6.5.16.

- [x] The locker map no longer turns the app dark; `useDarkScreen` is deleted, so no screen does
- [x] The `.dark` tokens stay in `index.css`, unused, ready for Phase 13.2 if the whole app goes
      dark (the class would go on `<html>`, not on one screen)
- [x] Tests (frontend): the map leaves `<html>` without the `dark` class

Done when: the first page (the locker map) and its dialogs are light like every other screen.

### 6.5.22 A dark theme switch (دکمهٔ تم تیره)
Asked by the developer on 1405/07/09 (2026-10-01). BUSINESS_RULES.md §14 written first. Frontend
only, no new package. The choice is kept per device (localStorage), not per user, so no backend.

- [x] `lib/theme.ts`: read the saved theme (light when none, or storage blocked), apply it as the
      `dark` class on `<html>` and save it; `useTheme()` for the button
- [x] `ThemeToggle` in the header beside «خروج»: a moon / sun button named «تم تیره», `aria-pressed`
- [x] An inline script in `index.html` puts the saved theme on before the first paint (no CSP on
      the server to block it)
- [x] The Jalali calendar's own white and black pointed at the tokens under `.dark`, unlayered so
      they beat the library's runtime styles
- [x] Tests (frontend): first visit light; the button turns `<html>` dark and back and saves each;
      opened dark shows it pressed; saved theme read with nothing, dark, junk and blocked storage;
      blocked storage still switches the screen

Done when: pressing the moon turns every screen, its dialogs and the calendar dark; a reload keeps
it dark with no white flash; another browser still opens light.

### 6.5.23 A queued plan's dates read as provisional (تاریخ اشتراک در صف)
Asked by the developer on 1405/07/10 (2026-10-02). BUSINESS_RULES.md §4 updated. Frontend only;
the queueing rule itself was already right (checked: sessions running out pull the queued plan
forward at the next check-in, a freeze pushes it later).

- [x] `isQueuedBehindAnother`: upcoming, and a live membership on the same history page ends the
      day before it starts. Not found on the page → plain dates, still correct for today
- [x] History row: start «بعد از پلن قبلی» with «فعلاً <date>» under it, end «N روز از شروع»; the
      row's action panel says the same
- [x] Renew notice: «بعد از پایان پلن فعلی شروع می‌شود (فعلاً از …) و N روز اعتبار دارد»
- [x] «تاریخ فروش» column in the history: the subscription's `CreatedAt`, already stored and
      returned, recorded at sale whether or not anything was paid. Who sold it is not recorded;
      not needed for now (developer, same day)
- [x] Tests (frontend): queued behind a live plan; behind a cancelled one, a gap, a single visit or
      off the page → not queued; the profile row shows the new texts and no end date; an unpaid
      sale shows its sale time

Done when: a member with an active plan and a renewal sees the renewal's row read «بعد از پلن
قبلی» instead of a fixed start and end.

### 6.5.24 Birth date required (تاریخ تولد اجباری)
Asked by the developer on 1405/07/10 (2026-10-02), for the birthday SMS to come. BUSINESS_RULES.md
§2 updated (was optional since 2.4). No member existed anywhere yet, so nothing to backfill.

- [x] `Member.BirthDate` is `DateOnly` (not nullable); `Create`/`Update` take a `DateOnly`. The
      commands keep `DateOnly?` so a missing value is `Members.BirthDateRequired` (validator, and
      the handler again) instead of 0001-01-01; `MemberResponse.BirthDate` is not nullable
- [x] Migration `MakeMemberBirthDateRequired`: `birth_date SET NOT NULL`, check constraint without
      the `IS NULL` branch. EF's scaffolded `defaultValue: 0001-01-01` removed, so a row without a
      date makes the migration fail instead of getting an invented one
- [x] Form: label «تاریخ تولد» (no «اختیاری»), empty refused before sending with «تاریخ تولد را
      وارد کنید.», the same on edit; the check-in dialog's register form is the same form.
      `CurrentlyInsideResponse.MemberBirthDate` stays nullable: a guest has none
- [x] Tests: domain (a corrected date replaces the old one); integration (create without a date →
      400 `Members.BirthDateRequired`, clearing it on edit → 400 and the old date kept, a `NULL`
      inserted directly → `23502`); frontend (blank on create and on edit is refused before
      sending, both register-from-search flows type a date)

- [x] Typing in the date box, beside the calendar (same day, after the developer found the box
      "could not be filled"). Cause: `toIsoDate` accepted only `/` or `-`, so `13700512` or
      `1370.05.12` was taken while typing and silently emptied on blur. Now `withDateSlashes` adds
      the slashes to digits as they are typed (only while the text grows, so backspace still
      deletes one), `toIsoDate` takes any common separator (`.`, space, comma, `÷`, `٫`, `،`,
      backslash), and the box asks phones for the number pad (`inputMode="numeric"`)
- [x] Tests (frontend): every separator parses; the slash mask step by step, and what it leaves
      alone; digits typed one by one end up `۱۳۷۰/۰۵/۱۲` and commit; backspace over a slash does
      not put it back; a date typed with dots survives blur

Done when: no member can be registered or saved without a birth date, by the form, the API or the
database.
Staff can also type a birth date by hand, with or without slashes, instead of picking it.

### 6.5.25 The gym's history (تاریخچه)
Asked by the developer on 1405/07/10 (2026-10-02). Built the same day on its own branch
(`task/6.5.25-gym-history`); the guest rows followed once 6.5.11 was merged. Each member's own history is
already on the profile, and the cafe already has its order history (`/cafe/orders`, 7.3). What is
missing is the history of the whole gym: who came in, what was paid, what هوازی was sold.
This page is a list of rows, not totals or charts. Those belong to Phase 9.

Decided with the developer, same day. Write these rules into BUSINESS_RULES.md first, in §12 and
the §1 *Permissions* table:
- One «تاریخچه» page with three sections: ورود و خروج، پرداخت‌ها، هوازی. The cafe keeps its own
  page and is linked from here
- **Who recorded it** is shown on every row: who took the payment (`Payment.ReceivedByUserId`),
  who recorded the هوازی (`ServiceCharge.RecordedByUserId`), who checked the member in
  (`CreatedBy`). The nightly auto-checkout has no user and shows as «خودکار»
- **Staff and payments:** Staff see only today and the 3 days before it (today is 1405/07/10 →
  07/07 to 07/10), in the gym's time zone. The API enforces it: a range from Staff that reaches
  earlier is refused with a stable error code. The Owner has no limit
- **Attendance and هوازی:** no date limit for either role
- **Filters:** a Jalali date range and a member search in every section. Payments also filter by
  method and by source (subscription, هوازی, cafe)
- **Cancelled, voided, refunds:** listed and marked, never hidden, as the cafe's order history does
- **Guests** (ورود مهمان) are listed in the attendance section, marked «مهمان», with no profile
  link. They still count nowhere in the Phase 9 reports

Tasks:
- [x] BUSINESS_RULES.md §12 *History* and three rows of the §1 *Permissions* table, written first.
      Defaults Claude chose are marked there "pending review": every section opens on today, the
      member filter is a member chosen by name or mobile, 20 rows a page
- [x] API (`Application/History/`, `Api/Endpoints/HistoryEndpoints.cs`): `GET /api/attendance`,
      `GET /api/payments`, `GET /api/service-charges`, each with `from`/`to`, `memberId`, paging,
      newest first, and the recorder's full name. Payments also take `method` and `source`
      (`PaymentTargetKind`). Who recorded it comes from the new `IUserNames` (Infrastructure reads
      `users.full_name` for the whole page in one query, ADR 0002)
- [x] Which day a row belongs to: a check-in by `CheckedInAt`, a payment by `PaidAt` (both turned
      into a moment range with `IGymCalendar.StartOfDayUtc`), a هوازی by `ChargedOn`
- [x] Marked, never hidden: cancelled and auto-closed visits; a refund (`Kind`, `Reason`); a payment
      whose item was later cancelled or voided (`TargetUndone`); a voided هوازی with its reason and
      who voided it
- [x] Staff's 3-day limit on payments: `PaymentHistoryWindow` (Domain) against `IGymCalendar.Today()`,
      the role from the new `ICurrentUser.IsOwner`. A range starting earlier, or with no start, is
      403 `Payments.HistoryTooFarBack`
- [x] Indexes: `attendances.checked_in_at` already existed (6.5.14); migration `AddHistoryIndexes`
      adds `ix_payments_paid_at` and `ix_service_charges_charged_on`. Indexes only, no row is touched
- [x] Web: `/history` («تاریخچه» in the menu, both roles), three tabs, filters in the URL (`tab`,
      `from`, `to`, `member`, `method`, `source`, `page`). A date missing from the URL is today; one
      present but empty was cleared and is no bound. Staff on payments are told the window, and a
      range outside it is refused under the date box without asking the API. Member names link to
      the profile; the cafe's order history is linked from the header
- [x] Tests (domain): the window for Staff and the Owner, and no start for Staff
- [x] Tests (integration): every filter; cancelled, auto-closed, voided and refunded rows marked;
      Staff asking for 4 days ago and with no start refused, 3 days ago allowed, the Owner allowed
      both; the recorded-by and voided-by names; 401 without signing in
- [x] Tests (frontend): each section, the filters in the URL and sent, a cleared date, a backwards
      range, Staff's limited range, switching tabs keeps the filters, choosing a member
- [x] Guest rows, after merging 6.5.11 into the branch: `HistoryAttendanceResponse` has a nullable
      `MemberId` and the `GuestName`; a payment for a guest's cafe order carries the guest's name
      from the order's visit. `WhoCell` shows a member link, a guest's name marked «مهمان», or
      «مشتری آزاد». Tests: both rows, in the API and on the page

Done when: the Owner can see every check-in, payment and هوازی of any past day with who recorded
it, and Staff can see payments from the last 3 days and every check-in and هوازی.
Closed 2026-10-03, with the guest rows, after merging 6.5.11: 1363 backend tests and 736 frontend
tests green, zero warnings (the build's chunk-size note predates this task).

### 6.5.26 A settlement's rows together in the payment history (ردیف‌های تسویه یکجا کنار هم)
Asked by the developer on 1405/07/11 (2026-10-03), from a screenshot: three payments made by one
bank transfer read as three unrelated rows. Reviews the open point left by 7.5 (no record ties the
rows of one settlement together). BUSINESS_RULES.md §5 *Settling several items at once*.

Decided with the developer, same day: a `SettlementId` column rather than grouping on the shared
moment at read time; a heading row with the total and the items one step in under it; in both
payment histories.
- [x] Domain: `Payment.SettlementId` and `JoinSettlement`, which refuses a refund, an empty id and a
      second settlement (a bug if hit, so it throws)
- [x] Both settle handlers (member debt, a guest's cafe) give every row of one handover one id
- [x] Migration `AddPaymentSettlementId`: the nullable column, a partial index on it, the check
      constraint `ck_payments_settlement_payment_only`, and a backfill for the settlements already
      written (payments sharing moment, method and staff member, two or more). The backfill's ids
      come from a `MATERIALIZED` CTE: as a plain subquery Postgres re-ran `gen_random_uuid()` per
      joined row and gave every row its own id, which the first local run showed
- [x] `GET /api/payments` and `GET /api/members/{id}/payments`: each row carries `Settlement`
      (id, the whole handover's total and item count), whatever the filters let through
- [x] Web: `groupBySettlement` gathers neighbouring rows of one settlement; `PaymentLogTable` and
      the profile's `PaymentHistoryTable` show a heading row and the items one step in
- [x] Tests: `JoinSettlement` (domain); one id per handover and a different one per settlement,
      the constraint, the guest's settlement, both histories with and without a filter
      (integration); the grouping and both tables (frontend)

Closed 2026-10-03: 1372 backend tests and 741 frontend tests green, zero warnings. Checked on a
local copy before release: the backfill turned the 4 settlements already written into 4 ids and
left the 5 payments taken on their own without one.

### 6.5.27 Cardio-only visit (ورود فقط هوازی)
Asked by the developer on 1405/07/11 (2026-10-03): a member with a plan comes in only for the
treadmill. They hold a locker and may use everything, but no session is consumed, and the locker
is yellow. BUSINESS_RULES.md §7 *Cardio-only visit*, with §1, §6 and the check-out and
auto-checkout lines.

Decided with the developer, same day: the member must hold an `Active` (or frozen) membership;
check-out is refused until a هوازی amount is recorded (paid or left as debt), and the nightly job
leaves such a visit open while it has none; counted as attendance; both roles; no minutes field.
The visit keeps the plan's id, so the board reads the plan as usual, and a new
`is_cardio_only` column says no session came from it.
- [x] Domain: `Attendance.IsCardioOnly`, `CheckInCardioOnly` / `...OnReservePlace`, check-out refused
      without a cardio charge (`Attendance.CardioChargeMissing`)
- [x] Migration `AddAttendanceCardioOnly`: the column, default `false` for every existing row
- [x] `POST /api/members/{id}/attendance/cardio-only-check-in`: the plan rule, the place rule, no sale, no
      unfreeze, no queue move
- [x] Check-out and auto-checkout read the visit's cardio charge; cancel check-in gives no session back
- [x] Responses carry `IsCardioOnly`: the visit, the locker map, the board, the locker's today
      history, the gym's history
- [x] Web: the second button in the check-in box, the yellow locker and its legend line, the
      disabled check-out with its reason, «فقط هوازی» marks on every list
- [x] Tests: domain, integration (each rule above and the new check constraint), frontend

Closed 2026-10-03: 1408 backend tests and 749 frontend tests green, zero warnings. Not released
yet: the migration only adds a column (default `false`) and a check every existing row passes.

### 6.5.28 Miscellaneous sale from the locker (فروش متفرقه)
Asked by the developer on 1405/07/11 (2026-10-03), from a screenshot of the locker box: a third
button beside «مبلغ هوازی» and «خرید بوفه» for something sold that the system does not know, with
its name, quantity, price and how it was paid. BUSINESS_RULES.md §7 *Miscellaneous sale*.

Decided with the developer, same day: card, transfer, cash or «به حساب عضو»; members only; any
number per visit; its own source («متفرقه») in the debt, histories and reports. Built as a second
`ServiceChargeKind` rather than a new table, so payments, debt, «تسویه یکجا», voids and the
histories needed no fourth payment target.
- [x] Domain: `ServiceChargeKind.Miscellaneous`, `Description` / `Quantity` / `UnitPrice`,
      `ServiceCharge.RecordMiscellaneous`; `Record` refuses the kind and `ChangeAmount` refuses a sale
      (`ServiceCharges.MiscellaneousNotEditable`)
- [x] Migration `AddMiscellaneousSale`: three nullable columns, the check constraint
      `ck_service_charges_miscellaneous`, and the one-per-visit index narrowed to `kind = 'Cardio'`.
      Every existing row is هوازی with the new columns null, so all of them pass
- [x] `POST /api/attendance/{id}/service-charges/miscellaneous`: the sale and, when a method is
      given, its full payment in one save
- [x] Cancel check-in takes `MiscellaneousSaleIds`, ticked one by one like the cafe orders
      (`Attendance.MiscellaneousSaleNotOnVisit`)
- [x] Responses: the sale's fields on the charge, the debt item (`Sale`), both payment histories
      (`ServiceDescription`) and the gym's service-charge history; `GET /api/payments` takes
      `ServiceKind` to tell هوازی and متفرقه apart
- [x] Web: «فروش متفرقه» in the locker box with its form (name, quantity, `MoneyField` unit price,
      total, payment choice, the money confirmation) and its list (pay, void); labels «متفرقه: …» in
      the debt and both payment histories; the history's «بابت» filter and its «هوازی و متفرقه» tab;
      a tick per sale in the cancel box
- [x] Tests: domain, integration (recording each way, each refusal, the constraint, void with
      refund, cancel check-in, settlement order, history filter, the cardio-only visit), frontend

Closed 2026-10-03: 1444 backend tests (457 domain, 987 integration) and 755 frontend tests green,
zero warnings. Not released yet: the migration adds three nullable columns and a check that every
existing row (all هوازی) passes, and narrows an index filter.
Released in `20261004-0511-2793a16` (2026-10-04).

### 6.5.29 Purchase tiles in the locker box, «فروشگاه» and «آنالیز»
Asked by the developer on 1405/07/11 (2026-10-03), from a screenshot of the locker box: drop the
headings «هوازی / بوفه / متفرقه» above the buttons, keep one icon-and-name tile per purchase, each
with a background of its own; rename «مبلغ هوازی» → «هوازی», «خرید بوفه» → «بوفه», «فروش متفرقه»
→ «فروشگاه» (everywhere, decided with the developer); and add «آنالیز» with the rules of
«فروشگاه». Corrected by the developer on 1405/07/12, before release: a sale takes no money when it
is recorded (it is debt, paid afterwards), آنالیز is only a price, and فروشگاه takes several items
with ▲/▼ for the quantity. BUSINESS_RULES.md §7 *Sale at the desk*.
- [x] Domain: `ServiceChargeKind.Analysis`, a single amount through `ServiceCharge.Record`;
      `RecordMiscellaneous` → `RecordShopItem`; `ServiceCharge.IsSaleKind` / `IsSale` (never edited,
      any number per visit); `ServiceCharges.SaleNotEditable`, `Attendance.SaleNotOnVisit`,
      `ServiceCharges.ShopItemsRequired`, `ServiceCharges.TooManyShopItems`
- [x] No migration: آنالیز has no name, quantity or price, so `ck_service_charges_miscellaneous`
      already describes it and the one-per-visit index already covers only هوازی
- [x] API: آنالیز through `POST /api/attendance/{id}/service-charges` (kind `Analysis`);
      `POST …/service-charges/miscellaneous` → `POST …/service-charges/shop` with `Items`, no
      payment, all items in one save; cancel check-in's `MiscellaneousSaleIds` → `SaleIds`
- [x] Web: `PurchaseTile` (icon, name, total and status; `--tile-*` colours in light and dark);
      four tiles in the member's locker box, the cafe tile in the guest's; `SaleBox` for both kinds,
      `ShopSaleForm` (lines, ▲/▼ quantity, «افزودن کالای دیگر», no payment) and the هوازی amount form
      for آنالیز; «فروشگاه» and «آنالیز» in labels, the «بابت» filter, the history tab and the cancel
      box's ticks; `zodResolver` nests errors by path so a list of lines can show its own errors
- [x] Tests: domain (shop items, آنالیز as an amount, neither editable), integration (one and two
      shop items, one bad item saves nothing, آنالیز, the constraint, cancelling both, the payment
      filter for each kind), frontend (tiles, the stepper, adding and removing lines, posting with
      no payment, آنالیز's single field, each tile's own total, cancel ticks, the history filter)

Closed 2026-10-04: 1454 backend tests (459 domain, 995 integration) and 760 frontend tests green,
production build clean, zero warnings. Not released yet; no migration.
Released in `20261004-0511-2793a16` (2026-10-04).

### 6.5.30 Sales in the history (فروش‌ها در تاریخچه)
Asked by the developer on 1405/07/12 (2026-10-04): make the history page more useful for the
Owner. Each kind of sale on its own (هوازی، فروشگاه، آنالیز، plans single-session or long-term), all
of them together, and one button to split paid from unpaid. Rows only: the income section the
Owner will get later is Phase 9. BUSINESS_RULES.md §12 *Sales in the history* and a §1 row.

Decided with the developer, same day: cafe orders included, with their own section; a partly paid
sale is «پرداخت نشده»; Owner only; no totals.
- [x] BUSINESS_RULES.md §12 *Sales in the history* and the §1 *Permissions* row, written first
- [x] API (`Application/History/ListSales/`): `GET /api/sales?from&to&memberId&source&paid&page`,
      Owner policy. `SaleSource` (`Subscription`, `Cardio`, `Miscellaneous`, `Analysis`,
      `CafeOrder`) and `SalePaidFilter` (`Paid`, `Unpaid`). One `UNION ALL` of five branches
      (plans, the three charge kinds, cafe orders), each with its net paid as a correlated sum, so
      the paid filter, the count and the paging all run in the database. What each row says is read
      afterwards for the page only. A plan by its `CreatedAt`, a charge by `ChargedOn`, a cafe order
      by `OrderedOn`; cancelled and voided rows only when no paid filter is chosen
- [x] Migration `AddSubscriptionCreatedAtIndex`: one index, no row touched
- [x] Web: the Owner's tabs ورود و خروج، پرداخت‌ها، همهٔ فروش‌ها، فروش پلن، هوازی، فروشگاه، آنالیز،
      بوفه (the combined «هوازی، فروشگاه و آنالیز» stays for Staff only); «وضعیت پرداخت» همه /
      پرداخت شده / پرداخت نشده in the URL (`paid`); `SalesLogTable` with the plan, the shop item ×
      quantity or the cafe order's lines, payment status, who recorded it, and cancelled/voided
      marks with the reason
- [x] Tests: integration (all five kinds in one list, each source, paid/unpaid with partial, free
      and cancelled plans, a voided charge in neither, each kind's own day, member, guest cafe
      order, Staff 403, bad filters 400, 401); frontend (both roles' tabs, Staff never asks, every
      row type, each tab's source, the paid button in the URL and the request)

Closed 2026-10-04: 1466 backend tests (459 domain, 1007 integration) and 765 frontend tests green,
lint and production build clean, zero warnings. Not released yet: the migration adds one index and
touches no row.
Released in `20261004-0511-2793a16` (2026-10-04).

### 6.5.31 Services for guests, and the guest debt list (خدمات مهمان، بدهی مهمان‌ها)
Decided by the developer on 1405/07/12 (2026-10-04): a guest may use every service, under the
cafe's guest rule. هوازی is no longer free for a guest: the desk types its price, or records none.
No guest account; what midnight leaves unpaid goes to one list, «بدهی مهمان‌ها».
BUSINESS_RULES.md §7 *Guest visit*, *Gym services*, *Sale at the desk*, §6, §12 and the §1 row.
- [x] BUSINESS_RULES.md, written first
- [x] Domain: `ServiceCharge.MemberId` nullable (`Record` / `RecordShopItem` take `null` on a guest's
      visit); `Attendance.CheckOut`/`Cancel` refuse on any unpaid purchase,
      `Attendance.GuestHasUnpaidPurchases` replaces `Attendance.GuestHasUnpaidCafe`;
      `ServiceCharges.GuestVisit` removed
- [x] Migration `AllowGuestServiceCharges`: `service_charges.member_id` nullable, no row touched
- [x] Application: هوازی and sales on a guest visit (`GuestVisitLock`: lock, then ask "still
      open?"); a guest charge's payment, change and void lock the visit instead of a member
      (`ServiceChargeLock`); `GuestPurchases` (cafe + charges) behind check-out, cancel, the
      locker's «بدهکار» and «تسویه یکجا» (`SettleGuestVisit`); guest names on charges in the
      history; `GET /api/guest-debts` (Staff or Owner, paged)
- [x] Web: the four tiles in a guest's box, «تسویه یکجا» over everything, cancel check-in's guest
      check, the «بدهی مهمان‌ها» page and menu item, «مهمان» on guest charges in the history; the
      service-charge mutations also refresh the map and the debt list
- [x] Tests: domain (a guest's charge has no member), integration (`GuestPurchasesEndpointTests`,
      `GuestDebtsEndpointTests`, the three old "guest refused" tests now succeed), frontend (the guest
      box's tiles and full settle, cancel with a guest's هوازی, the debt list, the menu, the history)

Closed 2026-10-04: 1514 backend tests (462 domain, 1052 integration) and 780 frontend tests green,
lint and production build clean, zero warnings. Not released yet: the migration only drops NOT NULL
on `service_charges.member_id` and touches no row.
Released in `20261004-0511-2793a16` (2026-10-04).

### 6.5.32 Totals in the history (جمع در تاریخچه)
Asked by the developer on 1405/07/12 (2026-10-04): every history section where money changes hands
ends with what it comes to, for everything the filters let through. BUSINESS_RULES.md §12 *Totals
in the history* and a §1 row; the 6.5.30 "no totals" is lifted for these figures only.

Decided with the developer, same day: the sales sections show «مبلغ»، «دریافتی»، «مانده»;
cancelled and voided sales count toward none; «پرداخت‌ها» shows «دریافتی»، «بازگشت»، «خالص»;
Owner only.
- [x] BUSINESS_RULES.md §12 *Totals in the history* and the §1 row, written first
- [x] API: `GET /api/sales/totals` and `GET /api/payments/totals`, Owner policy, the list's filters
      without the page. Each list and its totals share one filtered query (`SalesQuery`,
      `PaymentsQuery`), so the two can never disagree on which rows count; the sums run in the
      database
- [x] Web: `HistoryTotals` under the table of every sales section and of «پرداخت‌ها», Owner only
- [x] Tests: integration (each figure, partial and free plans, cancelled and voided left out, each
      filter, refunds, Staff 403, bad filters 400); frontend (Owner sees them, Staff never ask)

Closed 2026-10-04: 1514 backend tests (462 domain, 1052 integration) and 780 frontend tests green,
lint and production build clean, zero warnings. No migration: nothing to release beyond the code.
Released in `20261004-0511-2793a16` (2026-10-04).

### 6.5.33 Remove the guest debt list (حذف بدهی مهمان‌ها)
Asked by the developer on 1405/07/12 (2026-10-04): the «بدهی مهمان‌ها» page from 6.5.31 is not
worth keeping. A guest pays before leaving, and while inside their locker already shows what they
owe. Decided with the developer, same day: auto-checkout no longer closes a guest visit that still
owes anything; it stays open and «بدهکار» for the desk the next morning, like a cardio-only visit
with no amount. BUSINESS_RULES.md §7 *Auto-checkout*, *Guest visit*, *Opening hours*, and the §1 row.
- [x] BUSINESS_RULES.md, written first
- [x] API: `GET /api/guest-debts` and `ListGuestDebts` removed; `AutoCheckoutHandler` runs in a
      transaction, locks each guest visit and skips it while `GuestPurchases` finds anything unpaid
- [x] Web: the page, its route, path and menu item removed, and the three mutations no longer
      refresh its cache
- [x] Tests: `GuestDebtsEndpointTests` and the menu test removed; integration (an unpaid charge
      keeps the visit open and the locker owing, a paid guest beside an owing one, settled and
      checked out the next day; the guest cafe auto-checkout test now expects the visit open)

Closed 2026-10-04: 1509 backend tests and 785 frontend tests green, lint clean, zero warnings. No
migration: nothing to release beyond the code.

### 6.5.34 Member list by latest visit, with tags and a sessions column (ترتیب آخرین ورود، برچسب‌ها، ستون جلسات)
Asked by the developer on 1405/07/15 (2026-10-07). BUSINESS_RULES.md §2 updated (the rules were
decided with the developer the same day). One migration, an index only.

- [x] **Order.** `GET /api/members` sorts by each member's latest visit, cancelled check-ins left
      out, newest first; members who never came last, by name. A partial index
      `ix_attendances_member_id_checked_in_at` (`WHERE cancelled_at IS NULL`) serves it
- [x] **Domain.** `SubscriptionSchedule.CurrentPlan` (active, else frozen, else soonest queued, else
      the one that ended last; single visits left out), for the bar
- [x] **API.** Each row has `lastVisitWasSingleSession`, `planEnded` (active members only) and
      `plan` (total, used, remaining), batched for the page. Both tags are expressions in
      `MemberListRows`, which the filters `singleSessionOnly` and `planEndedOnly` read too, so a filter
      lists exactly the tagged members
- [x] **Web.** The «وضعیت» column is removed (asked by the developer during the task); «تک‌جلسه»
      (red) and «پلن تمام‌شده» sit beside the name, and a «جلسات» column shows the board's
      `SessionsBar`, «—» with no plan. «تک‌جلسه» and «پلن تمام‌شده» toggles beside «بدهکار», kept in
      the URL as `single=1` and `ended=1`
- [x] **50 rows a page** on «اعضا» and on every tab of «تاریخچه» (was 20; asked by the developer)
- [x] **Never both tags**: a member whose latest visit was a single visit and whose plan has ended
      shows only the more recent of the two (asked by the developer); the filters follow the tags
- [x] **History, sales:** «ثبت توسط» shows who sold a plan (its `CreatedBy`, filled for every past
      sale too); the «وضعیت» column is removed, a cancelled or voided sale is tagged beside what was
      sold with the reason under it; the «سفارش‌های بوفه» button above the history is removed (the
      menu and the cafe till keep their links)
- [x] Tests (domain): `CurrentPlan` for active, frozen, exhausted with a renewal, expired, cancelled
      and single visits only
- [x] Tests (integration): order by latest visit with never-visited last by name; a cancelled
      check-in does not count; the single-visit tag, and not after a later visit on a plan; sessions
      of an active plan; ended (expired, exhausted), renewed, frozen past its end, deactivated, only
      single visits; each filter lists and counts only the tagged members; a filter with a search; the
      more recent tag wins (plan expired then a single visit, plan used up then a single visit, a
      single visit then a plan that expired unused); a plan sale names who sold it
- [x] Tests (frontend): no status column, the API's order kept, both tags on their rows only, the bar
      and none without a plan; each new toggle sends its parameter, keeps the status and writes the
      URL; their empty messages; paging tests at 50 a page; the sales tab names who sold a plan and has
      no status column; no «سفارش‌های بوفه» link on the history

Done when: «اعضا» lists whoever came last at the top, 50 to a page, a walk-in reads a red
«تک‌جلسه», someone whose plan ran out with nothing after it reads «پلن تمام‌شده», each tag is a
filter, and every member with a plan shows «۴ از ۱۲» over a bar.

Tests not run yet: the developer asked to run them once, when the changes are done. Release needs
the migration `MemberLastVisitIndex` (an index only). Committed as `6242691`; its tests ran with
6.5.35's full suite. Released in `20261010-2323-3428fa7` (1405/07/18).

### 6.5.35 Cardio-only without a plan (ورود فقط هوازی بدون اشتراک)
Reported by the developer on 1405/07/15 (2026-10-07) as a bug: someone whose sessions or plan had
run out, or who never had one, could not come in for هوازی. It was the rule of 6.5.27 ("the member
must hold a plan"); the developer replaced it the same day. BUSINESS_RULES.md §1 and §7
*Cardio-only visit* updated. One migration, a check constraint only.

- [x] **Domain.** `SubscriptionSchedule.PlanForCardioOnly` returns `Subscription?`: the plan active
      today, else a frozen one, else `null`; it never refuses. `Attendance.CheckInCardioOnly*` take a
      `Guid?` plan
- [x] **Database.** `ck_attendances_subscription_with_member` becomes "a guest's visit has no plan; a
      member's has one unless it is cardio-only" (migration `CardioOnlyWithoutPlan`). Every existing
      row passes. Its `Down` would fail once a visit with no plan exists; a rollback leaves it
- [x] **Web.** «ورود فقط هوازی» under the sale offered after a refused check-in and after
      registering a new member, its «انصراف» back to that offer; the confirmation reads «جلسه‌ای کم
      نمی‌شود و اشتراک لازم نیست». The board shows «—» and no end date or expiry mark for a visit
      with no plan; the locker's box says «بدون اشتراک»
- [x] Tests (domain): no subscriptions, only a single visit, exhausted, exhausted with a queued plan
      (nothing moved), expired, only a queued plan all name no plan; a cardio-only visit with no plan
      is a member's and still needs its amount to check out
- [x] Tests (integration): no plan, only a single visit (left unused), no sessions left (left at
      10), expired, not started (start date kept) all come in on no plan; an inactive member is still
      refused, and one already inside; a no-plan visit needs its amount, then checks out leaving the
      debt; it can be cancelled; the board shows it with no plan values; an ordinary member's visit
      without a plan is rejected by the check constraint
- [x] Tests (frontend): after `NoSubscription`, `Expired` and `NoSessionsLeft` the offer has
      «ورود فقط هوازی» and it lets the member in with nothing sold; «انصراف» goes back to the offer;
      a newly registered member is offered it; the board's dash and no expiry; the box's «بدون اشتراک»

Done when: a member with no plan, or whose plan ran out, comes in for هوازی from the locker's box,
and leaves once the amount is recorded.

Release needs the migration `CardioOnlyWithoutPlan` (a check constraint only). Released in `20261010-2323-3428fa7` (1405/07/18).

### 6.5.36 A third sale at the desk, «متفرقه» (فروش متفرقه)
Asked by the developer on 1405/07/15 (2026-10-07): a copy of «آنالیز» under its own name, with
exactly its rules, recorded by both roles, its money someone else's. Its own tab in the history and
its own card on the dashboard. BUSINESS_RULES.md §7 *Sale at the desk* and §12 updated.

- [x] **Domain.** `ServiceChargeKind.Other`, a sale kind (`IsSaleKind`). Named `Other`, not
      `Miscellaneous`: that is فروشگاه, whose rows were written as «متفرقه» before 6.5.29
- [x] **No migration.** The kind is stored as text; `ck_service_charges_miscellaneous` already gives
      it no name, quantity or unit price, and the one-per-visit index is for هوازی alone.
      `has-pending-model-changes` confirms it
- [x] **API.** Recorded through `POST /api/attendance/{id}/service-charges` (kind `Other`); voided in
      cancel check-in; `SaleSource.Other` and `RevenueSource.Other`; the financial report keeps it
      out of «فروش», «دریافتی» and «سود خالص» and sends it alone as `otherByMethod`
- [x] **Web.** A fifth tile «متفرقه» (rose, `Package`) in the member's and the guest's box, the
      آنالیز form; the history's «متفرقه» tab, «بابت» option and the Staff section «هوازی، فروشگاه،
      آنالیز و متفرقه»; the dashboard's «دریافتی متفرقه» card, its bar in revenue by source, and
      «فروش (به غیر از آنالیز، فروشگاه و متفرقه)»
- [x] Tests (domain): price only, never edited, on a guest's visit
- [x] Tests (integration): recorded unpaid with no name, on a guest's visit, refused a name by the
      constraint, never edited, voided by cancel check-in with its money back, blocks a guest's
      check-out while unpaid, its own payments source, its own sales section and totals, out of
      «فروش» and «سود خالص», its own `otherByMethod` apart from «دریافتی» and the shop's card
- [x] Tests (frontend): five tiles, the price-only form posts `Other`, the tile's own total, its
      cancel tick, the history tab and «بابت», the dashboard card and bar

Done when: the desk records a «متفرقه» from the locker's box like an «آنالیز», and the Owner finds
it on its own tab of the history and its own card on the dashboard.

Release needs no migration. Released in `20261010-2323-3428fa7` (1405/07/18).

### 6.5.37 Cancelling a subscription gives the money back (لغو اشتراک با بازگشت پول)
Asked by the developer on 1405/07/22 (2026-10-14), after a cancelled plan at the gym kept its money
because the separate «استرداد» was never pressed. Cancelling now refunds everything paid, in the
same step, as a cafe order's cancel and a charge's void already did; there is no refund by hand any
more. A payment taken wrong is fixed by cancelling the subscription and selling a new one.
BUSINESS_RULES.md §1, §4 *Cancel*, §5 (and *Confirming money at the desk*) updated. Built on its own
branch from `main`, so it can be released before the Phase 13 look.

- [x] Released on 2026-10-15 in `20261015-1423-4f9347d`, with the public site (13.3)
- [x] **API.** `CancelSubscriptionHandler` takes the member lock, cancels, and writes one refund
      per payment method still in credit with the cancel's reason (`SubscriptionRefunder`, the twin
      of `CafeOrderRefunder`; `PaymentLedger.GetNetPaidByMethodForSubscriptionAsync`), in one
      transaction
- [x] **Refund endpoint removed.** `POST /api/subscriptions/{id}/refunds`, `RegisterRefund*` and
      the codes `Payments.RefundExceedsNetPaid` and `Payments.RefundAfterUse` are gone
- [x] **A cancelled subscription takes no more payments** (`Subscriptions.Cancelled`), read again
      under the member lock: with no refund of its own, money paid onto it could never come back.
      *Claude's decision, pending review*
- [x] **Demo.** `seed-demo`'s plan sold by mistake is put right with the cancel alone
- [x] **Web.** The «استرداد» button and `RegisterRefundForm` are gone; the cancel box says
      «… پرداخت‌شده برای این اشتراک، به همان روشی که پرداخت شده بود بازگردانده می‌شود» and the row
      «اشتراک لغو شد و … بازگردانده شد»; the payments list refreshes after a cancel. The money-out
      question of `ConfirmPaymentDialog` went with the form that used it
- [x] Tests (integration): nothing paid, paid in full with the reason, cash and card refunded
      separately, partly paid, a refused cancel refunds nothing, a cancelled plan refuses a payment,
      four cancels at once refund once, a cancel and a payment at once leave nothing paid, the old
      route answers 404. The history, totals, reports, debt and payments tests that refunded by hand
      now cancel, with the same figures
- [x] Tests (frontend): the cancel box names the money coming back, no «استرداد» button, the
      message after the cancel
- [x] **Before the release** (with the developer, each step confirmed): on the server, record the
      «استرداد» for the plan already cancelled at the gym with the old button, and check that no
      other cancelled subscription still has money on it, since the new version has no button to
      give it back. Settled with the release of 2026-10-15, as the developer confirmed on
      1405/07/26 (2026-10-18): the server's panel has had no «استرداد» button since then

Done when: the Owner cancels a paid plan and the money is back in «پرداخت‌ها» as «استرداد», with no
second step to forget.

Release needs no migration.

Found during this task, not fixed (its own small task): `DemoSeederTests.SeedDemo_EmptyDatabase_
FillsThreeMonthsUpToNow` fails on `main` as well since 1405/07/22. The seeder tries the freeze on one
day only (day 78 of 90), and with that day's seeded data no member qualifies (inside the gym, or no
active plan with sessions left), so nothing is frozen and the test's "one frozen plan" fails. Every
other backend test passes (2190 of 2191).

### 6.5.38 A plan has at most 30 sessions (سقف ۳۰ جلسه)
Decided by the Owner on 1405/08/03 (2026-10-25): a plan is sold with 5 to 30 sessions, not 5 to
140, and a larger number is refused with a friendly message. The days of the table do not change
(21 to 30 sessions still last 70). BUSINESS_RULES.md §3, §4 and §10 updated. The panel was closed
(Phase 15); this reopens it at the Owner's request, on its own branch from `main`, so it is
released without 15.1.

- [x] **Domain.** `Subscription.MaxSessionCount = 30`; the table's last row and the
      «جلسات رو به اتمام» limits follow from it (first row 5 to 29, second at most 30)
- [x] **Database.** `ck_subscriptions_total_sessions_range` is 5 to 30, except a cancelled plan,
      which may keep the old 140. Checked on the server first, read-only, with the developer: one
      plan had 123 sessions, typed by mistake, already cancelled, nothing paid. A sale is never
      rewritten or deleted, so the check makes room for it rather than the other way round. The
      SMS settings' row sizes come down to the new ceiling if above it (the server's 8 and 15
      stay). Migration `SubscriptionsAtMostThirtySessions`
- [x] **Web.** `planLimits.maxSessionCount = 30` and the SMS settings' limits;
      `Subscriptions.SessionCountTooHigh` reads «حداکثر ۳۰ جلسه می‌شود فروخت؛ لطفاً عددی از ۵ تا ۳۰
      بنویسید.», shown under the box before anything is sent
- [x] Tests (domain): 30 sells for 70 days, 31, 123 and 140 refused, the SMS rows' new limits
- [x] Tests (integration): 30 allowed and 31 refused by the API, the check-in sale and the
      database; a cancelled plan of 123 allowed, 141 refused even cancelled; the migration keeps the
      cancelled 123 and brings the SMS row sizes down
- [x] Tests (frontend): 30 fills 70 days, 31 is refused with the new message
- [x] **Released 1405/08/05 (2026-10-27), 02:20, as `20261027-0220-387aa1d`**, with 10.19 and
      10.20 (the developer, 1405/08/05, replacing "a night of its own"); the record is under 10.20
- [x] **Before the release:** the read-only check, the new constraint's own condition negated,
      found 0 rows of 289; then `./backup.sh run`

Done when: the desk types 31 and sees the friendly message, and nothing is sent.

Release needs a migration (check constraints only; no row is changed on the server).

### 6.5.39 A free plan, given by the Owner (پلن رایگان)
Decided by the developer on 1405/08/28 (2026-11-19): a guest who is to be a trainer's student must
be a member with sessions, so the Owner gives such a person a plan at price 0 with a reason, and
it stays out of every figure about selling. BUSINESS_RULES.md §1, §4 *Free plan*, §6, §10, §12
(*Free plans* is new) and §15 updated. Held out of the 2026-11-20 release (15.7l to 15.7o) by the
developer; the same night they set down the two kinds of guest in §4 *Free plan*: the passing
guest (a guest visit, no phone) and the free-plan guest (registered, for a running account or a
trainer). The panel was closed (Phase 15); this reopens it at the
Owner's request, on its own branch from `main`, so it is released on its own or with 16.4 and 16.9,
as the developer chooses.

- [x] **Domain.** `Subscription.CreateFreeMembership` (the §3 table, price 0, a reason of at most
      500), `IsFree` and `FreeReason`; `Subscriptions.FreeReasonRequired` and
      `Subscriptions.FreeReasonTooLong`; neither renewal SMS for a free plan (`SmsAudience`)
- [x] **Database.** Columns `is_free` (false for every row before) and `free_reason`, and
      `ck_subscriptions_free`: free ⇔ price 0, a reason, not a single visit; not free ⇒ no reason.
      Migration `AddFreePlans`; no row is refused or changed
- [x] **API.** `POST /api/members/{id}/subscriptions/free`, `OwnerOnly`; `GET
      /api/reports/free-plans`, `OwnerOnly`; `isFree`/`freeReason` on the subscription, the sales
      history row, the board row (`isFreePlan`) and the site's plan (`isFree`, no reason)
- [x] **Left out** of new members, the renewal and conversion rates, plans today, the plans sold
      (dashboard, daily report SMS, today's summary), the desk's «فرصت تمدید» and «نیاز به
      اقدام»'s «رو به اتمام» and «رفته»; the welcome still goes
- [x] **Web.** «پلن رایگان» on the profile for the Owner (with «جدید»), sessions and reason;
      «رایگان» where the payment would be, with the reason, on the plan card, the subscription
      history and the sales history; «پلن‌های رایگان» under the dashboard's «خلاصهٔ بازه»;
      «رایگان» in the site app; «پلن رایگان» and «دلیل رایگان بودن» on the audit screen
- [x] Tests (domain): the free plan's numbers, its reason, the renewal SMS rules, the welcome
- [x] Tests (integration): Owner 201, Staff 403 (a site token 401 by `SchemeSeparationTests`); the
      check constraint; queued behind a paid plan; renew sells a paid plan; check-in uses its
      session; the welcome; every report and list it is left out of; the free plans list; the
      migration keeps every row before as a paid plan
- [x] Tests (frontend): the button for the Owner only, the reason required, «رایگان» shown, the
      desk panel, the sales history, the dashboard and the site app
- [x] The screens walked in a browser against a scratch database with the fake SMS sender:
      given, checked in on, on the dashboard and in the sales history; at a phone's width too
- [x] **From the locker box too** (asked by the developer, 1405/08/29, 2026-11-20; §4 *Free plan*,
      §7): «پلن رایگان» beside «ورود تک‌جلسه‌ای» and «فروش اشتراک», for the Owner only, after
      registering a person and after a check-in refused for having no usable plan, when a plan would
      start today. Sessions and reason, then a confirmation, then the plan and the check-in in one
      request: `CheckInSaleKind.FreeMembership` with `reason`; the handler refuses Staff
      (`Subscriptions.FreeOwnerOnly`, 403) since check-in is both roles'. `FreePlanForm` now hands
      its choice to the caller (the profile sells it, the box confirms it)
- [x] **«پلن رایگان» tag and filter on the members' list** (asked by the developer, same night;
      §2): in the guest's blue while the plan the «جلسات» column shows is a free one that has not
      ended (`MemberListRow.OnFreePlan`, `onFreePlan` on the row, `FreePlanOnly` on the list,
      `free=1` in the URL). On a phone the statuses and the five filters now take two lines
- [x] Tests: check-in with a free plan (Owner 201 with one session used, Staff 403 and nothing
      saved, no reason, too long, no sessions, a reason with a paid plan, queued behind a frozen
      plan, the locker taken, no price set), its welcome; the tag (active, paid, expired, used up,
      queued behind a paid one, a paid renewal queued behind it, frozen, cancelled) and the filter;
      frontend: the box for the Owner (confirm, cancel, refused) and not for Staff, the tag and the
      filter. Walked in a browser against a scratch database with the fake SMS, and at 360px/390px
- [x] **No absence SMS and no welcome back on a free plan** (decided by the developer, 1405/08/29;
      §4 *Free plan*, §10): `SmsAudience.IsAbsenceDue` refuses a free plan usable today (the board
      «دیگر نمی‌آید» still lists them); `EarnsWelcomeBack` refuses a visit made on a free plan,
      checked when it is asked for and again when it is sent. The SMS settings page says so. Tests:
      domain (both rules), the absence run, the welcome back's queueing and sending
- [x] **A star on the locker's door** (asked by the developer, 1405/08/29; §6): a small blue star
      in the door's top-left corner, beside «بدهکار», while the visit holding it was made on a free
      plan (`LockerResponse.OccupiedOnFreePlan`, read out as «پلن رایگان»). First the word
      «رایگان»: measured, it ran into «بدهکار» on doors under ~72px (1366: 28px over), so the
      developer chose the star; no legend line. Tests: the lockers list (free plan, paid plan, a
      free locker); the door with the star and «بدهکار», its label. Walked against a scratch
      database at 1920, 1366, 1280 and 390px, light and dark
- [x] **The free plan in the legend above the map** (asked by the developer, 1405/09/05, 2026-11-26,
      in place of the «no legend line» above; §6): first a line of its own (star and «پلن رایگان»
      after «بدهکار»'s), then, with the orange door below, one item among the states: the small
      orange door, the count, «پلن رایگان», the star and the free plan's «جدید»; on the computer
      only (`max-lg:hidden`, as out of service); a phone's legend unchanged. Built on
      `task/15.7q-outside-active-only`, released with the free plan
- [x] **Orange in place of the guest's blue** (asked by the developer, 1405/09/05, 2026-11-26; §2,
      §6): a token of the free plan's own, `--free-plan` (light `oklch(0.66 0.18 45)`, dark
      `oklch(0.74 0.16 50)`, the orange of `--tone-orange`), and a Badge variant `freePlan` (dark
      text, as on the cardio yellow) for the star and the members' list tag, so the star is never
      the colour a guest's door wears
- [x] **The door itself in orange** (asked by the developer, 1405/09/05): `LockerState` `freePlan`
      («پلن رایگان»), an orange edge and tint (`--door-free-plan`), counted on its own and not
      among «اشغال», the star kept; a cardio-only visit on a free plan stays yellow with the star
      (the developer's choice); the door's label says «پلن رایگان» once. Tests: the orange door, its
      label and count, the yellow cardio door with the star, the legend's item
- [x] **The legend always on one line on the computer** (asked by the developer, 1405/09/05, when
      the free plan's line pushed the 3-hour bar onto a second line at 1440 and 1920): the banner
      shows the icon and «ورود با کمد» on a phone only (`PageHero` `titleOnPhoneOnly`, the title
      `lg:sr-only` so a screen reader and the tests still find it); the name search `w-44` (was
      `w-60`); the legend `nowrap` in a size container, its sizes `min(n px, n/10 cqw)`, full size
      from 1000px of room and shrinking with it below. Measured from 1024 to 2560px
- [x] **The e2e test brought up to date** (found by the release run, 1405/09/05): `frontDesk.spec.ts`
      still wanted the members' filters on one line on a phone; it now checks the statuses on one
      line and the five filters on the line under it, as decided above. Its failure also failed the
      next phone test (the worker restarts and logs in again with the password already changed)
- [x] **At release:** `freePlanNewUntil` (`web/src/features/subscriptions/freePlan.ts`; it times the
      profile's, the box's, the filter's and the legend's «جدید») set to 2026-12-04, a week after
      the release night, and `./backup.sh run` before the migration: released in
      `20261126-0314-64cecdd` (1405/09/05), recorded under 15.7q

Done when: the Owner gives a member 12 free sessions with a reason, the member checks in on them,
and the dashboard counts the plan only under «پلن‌های رایگان».

Release needs a migration (two columns and a check constraint; every row before stays a paid plan).

### 6.5.40 The last entry of each day (آخرین ورود)
Asked by the developer, who is the Owner, on 1405/09/23 (2026-12-14): a time for each day of the
week after which nobody comes in, while check-out, settling and everything else stay open.
BUSINESS_RULES.md §0, §1 (permissions) and §7 (*Last entry* is new; *Opening hours* points to it)
updated. The hours 12 to 22, the five-minute steps, the switch beside each day and the red box are
the developer's; the minute itself still open and the Owner held to it too were Claude's defaults in
the plan, not objected to. The panel was closed (Phase 15); this reopens it at the Owner's request,
on `task/6.5.40-last-entry` from `main`. 11.4 (opening hours) stays dropped: this refuses only the
end of the day, day by day, and only when the Owner turns a day on.

- [x] **Domain.** `LastEntrySchedule`, one row like `PriceList`: seven `TimeOnly?` (Saturday to
      Friday), `Update` (all seven, one bad time refuses all), `CheckTime` (12:00–22:55, five-minute
      step, no seconds), `EnsureEntryOpen(day, time)` compared by the minute;
      `Attendance.AfterLastEntry`, `LastEntry.TimeOutOfRange`, `LastEntry.TimeNotOnStep`,
      `LastEntry.ChangedConcurrently`
- [x] **Database.** Table `last_entry_schedules`, one row seeded with every day empty
      (`ck_last_entry_schedules_single_row`), `ck_last_entry_schedules_times` (each day empty or a
      time on the rule), `xmin`. Migration `AddLastEntrySchedule`: a new table, no row before is
      touched
- [x] **API.** `GET /api/last-entry` (`StaffOrOwner`: the desk's map reads it), `PUT` (`OwnerOnly`,
      with `version`). The three ways in (`CheckInHandler`, `CardioOnlyCheckInHandler`,
      `GuestCheckInHandler`) ask `LastEntrySchedules.EnsureEntryOpenAsync` before anything else, so
      a sale in the box is never made. `IGymCalendar.Now()`: the day and the time from one reading
- [x] **Web.** «آخرین ورود» on «تنظیمات» under the prices (now «تنظیمات», with «قیمت‌ها» and
      «آخرین ورود» as cards): a row per day with `OnSwitch` (moved out of the SMS settings page,
      unchanged), the hour and minute boxes (`selectClassName`, moved to `ui/selectBox.ts`), «بدون
      محدودیت» while off; «جدید» on the card and the menu item (`lastEntryNewUntil`). On the map,
      `EntryClosedAlert`: the short red line, and the full red box in a free locker's box in place of
      the search. `entryClosedSince` reads the gym's clock every minute. The audit screen names the
      row «آخرین ورود» and the days
- [x] Tests (domain): every day empty at first, the seven times, a day turned off, out of range,
      off the step, the last minute open and the next one closed, only that day's time, after
      midnight
- [x] Tests (integration): the seeded row, the two check constraints, Staff reads, Owner saves and
      turns a day off (audit), Staff 403, the codes per day, a stale version; after the time on a
      calendar pinned to today in Tehran: check-in, with a sale (nothing sold), on a reserve place,
      cardio-only, guest, as the Owner, all refused; the last minute and a day off still open;
      هوازی and check-out after the time still work
- [x] Tests (frontend): the gym's clock in Tehran and across midnight, the closed time and its
      edge, the boxes' values; the card (seven days, the boxes, turn on and save, turn off, no hour,
      nothing changed, someone saved meanwhile); the map (the red line, the red box in place of the
      search, the last minute, a day off, the server's refusal, no times read)
- [x] `Directory.Packages.props`: the Microsoft 10.0.12 packages to 10.0.16, and
      `Microsoft.Bcl.Cryptography` 10.0.16 pinned (it came in at 10.0.2 through IdentityModel): new
      NU1902/NU1903 advisories had turned the build red on `main` too, warnings being errors
- [x] The screens walked in Chrome (Playwright) against a scratch database with the fake SMS
      sender, the browser's clock set to a Sunday 21:10: Saturday and Sunday turned on at 21:00 and
      saved («تغییرها ثبت شد.»), a day on with no hour refused, the red line on the map and the red
      box in a free locker's box; at 1440, 390 and 360px, light and dark. At 390px the hour box ran
      off the card, so on a phone the day's name and the boxes are narrower (`max-lg:` only)
- [x] **At release:** `lastEntryNewUntil` (`web/src/features/settings/lastEntry.ts`, the card's and
      the menu item's «جدید») 2026-12-22, a week after the release night, and `./backup.sh run`
      before the migration: released in `20261214-0412-46ef00c` (1405/09/23), recorded under 6.5.41

Done when: the Owner turns Saturday on at 21:00 and saves, and at 21:01 on a Saturday the desk's
map says entry is closed, a free locker shows the red box, and the API refuses every way in, while
a member inside still checks out.

Release needs a migration (a new one-row table, every day empty; nothing before is changed).

### 6.5.41 Old debts paid, under the sales totals (پرداخت بدهی قبلی)
Asked by the developer, who is the Owner, on 1405/09/23 (2026-12-14): the sales sections' totals
counted only the day's own sales, so money taken today for an older sale showed in «پرداخت‌ها»
alone, and the day's sales did not add up to the drawer. Two tiles now sit under «مبلغ» and
«دریافتی». BUSINESS_RULES.md §12 *Totals in the history* updated. The developer took every
suggestion of the plan (the amount only, no list of names; every sales section with its own kind;
refunds come off; a cancelled or voided sale left out; the two names) and said it is mostly for one
day, the drawer's, not for ranges. Shown that a past day's «دریافتی» + «پرداخت بدهی قبلی» counts
money paid on later days, the developer decided «دریافتی با بدهی قبلی» is the money that came in
during the range, cash and card, for the range's sales and older ones. Claude's defaults:
«وضعیت پرداخت» reads the older sale as it stands now, the two tiles are not shown with no
«از تاریخ», and a range with no sale of its own but an old debt paid still shows the totals. On
`task/6.5.41-prior-debt-payments` from `main`.

- [x] **API.** `GET /api/sales/totals` adds `priorDebtPaid` (payments − refunds taken in the range
      by `PaidAt`, on sales of the section's kind and member, live, that belong to a day before
      `from`, through `SaleRows` with `To = from − 1`; 0 with no `from`) and `netPaidWithPriorDebt`
      (the same, on every live sale up to `to`: the range's money, which for today is
      `netPaid + priorDebtPaid`). No migration
- [x] **Web.** Under the three sales tiles, «پرداخت بدهی قبلی» under «مبلغ» and «دریافتی با بدهی
      قبلی» under «دریافتی», both with «جدید» (`priorDebtNewUntil`); on a phone they follow the
      three. `StatTile` takes a `badge` beside its label
- [x] Tests (integration): an old plan paid today (the day's sum equals the payments' «خالص»), only
      money taken inside the range, a past day leaving out what was paid on its sales later, a
      refund off and a cancelled plan out, the kind, member and «وضعیت پرداخت» filters, no start
      date; the existing totals tests carry the two new figures
- [x] Tests (frontend): the two tiles and their figures, a day with no sale but an old debt paid,
      no «از تاریخ»
- [x] The screen walked in Chrome (Playwright) on the demo gym (scratch database, fake SMS sender),
      two old debts paid today: today 560,000 + 2,280,000 = 2,840,000, the payments' «خالص» to the
      toman; هوازی alone, a past day, no start date; at 1440 and 390px, nothing off the screen
- [x] **At release:** `priorDebtNewUntil` (`web/src/features/history/priorDebt.ts`) 2026-12-22, a
      week after the release night, like 6.5.40's `lastEntryNewUntil`
- [x] **Released 1405/09/23 (2026-12-14), 04:12, as `20261214-0412-46ef00c`** (previous
      `20261126-0314-64cecdd`): 6.5.40, the last entry of each day (with the Microsoft packages at
      10.0.16), and 6.5.41 above, both merged into `main` with `--no-ff` (`09ba648`, `c28801b`); the
      developer held 6.5.40 back a few hours so the two went out together
  - Before: on `c28801b` backend 4066 and Vitest 1586 green, lint, format and build clean, no
    warning; `npm run e2e` 23 green; README screenshots taken again (`46ef00c`, pictures only)
  - Migrations: `AddLastEntrySchedule` (a new table and its one row, every day empty; nothing
    before is touched)
  - Server: looked first (TAG `20261126-0314-64cecdd`, api and postgres healthy, disk 17%, 2.7 GiB
    memory available); `./backup.sh run` → `gym-20261214-040458.dump` (6,215,019 bytes, sha256
    `21a5674c…0e893171`) and `files-20261214-040458.tar.gz` (112 bytes, `0af2cda9…86dc998b`), both
    copied to `D:\gymbackups`, the hashes matching; `release.sh` typed by the developer in their own
    Git Bash, with an `ssh-agent` started in that window
  - After: api healthy on the new tag, no `ERR`/`FTL` line in the API's log since the start; from
    outside, the panel's `/health` (`Healthy`), the panel, the app, the public page and `/shop/`
    answer 200; read-only: `last_entry_schedules` holds its one row with no day set (so the
    migration ran; the history query was written with `"MigrationId"`, which this database calls
    `migration_id`), 694 members and 1243 plans (473 and 719 at the last release)
  - A rollback to `20261126-0314-64cecdd` is harmless: the old version never reads the new table,
    and 6.5.41 changed no schema

Done when: an old plan's debt paid today shows in today's «همهٔ فروش‌ها» as «پرداخت بدهی قبلی»,
and «دریافتی با بدهی قبلی» equals the money that came in that day, today or any day before.

Release needs no migration.

### 6.5.42 A payment that waited for a void (پرداخت هم‌زمان با ابطال)
Found by the review of the wallet's 18.3 (1405/10/03, 2026-12-24), older than it; the developer asked
for it to be fixed on `main` too («کاری نباید بذاریم که بمونه»). On `fix/pay-voided-charge` from `main`;
released 1405/10/03 as `20261224-1947-ca917168` (17.1). No migration, nothing on a screen.
- [x] `RegisterServiceChargePaymentHandler` read the هوازی or desk sale, waited for the member's (or
      the guest's visit's) lock, and trusted what it had read: a void that finished meanwhile was not
      seen, so the money stayed on a voided charge, and a corrected amount was still compared with the
      old one. Both are read again under the lock, as a plan's and a cafe order's payment already did
- [x] Tests (integration): a void and a corrected amount while the payment waits, each seen to fail
      without the fix. The test holds the lock itself and lets go once the payment is waiting

### 6.5.43 A cancelled plan is not unpaid (پلن لغوشده بدهکار نیست)
Seen while walking 17.4's screens (1405/10/04, 2026-12-25), older than it; the developer asked for it.
On `fix/6.5.43-cancelled-plan-payment` from `main`, so it need not wait for Phase 17; not released. No
migration, nothing on the server's side: the API already refused the payment.
- [x] The profile's plan history: no «ثبت پرداخت» and no «پرداخت‌نشده» on a cancelled plan; money left on
      one cancelled before 6.5.37 is still shown, without a status
- [x] The member's app, «سوابق من» › «اشتراک‌ها»: the same
- [x] Tests, each seen to fail without the fix

#### Housekeeping before Phase 9 (2026-10-04)
Phase 6.5 closed with a check of the whole repository, so the next task starts clean:
- [x] Full suite on `6b3159e`: 1509 backend and 785 frontend tests green, `dotnet build` with zero
      warnings, lint and production build clean
- [x] `main` pushed; the merged branches `task/6.5.25-gym-history` (and its worktree
      `D:/GymManagement-history`) and `task/8.1-expenses-api` (local and on `origin`) deleted. Only
      `main` is left
- [x] 6.5.28 to 6.5.32 marked as released in `20261004-0511-2793a16`
- [x] 6.5.33 released in `20261006-0505-73e6c33` (1405/07/14), with 9.1 to 9.4 and their
      follow-ups
- [ ] The gym PC has not yet pulled its own copy of the `gym-20261004-050157.dump` backup
      (`deploy/pull-backup.ps1`); today it exists only on the server and in `D:\GymBackups`.
      Still to do on 1405/07/26 (2026-10-18), the developer confirmed: the gym PC is not set up yet
- Noted for 11.3: the production build warns that the main JS chunk is about 942 kB (Vite's hint
  is 500 kB); code splitting by route would fix it. Not an error. Done in 11.3: pages load when
  first opened, the main file is 436 kB

Next: **9.1 Financial reports API**, in its own session, plan first.

---

## Phase 7 — Cafe / POS

Rule change, decided by the Owner on 2026-09-25 as this phase started: **the gym does not count
stock.** The tasks below used to carry a StockMovement ledger, a `StockQuantity` column and a
"not enough left" refusal; all of it is gone (BUSINESS_RULES.md §8). The cafe is a price list and
a till. What the gym spends on restocking is an expense in Phase 8, and gross profit is worked out
in the Phase 9 reports — the same money is never counted twice.

### 7.1 Products and categories
- [x] `ProductCategory`: name (unique, normalized), renameable, switched on and off, deletable
      only while no product uses it
- [x] `Product`: name (unique across the cafe, normalized), category, price, `IsActive`.
      Switched off, never deleted, because orders point at it
- [x] Price follows the `Plan.Price` money rules exactly: `numeric(18,2)`, at most 2 decimals,
      refused rather than rounded
- [x] Endpoints: the whole cafe is readable and writable by both roles (§1, changed with this
      phase). One explicit policy per endpoint, never a group default
- [x] Sellable = switched on *and* in a category that is switched on, so the till and the product
      search on an order never offer a `ناموجود` item. `GET /products?isActive=true` asks
      that question; the management screens ask for everything and see both flags
- [x] Tests: staff can do everything in the cafe; a duplicate name is 409; a category with
      products cannot be deleted; a stale `Version` is refused; switching a category off takes
      its products out of the sellable list

Done when: the front desk can shape the menu and the price list without the Owner, and nothing
`ناموجود` can be rung up. Closed 2026-09-26; the cafe endpoint tests and the domain tests
are green.

### 7.2 Orders
- [x] CafeOrder and CafeOrderItem with `ProductName` and `UnitPrice` snapshots. An order is never
      edited: a mistake is cancelled with a reason and rung up again (§5, §8), so there is no
      method and no endpoint to change a line
- [x] Transactional create order: order, items, and the payment when it is paid there and then
- [x] Optional member link
- [x] Order on a member's account: created unpaid or part-paid under that member's name, settled
      later with ordinary payments through `POST /api/cafe/orders/{id}/payments`, counted in their
      debt (BUSINESS_RULES.md §8, §5 *Member debt*). A walk-in order with no member is paid in
      full at creation
- [x] `Payment.CafeOrderId` finally set: the third target has existed since task 4.4 and nothing
      wrote it until now. `PaymentTargetKind`, `PaymentLedger` and both `MemberDebt` paths gained
      the cafe alongside subscriptions and service charges
- [x] A product that is not sellable — its own switch or its category's — is refused with
      `Products.Inactive`. Which of the two switches said so is not the till's problem
- [x] Tests: price snapshot unchanged after product edit; an unpaid order on account appears in
      the member's debt breakdown and on the member list's row; a walk-in order must be paid in
      full; instalments add up to Paid; four parallel payments leave exactly one

Done when: the front desk can ring up a sale, on the counter or on a member's account, and the
money lands where §5 says it should. Closed 2026-09-26: 968 backend tests and 403 frontend tests
green, zero warnings. Decided while building and needing review: an inactive member may still buy
from the cafe (§2 only stops check-in and new subscriptions — they are buying water, not being let
in), and two lines of the same product are refused rather than merged, because a receipt reading
as two purchases of one thing is a till mistake worth catching at the till.

### 7.3 Cancellation and history
- [x] Cancel order (Staff or Owner — §8, decided by the Owner 1405/07/03; this line used to say
      Owner): `POST /api/cafe/orders/{id}/cancel`, reason required, a refund per payment method
      still in credit for whatever was paid, written in the same transaction
- [x] A payment asks "is the order cancelled?" again under the member lock, so a cancellation that
      lands while a payment waits is seen and the payment refused
- [x] Order history `GET /api/cafe/orders?memberId&from&to` and member purchase history
      `GET /api/members/{memberId}/cafe-orders`, newest first, cancelled orders included and marked
- [x] A member's payment history now includes cafe payments and refunds (7.2 had left them out)
- [x] Tests: unpaid on account leaves the debt with no refund; paid walk-in refunded in full; cash
      and card refunded separately; cancelling twice is 422; four parallel cancels refund once;
      cancel racing a payment never leaves money on a cancelled order; history filters by member
      and inclusive date range

Done when: a sale rung up by mistake can be taken back at the desk with the money returned the way
it came, and every order a member ever placed can be listed. Closed 2026-09-26: 987 backend tests
and 424 frontend tests green, zero warnings. Found while building and left for its own task:
`RegisterServiceChargePaymentHandler` checks "is the charge voided?" before it takes the member
lock, the same gap this task closed for cafe orders.

### 7.4 UI: cafe
- [x] POS screen (`/cafe`): product grid of sellable items only, grouped by category, with a name
      filter; a cart where a second tap raises the quantity rather than adding a line; the
      customer is a walk-in or a member found by name or phone (`?member=` in the URL, so the
      member profile's "خرید از بوفه" opens the till with them chosen). A walk-in pays the whole
      total; a member pays all, part or none of it, and the rest goes on their account
- [x] Products and categories on one screen (`/cafe/menu`), both roles: add, rename, موجود /
      ناموجود, delete a category, edit a product with its `Version`. A product that is switched on
      in a switched-off category says why the till will not offer it
- [x] Order history (`/cafe/orders`) with a Jalali from/to range in the URL; member profile
      purchases tab. Rows offer only what the API would accept: a payment while something is owed
      on a live order (settling an order on account — decided with the developer, since 7.2 built
      the endpoint and no screen reached it) and a cancellation with a required reason, warning
      that whatever was paid goes back the way it came
- [x] Tests: the till asks only for sellable products; a walk-in sends the whole total; a member
      with the amount cleared sends no payment; more than the total is refused before sending;
      a backwards date range asks the API nothing; a cancelled order offers no actions

Done when: the front desk can ring up, settle, cancel and look back over cafe sales, and shape the
menu, without leaving the browser. Closed 2026-09-26: 987 backend tests and 489 frontend tests
green, zero warnings (the build's chunk-size note predates this task, see LEARNING 2.4). Left for
its own task: the payment form is now copied three times (subscription, هوازی charge, cafe order)
with only the endpoint differing — the point at which `lib/money.ts` was extracted for the same
reason.

#### 7.4 follow-up — the cafe on the "currently inside" board (asked by the developer, 1405/07/04)
- [x] A بوفه column beside هوازی: purchases go on the member's account, tied to the open visit
      (`CafeOrder.AttendanceId`: nullable, foreign key, check constraint), in a dialog so the row
      stays one line
- [x] Check-out lists what the visit bought, and the debt by source: plan, هوازی, cafe
- [x] `GET /api/cafe/orders?attendanceId=`; the board's rows carry their visit's standing orders,
      batched per page like the service charges
- [x] A failure with an empty body (an API older than the route answers 405) is no longer shown as
      "the server could not be reached"
- [x] A page that fails while rendering shows a Persian message inside the frame (`PageError`)
      instead of React Router's screen replacing the whole app; the board reads a row without
      `cafeOrders` (an older API) as "bought nothing"
- [x] Tests: the visit must be open and the member's own; the board shows standing orders only;
      the list filters by visit; the board sends `attendanceId` and no payment; check-out shows
      the purchases and the three sources

Closed 2026-09-26: 995 backend tests and 500 frontend tests green, zero warnings.

#### 7.4 follow-up — saying "saved" at the desk (asked by the developer, 1405/07/04)
- [x] Adding a cafe purchase on the board ends on a success step listing what the server saved:
      each line with quantity and price, and the total (`DialogSuccess`, the same shape check-in
      and check-out already used)
- [x] Every هوازی form (record, change amount, payment, void) ends on a success step too; one
      dialog serves every state of the charge, so the step survives the refetch behind it
- [x] Shorter board buttons: «خرید بوفه» and «مبلغ هوازی» (the word «افزودن» dropped)
- [x] Tests: the cafe step lists the saved lines and closes; the هوازی step shows the amount and
      survives the charge appearing behind it; a void says so

The "unexpected error" on the order history and in the check-out box was not a code bug: an API
started before those routes existed was still holding ports 5134/7134, which also made every new
`dotnet run` fail with "address already in use". Closed 2026-09-26: 501 frontend tests green,
lint and type check clean; no backend change.

### 7.5 Settle a member's debt in one step (تسویه یکجا) (asked by the developer, 1405/07/04)
A single visit, هوازی and a cafe purchase are three items, each with its own payment form.
BUSINESS_RULES.md §5 *Settling several items at once*.
- [x] `SettlementAllocator` (Domain): spreads one amount over the ticked items, cafe → هوازی →
      subscription, oldest first within a kind; refuses more than their total
- [x] `POST /api/members/{memberId}/settlements`, both roles: under the member lock, re-reads the
      debt, refuses with `Settlements.DebtChanged` if any ticked item's outstanding differs from
      what the desk sent, then one `Payment` per item in one transaction
- [x] «تسویه یکجا» in the check-out box and on the member profile's debt card: items ticked, the
      amount filled with their total, one method, a success step listing what each item received
- [x] Tests: allocation order and partial amounts (domain); full and partial settlement, a stale
      item, an unknown or foreign item, overpayment, and two settlements racing (integration); the
      form's ticks, amount and success step (frontend)

Closed 2026-09-26: 1017 backend tests and 510 frontend tests green, zero warnings (the build's
chunk-size note predates this task). Two choices are Claude's and wait for review
(BUSINESS_RULES.md §5): oldest first within one kind, and no `SettlementId` tying the rows of one
settlement together. The second was reviewed and reversed in 6.5.26.

---

## Phase 8 — Expenses

### 8.1 Expenses API
- [x] ExpenseCategory table with seed data (Persian display names): eight rows written by the
      migration (`HasData`, fixed ids), added to and renamed by the Owner, never deleted or
      switched off (BUSINESS_RULES.md §9, details decided with the developer 1405/07/05)
- [x] Expense entity; register, edit, void (Owner): `POST /api/expenses`, `PUT /api/expenses/{id}`
      with `Version`, `POST /api/expenses/{id}/void` with a required reason. Not dated after the
      gym's today; a voided expense is final
- [x] `GET /api/expenses?from&to&categoryId&includeVoided`, newest first, with `TotalAmount` over
      every matching row, voided ones left out; `GET /api/expenses/{id}`; categories at
      `/api/expenses/categories`. Owner only, reading included
- [x] Tests: voided expenses excluded from totals; the total covers every page; inclusive date
      range; staff refused everywhere; stale `Version`; editing or voiding a voided expense is 422;
      four parallel voids leave one; an edit is audited; the migration seeds the eight categories

Done when: the Owner can write down, correct and void what the gym spends, and ask what went out
in a date range. Closed 2026-09-27: 1183 backend tests and 550 frontend tests green, zero
warnings. The test fixture now restores migration-seeded rows after each Respawn reset
(docs/ARCHITECTURE.md). Chosen by Claude and open to review: voided expenses are listed by default
(marked), as the cafe's order history does; the total never counts them.

### 8.2 UI: expenses
- [x] `/expenses`, Owner only (route behind `RequireRole`, nav item hidden from staff): list
      newest first with a Jalali from/to range and a category filter, all in the URL; voided rows
      marked with when and why, and offering no actions
- [x] The API's `TotalAmount` above the table: every page the filter matches, voided ones left
      out, and the page says so
- [x] Record and edit through one form (`MoneyField`, category, Jalali date defaulting to today,
      description, optional reference); edit sends its `Version`. Void with a required reason,
      warning that a voided expense is final
- [x] Categories on the same page (decided with the developer 1405/07/05, since 8.1 built the
      endpoints and no screen reached them): add and rename with `Version`; no delete, no switch
- [x] Tests: staff see no menu item and no list; the total and voided rows; filters sent as
      `From`/`To`/`CategoryId`; a backwards range asks the API nothing; a new expense sends decimal
      text and today; a future date, zero amount and missing description are refused before
      sending; an edit sends its version and shows a concurrent change; void needs a reason; a
      taken category name lands under the box; a rename sends its version

Done when: the Owner can write down, correct, void and look back over what the gym spends, and
shape the category list, without leaving the browser. Closed 2026-09-27: 1183 backend tests and 576
frontend tests green, zero warnings (the build's chunk-size note predates this task). `dateFromParams` moved from the cafe's order history to `lib/searchParams.ts` on its
second caller.

---

## Phase 9 — Dashboard and Reports

Planned with the developer on 1405/07/12 (2026-10-04). The dashboard is the Owner's: summary cards
compared with the range before, a «نیاز به اقدام» panel (plans ending this week with no renewal,
members who left in the last 30 days, members with a live plan who stopped coming, old debts,
cheques coming due), and charts (revenue by source per day with expenses, the cash drawer, expenses
by category, cafe gross profit, renewal rate, new members per month, attendance by weekday and hour,
top cafe products). Decided the same day: guests' money is revenue but guests are not attendance;
sales are shown beside money received; "running out" uses the board's thresholds (3 sessions, 5
days); a range is at most a year; the Owner sees money by staff member.

### 9.1 Financial reports API
BUSINESS_RULES.md §12 *Financial report*, *Receivables*.
- [x] Date range handling in the gym's time zone: required, inclusive, at most 366 days
- [x] `GET /api/reports/financial?from&to` (Owner): revenue by source (single-session apart from
      membership) and by method and by staff member; sales of the range; expenses by category; net
      profit; cafe gross profit; the same for the range before; day by day
- [x] `GET /api/reports/receivables` (Owner): what is owed now, by age
- [x] Indexes for report queries: `payments.paid_at`, `expenses.expense_date`,
      `subscriptions.created_at`, `service_charges.charged_on` and `cafe_orders.ordered_on` already
      exist; checked, nothing to add unless a query plan says otherwise
- [x] Tests: by source with single-session apart, by method in the desk's order, by staff
      member; a payment either side of the gym's midnight; voided expenses left out; net and
      cafe gross profit; the previous range; every day listed; sales beside revenue; a range
      missing, backwards or over 366 days; Staff refused; receivables by age at each edge and equal
      to the history's «مانده»

Closed 2026-10-04: 1528 backend tests and 785 frontend tests green, zero warnings, lint and
production build clean. No migration: the indexes were already there. `ExpenseCategory.CafePurchasingId`
now names the seeded «خرید بوفه» id in Domain, and the seed uses it (same Guid, so no migration).
Next: **9.2 Operational reports API**, in its own session.

### 9.2 Operational reports API
BUSINESS_RULES.md §12 *Operational reports*, *Needs attention*. Decided with the developer on
1405/07/12: "ending this week" uses the board's thresholds (3 sessions, 5 days); "no visit for a
while" is 10 days; a plan is renewed by a plan sold within 30 days of its end; a new member is
counted on their first membership plan's sale.
- [x] `GET /api/reports/attendance?from&to`: members' check-ins per day and by weekday × hour,
      the range before, distinct members
- [x] `GET /api/reports/subscriptions`: active, frozen, expiring soon, low-session plans today
- [x] `GET /api/reports/cafe-products?from&to`: the top 10 by quantity
- [x] `GET /api/reports/needs-attention`: running out with no renewal, left in the last 30 days,
      a live plan and no visit for 10 days, old debts (members, plus one figure for walk-ins and
      guests)
- [x] `GET /api/reports/members?from&to`: ended, renewed and waiting plans and new members, day by
      day (the dashboard groups them into Jalali months)
- [x] The range rules shared by every report (`ReportRangeValidator`); the thresholds named once
      (`ReportThresholds`)
- [x] Tests: each threshold at its edge; renewed, frozen, single-visit, inactive and cancelled
      cases left out; a visit either side of the gym's midnight; guests and cancelled check-ins
      not counted; renewal on day 30 and 31 and waiting; first plan after a cancelled one; top 10
      and cancelled orders; old debts equal to the receivables' oldest age; Staff refused; bad
      ranges refused

Closed 2026-10-04: 1555 backend tests (27 new) and 785 frontend tests green, zero warnings, lint
and production build clean. No migration and no new error code. `SaleRow` carries the buyer's
`MemberId` now, for the old-debt list. Pending review: the top 10 by quantity, "waiting" plans left
out of the renewal rate, and deactivated members kept in the old-debt list.
Next: **9.3 UI: dashboard**, in its own session.

### 9.3 UI: dashboard
BUSINESS_RULES.md §12 *Dashboard*. Decided with the developer on 1405/07/12: the presets end today
(«ماه قبل» is the whole month), the page opens on this month, time runs right to left in the
charts, and a card shows the figure before instead of a percent when the range before had nothing
or a loss.
- [x] `/dashboard`, Owner only, with its menu item «داشبورد»
- [x] Summary cards with the change since the range before: net revenue, expenses, net profit,
      sales, the cash drawer, cafe gross profit, visits; new members and the renewal rate
- [x] Today: plans active, frozen, ending soon, low on sessions; receivables by age
- [x] «نیاز به اقدام»: the four lists, each name linked to the profile, plus what walk-ins and
      guests owe; cheques wait for 9.4
- [x] Charts (Recharts 3 and its `react-is` peer): revenue and expenses by day (by Jalali month past
      62 days), new members and renewal rate by Jalali month; bar lists in HTML for revenue by
      source and by method, expenses by category and the top 10 cafe products; the weekday × hour
      table; money by staff member
- [x] Jalali range presets (today, this week, this Jalali month, last month, this year, custom),
      kept in the URL
- [x] Tests: each preset at its edges (Saturday, Friday, Farvardin, a leap Esfand, Nowruz), 366
      and 367 days, months either side of the 1st and of Nowruz, percent change from zero and from
      a loss, renewal rate with waiting plans; the page's requests, presets, refused ranges, cards,
      lists and Staff refused

Closed 2026-10-04: 1555 backend tests and 835 frontend tests (50 new) green, lint and production
build pass. No backend change, no migration. The dashboard is its own chunk (388 kB, Recharts
inside), so the desk screens do not download it. The build's "chunk larger than 500 kB" warning
for the main chunk (942 kB) was already there before this task: splitting the other pages by
route is left for a housekeeping task, not hidden by raising the limit.
Next: **9.4 Cheque reminders**, rules first, in its own session.

#### 9.3 follow-up: plans sold on the dashboard (asked by the developer, 1405/07/13)
Plans sold matter more to the Owner than new members. BUSINESS_RULES.md §12 *Financial report*,
*Dashboard*.
- [x] The financial report's `bySource` rows carry `sold`: how many of each were sold in the range,
      by the sale's own day, cancelled and voided left out (the rule «فروش» follows)
- [x] «درآمد به تفکیک منبع» lists the cafe above فروشگاه, and the plan and single-visit bars say
      how many were sold («۱۲ پلن فروخته شد»), inside the bar or just past its tip
- [x] New members explained as "members whose first membership plan was sold in this range / month"
- [x] Tests: plans and single visits counted apart, cancelled left out, a plan sold the day before
      and paid today counted in the range before only; the page's order, counts and wording

Closed 2026-10-05: 1690 backend tests and 887 frontend tests green, lint and build pass (the
known main-chunk size warning only). No migration, no new error code. The dashboard test file now
loads the lazy page once before its tests: its first test had run out of time on a busy machine.

#### 9.3 follow-up: a livelier dashboard (asked by the developer, 1405/07/14)
The dashboard read as black and white, the top most of all. Look only: the same figures, rules and
tests.
- [x] A coloured banner at the top: greeting, today's date, the range in words, the presets as pills
- [x] Each card, list and chart has its own accent and icon (`--tone-*` tokens with dark variants,
      `tone-soft` / `tone-ink` / `tone-solid` / `tone-bar` utilities); the change since the range
      before is a badge, still arrow + word + colour
- [x] Receivables in one card with a bar split by age; the renewal rate with a progress bar
- [x] «نیاز به اقدام»: a coloured edge, count badge and initials per list; an overdue cheque tinted
- [x] Charts: rounded gradient bars on a track; skeleton cards while the figures load
- [x] A loss is shown with its minus sign instead of «—» (`formatMoney` took no negatives); the
      profit cards are green above zero and red below
- [x] The banner is green, with the gym's logo (cut from a photo of its wall, white on
      transparency); a photo of the gym's athlete was tried and taken out, and the greeting and
      date line removed
- [x] «فروش» leaves فروشگاه and آنالیز out, and is named «فروش (به غیر از آنالیز و فروشگاه)»
      (BUSINESS_RULES.md §12 *Financial report*); their «sold» counts and the history's totals
      keep them
- [x] «سود خالص» = revenue without فروشگاه and آنالیز − every expense (§12); the revenue card is
      «درآمد ناخالص» and still counts every payment; «سود ناخالص بوفه» is «سود بوفه»
- [x] Cards «خرید پلن» and «تک‌جلسه‌ای»: the money received for each, compared with the range
      before, with how many were sold underneath
- [x] «نرخ تبدیل تک‌جلسه‌ای به پلن» (§12 *Operational reports*): new people only, each once, a plan
      within 30 days, those still waiting left out; `trials`, `trialsConverted`, `trialsWaiting`
      on the members report
- [x] «فروش» first, with «پرداخت‌شده» and «نسیه» in the card's empty corner (`salesPaid`,
      `salesOwed`); «درآمد ناخالص» and «صندوق نقدی» taken off
- [x] «دریافتی» for the nightly drawer check: card, transfer, cash, without فروشگاه and آنالیز
      (`receivedByMethod`); «دریافتی آنالیز و فروشگاه» apart (`shopAndAnalysisByMethod`)
- [x] «خرید پلن» and «تک‌جلسه‌ای» by the day of the sale (`soldAmount`): a single visit sold
      days before and paid today no longer shows as today's
- [x] «خرید پلن» and «تک‌جلسه‌ای» list «پرداخت‌شده» and «نسیه» like «فروش» (`soldPaid`, `soldOwed`)
- [x] «نرخ تمدید» in plain words: a sentence for what it measures, and «تمدید کردند»,
      «تمدید نکردند», «در انتظار» in its corner
- [x] «دریافتی بوفه» after «دریافتی آنالیز و فروشگاه»: the cafe's net money of the range, one
      figure without the methods (`bySource` Cafe `money.net`, no API change)
- [x] «دریافتی هوازی» after «دریافتی بوفه», the same card for هوازی (`bySource` Cardio)
- [x] «خرید پلن» and «تک‌جلسه‌ای» renamed «دریافتی پلن» and «دریافتی تک‌جلسه‌ای», after
      «دریافتی هوازی»; «نسیه» is «مانده» on the dashboard
- [x] «سود بوفه» removed, from the page and from the report (`cafeGrossProfit`; API types
      regenerated)

#### 9.3 follow-up: the plain dashboard for the handover (asked by the developer, 1405/07/14)
The dashboard goes to the Owner in its first, plain black-and-white look. The coloured design is
kept, not thrown away: it comes back in Phase 13.2 as it is, not redesigned.
- [x] Git tag `dashboard-colour-v1` on `1d08ce2`, pushed; the design and how to bring it back in
      `docs/design/dashboard-colour.md`
- [x] Plain again: no banner or logo, no tones, icons, progress bars or skeletons; the receivables
      as four cards; the chart, list and picker components as before the colour commit
- [x] Kept: every card, figure and text of the follow-ups above, the breakdown lines beside the
      figure, a profit green and a loss red with its minus sign (§12)
- [x] The breakdown takes the card's second half instead of a fixed 160px: «پرداخت‌شده» ran out of
      the sales card; a figure too wide for its line now drops under its label (checked with
      12 billion on 245px cards)
- [x] «داشبورد» and «چک و قسط» first reach the server in the release of 1405/07/14: the menu marks
      both «جدید» through 1405/07/15 (`newUntil` on the menu item, against `gymToday()`), so the
      Owner finds them without being told; from 1405/07/16 the mark is gone by itself
- [x] Released in `20261006-0505-73e6c33` (previous `20261004-0511-2793a16`), with everything since
      the last release: 6.5.33, 9.1 to 9.4 and their follow-ups. Before it: the full suite green
      (109 domain, 1590 integration, 926 frontend tests, zero warnings), `./backup.sh run`
      (`gym-20261006-050350.dump`, also copied to `D:\gymbackups`), the server checked at
      `AllowGuestServiceCharges` with no `cheques` table. Migrations `AddCheques` then
      `AddPayables` (which drops the never-used `cheques` and adds a nullable `payable_id` to
      `expenses`): no existing row touched. After it: the panel and `/health` answer 200 and the
      live bundle carries the «جدید» date

### 9.4 Cheque reminders (یادآور چک) (asked by the developer, 1405/07/12)
The gym pays for equipment with dated cheques. A cheque is not an expense in the system: on its
date the Owner records the expense by hand, in that month (§9). The system only reminds.
**Members never pay by cheque**, and no payment method changes.
Decided with the developer on 1405/07/12–13: amount, date, payee and description, all required (no
cheque number, no bank); 7 days before the date, one fixed number; the Owner marks «پاس شد», only
on or after the date, and an unmarked cheque past its date stays on the dashboard; edited while
pending, cancelled with a reason, both final, never deleted; Owner only; who gets the SMS is
decided in Phase 10.
- [x] Rules first: BUSINESS_RULES.md §9 *Cheques*, §12 *Needs attention* (cheques coming due) and a
      §1 row
- [x] `Cheque` entity (Domain) and the `cheques` table: check constraints for the amount, payee,
      description, the pass and cancel fields and never both, `xmin`, an index on `due_date`.
      Migration `AddCheques` adds the table only
- [x] `/api/cheques` (Owner): list by status with the pending total, get, register, edit (with
      `version`), `pass`, `cancel`; no DELETE
- [x] `GET /api/reports/needs-attention` gains `chequesDue` (`ReportThresholds.ChequeDueWithinDays`)
- [x] `/cheques` «چک‌ها», Owner menu only: status tabs in the URL, the pending total, add and edit
      forms (`MoneyField`, Jalali picker), «پاس شد» with an in-page confirmation that points to the
      expenses, cancel with a reason; «چک‌های نزدیک سررسید» on the dashboard
- [x] Tests: every field and limit, pass on the date and not the day before, pass and cancel final,
      reason required (domain); register, edit, stale version, pass, cancel, pass racing cancel,
      list order and totals, Staff refused, no DELETE, the database constraints, the dashboard list
      at day 7 and 8 with overdue, passed and cancelled cases (integration); the page, its forms,
      tabs, menu and the dashboard list (frontend)
- [x] The SMS itself needs Phase 10's `ISmsSender`; until then the reminder is on the dashboard only.
      Decided on 1405/07/14: it goes to the Owner's number, one SMS per cheque or instalment
      (BUSINESS_RULES.md §10); built in 10.3

Closed 2026-10-05: 1632 backend tests (77 new: 32 domain, 45 integration) and 870 frontend tests
(35 new) green, zero warnings, lint and production build pass. Migration `AddCheques` adds one new
table and touches no existing row: it is safe over the real data, and the release still starts with
`./backup.sh run`.

#### 9.4 follow-up: cheques and instalments (چک و قسط) (asked by the developer, 1405/07/13)
The developer changed the rule after 9.4 was committed and before it was released: a cheque **is**
an expense, and the system records it on payment; instalments join the same page. Decided with the
developer on 1405/07/13: the expense category is chosen on the form; the expense is dated the day
it is marked paid; each instalment is entered on its own like a cheque, with «قسط n از N» (both
required, N at most 360); an instalment can be paid before its date, a cheque cannot; one shared
list with a kind filter and the pending total split by kind; a payment marked by mistake goes back
to pending with a reason, which voids its expense, and that expense is locked on the expenses page.
- [x] Rules first: BUSINESS_RULES.md §9 *Cheques and instalments* (replaces *Cheques*), the
      expenses' lock, §12 *Cheques and instalments coming due*, §0 and §1 rows
- [x] `Cheque` renamed `Payable` with `Kind` (Cheque | Installment), `CategoryId`,
      `InstallmentNumber`/`InstallmentCount`; `MarkPaid` returns the expense, `RevertToPending`
      voids it; `Expense.PayableId`, refused edit and void when set (`Expenses.LinkedToPayable`)
- [x] `payables` table: check constraints for the kind, the instalment numbers by kind, the paid
      and cancelled fields; FK to the expense category; `expenses.payable_id` with a partial unique
      index (one standing expense per payment). Migration `AddPayables` drops the empty `cheques`
      table from `AddCheques` (never released, so no row anywhere to carry) and adds the new table
      and one nullable column on `expenses`
- [x] `/api/payables` (Owner): list by status and kind with the pending totals, get, register,
      edit, `pay`, `revert`, `cancel`; `/api/cheques` is gone. `needs-attention` sends `payablesDue`
- [x] `/payables` «چک و قسط», Owner menu: kind and status filters in the URL, the totals, the form
      with kind, category and «قسط n از N», «پاس شد»/«پرداخت شد», «برگشت به در انتظار», cancel;
      «چک و قسط نزدیک سررسید» on the dashboard; «از چک و قسط» on the expenses page, without edit
      or void
- [x] Tests: the instalment numbers, paying an instalment early and a cheque not, the expense
      written and its date, revert and pay again, the expense's lock (domain); pay writing the
      expense, racing pays, revert voiding it, the expense endpoints refusing it, list by kind and
      the split totals, the dashboard with an instalment, the new check constraints and the partial
      unique index (integration); the page, both forms, revert, the kind filter, the expenses badge
      and the dashboard list (frontend)

Closed 2026-10-05: 1689 backend tests (521 domain, 1168 integration) and 885 frontend tests green,
zero warnings, lint and production build pass. Migration `AddPayables` touches no existing row of
the real data (`cheques` was never released, and the new `expenses` column is nullable); the
release still starts with `./backup.sh run`.

#### Follow-up: every date chosen like a birth date (asked by the developer, 1405/07/13)
Every date field now works like the birth date at registration: three dropdowns (day, month by
name, year) instead of the typed box with a calendar. Decided with the developer on 1405/07/13: the
years run from three years after the current one back to ۱۴۰۴; each form keeps the starting value
it already had.
- [x] Rules first: BUSINESS_RULES.md §13 (every date in three dropdowns; the two year ranges)
- [x] `FormField.tsx`: one `DropdownDateField`; `JalaliDateField` (۱۴۰۴ to three years ahead, with
      «پاک کردن») and `BirthDateField` (۱۳۲۰ to ۱۴۰۰) wrap it. Used by the cheque and instalment
      form, the expense form, and the date filters of expenses, cafe orders, history and the
      dashboard's range
- [x] Removed what only the typed box needed: `react-multi-date-picker`, `react-date-object`, the
      calendar's CSS, and `toIsoDate`, `withDateSlashes` and `toJalaliInput` in `format.ts`
- [x] Tests: the field's year range, clear button and error wiring; `jalaliToIso` and
      `jalaliPartsOf` take over the conversion tests; page tests choose dates through
      `test/jalaliDate.ts` (renamed from `birthDate.ts`)

Closed 2026-10-05: frontend only, no API or database change. 843 frontend tests green (885
before: the typed box's and the removed helpers' tests went with them), lint and production build pass.

#### Follow-up: the date filters keep the calendar (asked by the developer, 1405/07/13)
After trying the dropdowns, the developer found them slow for filters and asked for the previous
field back there; the cheque, instalment and expense forms keep the dropdowns.
- [x] Rules first: BUSINESS_RULES.md §13, a filter's date as the exception
- [x] `JalaliCalendarField` in `FormField.tsx`: the previous typed box with a Persian calendar,
      restored as it was; used by «از تاریخ» and «تا تاریخ» on the history, expenses and cafe
      orders pages and in the dashboard's custom range
- [x] Restored `react-multi-date-picker`, `react-date-object`, the calendar's CSS, and `toIsoDate`,
      `withDateSlashes`, `toJalaliInput` in `format.ts`, with their tests
- [x] Housekeeping: 13 files that had missed Prettier formatted, so CI's `format:check` passes;
      CLAUDE.md now says to run it before a frontend commit

Closed 2026-10-05: frontend only. 896 frontend tests green, lint, `format:check` and production build pass.

#### Follow-up: the header alert for cheques and instalments (asked by the developer, 1405/07/14)
The dashboard's 7-day list is only seen when the dashboard is opened. The developer asked for an
alert in the header, on every page, once a payment is 5 days away. Decided with the developer on
1405/07/14: 5 days, today included; past their date included, in red; in the middle of the top bar.
- [x] Rules first: BUSINESS_RULES.md §9 *Cheques and instalments*, *The header alert*
- [x] `GET /api/payables/due-soon` (Owner): pending ones dated within 5 days or past their date,
      the earliest first, each with `daysLeft` from the gym's today (`ListPayablesDueSoonHandler`)
- [x] `PayablesDueAlert` in the header for the Owner: the nearest one, its days left and the count
      of the others; a dialog with every one and a link to «چک و قسط». Asks again every 5 minutes
      and on window focus; refreshed by every payable change
- [x] Tests: the 5-day edge, past their date, paid and cancelled left out, empty, the kind's name,
      Staff refused (integration); the pill, the count, red when overdue, the dialog, nothing when
      empty, Staff never asking (frontend)

Closed 2026-10-06: 1694 backend tests (521 domain, 1173 integration) and 902 frontend tests green,
zero warnings, lint, `format:check` and production build pass. No migration; a new read-only
endpoint only.

---

## Phase 10 — SMS Notifications

Decided with the developer on 1405/07/14 (2026-10-06), BUSINESS_RULES.md §10: four kinds
(subscription running out, few sessions left, birthday for every member, each cheque and instalment
to the Owner); the numbers and send times on an Owner-only settings page that starts empty and off,
separate from the desk's; Kavenegar's template method; the developer's Kavenegar account until
release, the Owner's after. Still open: §0.

### 10.1 Notification model and sender
- [x] `ISmsSender`, template-first: a template name plus named values (`token`, `token2`,
      `token3`, `token10`, `token20`), not "send this string" (§10 *Sending*). It answers one of five
      outcomes (`SmsSendResult`) and never throws for a failed send
- [x] `SmsTokens` (Domain): Kavenegar's limits checked when it is built (`%token` required, no space,
      5 or 8 spaces, 100 characters); `SmsTokens.Fit` cuts a long name or payee short (decided with
      the developer: simply cut)
- [x] `FakeSmsSender`, which only logs (the template and the number's last 4 digits); `Sms:Provider`
      chooses it, `Fake` when missing, an unknown name stops startup; the test host forces it
- [x] `Notification` entity: kind, recipient, status (`Pending`, `Sent`, `Failed`, `Unknown`),
      attempts, the provider's message id, cost (Rial), delivery, the template and its values (for
      the resend in 10.5); a unique index for each kind (per subscription and kind, per member and
      Jalali year, per cheque or instalment); check constraints for the event's ids per kind,
      "sent has the provider's id" and "delivery only when sent"; `xmin`
- [x] `docs/sms-templates.md`: the wording, agreed with the developer on 1405/07/14 («باشگاه
      پاسارگاد»; the end date, not the days left; two birthday templates, the day itself and
      «پیشاپیش»), their blanks and their part count

Closed 2026-10-06: 1768 backend tests (562 domain, 1206 integration; 69 new: 41 domain, 28
integration) and 926 frontend tests green, zero warnings, lint and `format:check` pass. Migration
`AddNotifications` adds one new table only; nothing sends yet (no job until 10.3).

### 10.2 SMS settings (تنظیمات پیامک)
- [x] One settings row: the on/off switches, numbers, send times, template names and the Owner's
      number; check constraints for every range and for "on means filled"; `xmin`
- [x] `GET`/`PUT /api/sms/settings` (Owner), audited; `Sms.SettingsIncomplete` and the range errors
- [x] The page «تنظیمات پیامک», Owner menu only: starts empty, everything off; a kind turns on only
      when it is filled
- [x] Rules first: BUSINESS_RULES.md §10, decided with the developer on 1405/07/14: a send time is on a
      quarter hour (08:00 to 22:00, both included); a kind that is off may be left or made empty
- [x] Tests: every range edge, the send window and quarters, template names, on means filled, the
      Owner's number for cheques (domain); get, save, Staff refused, stale version, two saves at once,
      the number normalized and refused, the audit row, each field error, every check constraint
      (integration); the page, the locked switches, the time boxes, saving and every refusal (frontend)

Closed 2026-10-06: 1869 backend tests (618 domain, 1251 integration; 101 new: 56 domain, 45
integration) and 950 frontend tests (24 new) green, zero warnings, lint, `format:check` and production
build pass. Migration `AddSmsSettings` adds one new table and its one row, everything empty and off;
no existing row is touched, and the release still starts with `./backup.sh run`. Nothing sends yet
(the jobs are 10.3).

### 10.3 The daily jobs
Decided with the developer on 1405/07/14 (BUSINESS_RULES.md §0 and §10 *The daily runs*): 3 tries,
waiting 1 minute then 5; a missed run is made the same day before 22:00; the birthday works as a
window (tomorrow to N days ahead, or the day itself for 0); a cheque whose date changes gets no
second SMS; a row a stopped run left `Pending` becomes `Unknown`.
- [x] Rules first: BUSINESS_RULES.md §0 (the three settings decided) and §10 (the birthday window,
      *The daily runs*)
- [x] One job per kind at its own send time, read from the settings (a change of time applies from
      the next run), nothing outside 08:00–22:00: `SendDailySmsHandler`, run by `DailySmsJob` as the
      Hangfire recurring jobs `sms-<Kind>`; `ISmsRunSchedule` moves or removes them when the settings
      page is saved; `[DisableConcurrentExecution]` keeps any two runs apart
- [x] Who gets what (§10 *The four kinds*): renewed members left out, birthday by the Jalali day
      for every member, one SMS per cheque and instalment (`SmsAudience`, `SmsCandidates`); the
      blanks written as the app shows them (`SmsValues`, `JalaliCalendar` on .NET's `PersianCalendar`)
- [x] Retry with backoff up to `Sms:MaxAttempts` (`Sms:RetryDelays`, `SmsRetrySchedule`), in rounds
      after the others; `Failed` at once for the codes that will not pass; `Unknown` never retried;
      credit used up stops the run; a leftover `Pending` row becomes `Unknown` (`MarkInterrupted`)
- [x] Tests: running a job twice sends nothing twice; each kind's edges (renewed, frozen,
      single-session, deactivated, 30 Esfand, paid and cancelled cheques); a setting changed between
      runs; every outcome, the rounds, the wait on the clock, the 22:00 limit, credit used up mid-run
      and during retries, the leftover row; the real Hangfire schedule; the settings save moving the runs

Closed 2026-10-06: 1991 backend tests (696 domain, 1295 integration; 122 new: 78 domain, 44
integration) green, zero warnings. Backend only: no endpoint shape changed, so the frontend and
`schema.d.ts` are untouched. No migration. The runs exist only once the Owner saves the settings page
with a kind on, and everything starts off, so a release sends nothing by itself; it still starts with
`./backup.sh run`.

### 10.4 Kavenegar
Decided with the developer on 1405/07/15 (2026-10-07): nothing may really be sent yet, since the
local database holds made-up numbers that may belong to real people; the developer has no API key
yet, and has not asked Kavenegar's support about the birthday template (§0 stays open).
- [x] `KavenegarSmsSender` (`verify/lookup`); the API key in user secrets locally and
      `Sms__Kavenegar__ApiKey` on the server, never in git. `Sms:Provider` stays `Fake` in
      appsettings.json; Kavenegar with no key stops the app at startup
- [x] Kavenegar's codes mapped to the outcomes of `SmsSendResult` (the blanks' limits are already
      checked by `SmsTokens`, task 10.1): 409 retry, 418 credit, any other code `Failed`; no
      connection is a retry, a request that left with no usable answer is `Unknown`
- [x] Cost kept with each message (already in 10.3's run); delivery asked for once a night at 23:30
      (`CheckSmsDeliveryHandler`, Hangfire job `notifications-delivery-check`, §10); the remaining
      credit (`account/info`, `GET /api/sms/credit`, a line on the settings page, «حالت آزمایشی» with
      the fake provider)
- [x] `Sms:AllowedReceptors`: in every environment but Production, real sending only to the listed
      numbers (`AllowListSmsSender`), and none when the list is empty; Production refuses a list
- [x] The API key never in the logs: the HTTP client's own loggers removed (`RemoveAllLoggers`), with
      a test that fails without it
- [x] Free text from the gym's dedicated line instead of templates (1405/07/16, 2026-10-08):
      Kavenegar refused every template because the gym's site was not up yet, so a line is being
      bought (not yet on 1405/07/17) and its support said to send with `sms/send`. Decided with the developer: the wording fixed in
      the code (`SmsText`, `docs/sms-texts.md`), the line's number in `Sms:Kavenegar:Sender`
      (configuration, not the settings page). `ISmsSender.SendAsync(SmsMessage(Receptor, Text))`;
      `Notification.Text` replaces the template name and the five values; the settings page loses
      the template name; the birthday text is picked by the date (the day itself or «پیشاپیش»); a
      long name or payee is still cut short. Kavenegar with no line, or one that is not digits, stops
      the app at startup. Codes named in §10 now: 411, 412, 413, 422 (424, 426 and 431 were the
      template method's). Migration `SendSmsAsText`: every message already written gets its text from
      its kind and values, then the old columns go; a kind that is on stays on. 2120 backend tests
      (695 domain, 1425 integration) and 987 frontend tests green, zero warnings, lint and
      `format:check` pass; the release still starts with `./backup.sh run`
- [x] A manual test with the developer's account and number. `account/info` checked on 1405/07/16
      (2026-10-08) with the developer's key: the settings page showed the account's 1,050,000 Rial as
      ۱۰۵٬۰۰۰ تومان. Still to do: the line's number in user secrets (`Sms:Kavenegar:Sender`; with
      `Sms:Provider` = Kavenegar the API does not start without it), then one message to the
      developer's own number through `Sms:AllowedReceptors`, with Kavenegar's Debug mode on (it
      accepts requests and sends nothing). Kavenegar's documentation could not be reached from the
      development machine, so the codes and statuses come from §10 and are checked in this test.
      First try, 1405/07/17 (2026-10-09), Debug mode off, from the developer's account with the only
      line it has, the shared international line `0018018949161`: Kavenegar answered **412** (the
      line not valid for the account), so nothing was sent and nothing charged. What it proved: the
      request with the key and the line reaches Kavenegar, 412 becomes `Failed` with its code and is
      not retried, and `Sms:AllowedReceptors` let only the developer's number through. Note for the
      repeat: on startup Hangfire makes the day's missed runs at once, for every kind the local
      settings page has on. Waits for the dedicated line (to be bought from 1405/07/18; it needs
      identity verification and a business licence), then the same test with that account's key
      and line. Second try the same evening, Debug off, with `2000660110` (the line in the sample
      code of Kavenegar's panel, not one the account owns): three resends from «پیامک‌ها», each one
      request and each answered **427**, which §10 did not name yet; nothing sent. The resend
      behaved as §10 says: one request per click, `Failed` with the code, never retried by itself.
      Kavenegar's documentation, reached on 1405/07/17: 427 is "this line needs an access level",
      as expected for a line the account does not own. The developer says the first line,
      `0018018949161`, shows as active in their panel, yet it got 412; the documentation's 407 says
      sending through international lines needs the server's IP in the account's security settings,
      so that may be the reason. Not looked into further: the test waits for the dedicated line.
      The dedicated line was bought on 1405/07/18 (2026-10-10); Kavenegar's registration of it may
      take about a week, then this test runs with that account's key and line.
      **Passed on 1405/07/26 (2026-10-18)**: Kavenegar registered the line `9981600378` (خدماتی,
      10 digits) on the same account, so the same key. Locally, `Sms:Kavenegar:Sender` set to it,
      `Sms:Provider` = Kavenegar, the master switch off first so Hangfire's missed runs made nothing
      («SMS or this kind is off»); the two `427` messages to the developer's number resent from
      «پیامک‌ها»: both `Sent`, with Kavenegar's message ids, 1,615 Rial each, and both reached the
      phone from `9981600378`, each followed by a line «لغو11» that Kavenegar added (next item).
      `notifications-delivery-check` triggered by hand from Hangfire: «asked about 2, 2 with a new
      delivery», both `Delivered`, so `sms/status` and its mapping work too
- [x] Kavenegar's opt-out line in the text (1405/07/26): every message from the line reached the
      phone ending in a line «لغو11», which Kavenegar adds anyway, so the system writes it itself
      (`SmsText.OptOut`, BUSINESS_RULES.md §10 *Sending*, `docs/sms-texts.md`) and the history holds
      what was sent; it shows the line on a line of its own. No migration: messages already written
      keep their text, and the server has none yet
- [x] Whether a member who blocked advertising SMS still gets the line's messages (§10 *Sending*):
      settled by the developer on 1405/07/18 — `sms/send` from the dedicated line reaches the gym's
      members with no limit and no block. No code change: a status 14 that still comes back shows
      in the delivery with its cost given back, as 10.4 built it
- [x] Kavenegar's codes and statuses checked against its documentation (1405/07/17, 2026-10-09; it
      could not be reached before). Decided with the developer: `451` (too many requests from the IP)
      may pass like `409`; status `13` becomes its own delivery, `Cancelled` («کاوه‌نگار لغو کرد»),
      instead of «به گوشی نرسید»; a blocked or cancelled message's cost becomes 0, since Kavenegar
      gives it back, and its delivery is final (`Notification.RecordDelivery`,
      `Notifications.DeliveryRefunded`, check `ck_notifications_refunded_has_no_cost`); the history
      says «هزینه برگشت داده شد». §10 names 401, 403, 407, 416, 420, 427, 429, 451 and 501 now, each
      with its Persian meaning on «پیامک‌ها». Migration `AddSmsDeliveryCancelled`: a blocked message
      recorded before costs 0 (carried forward, not refused). 2139 backend tests (704 domain, 1435
      integration) and 990 frontend tests green, zero warnings, lint, `format:check` and production
      build pass; the release still starts with `./backup.sh run`

### 10.5 SMS history and resend
Decided with the developer on 1405/07/16 (2026-10-08), BUSINESS_RULES.md §10 *The SMS history*,
*The credit warning* and *Resend*: exactly the same message (number, template, values); one request,
a failure that may pass is `Failed` at once; allowed while the switches are off, never outside
08:00–22:00; the warning while the latest `418` is newer than the latest message sent.
- [x] Rules first: BUSINESS_RULES.md §10, the four decisions above
- [x] `GET /api/sms/messages` (Owner): the latest first, filtered by date (the day it was written,
      Tehran), kind and status, paged, with the filter's cost in Toman (`ListSmsMessagesHandler`)
- [x] `POST /api/sms/messages/{id}/resend` (Owner): `Notification.PrepareResend` back to `Pending`,
      saved before the request like a run, the outcome recorded with the run's own methods
      (`ResendSmsHandler`); `Notifications.NotResendable`, `OutsideSendingHours`, `ChangedConcurrently`
- [x] The credit warning in `GET /api/sms/credit` (`creditUsedUp`), on both SMS pages
      (`SmsCreditLine`, moved out of the settings page)
- [x] The page «پیامک‌ها» (Owner menu, `/sms`): opens on the current Jalali month with its cost;
      each message with its kind, recipient, status, delivery, cost, Kavenegar's code in Persian,
      the template and its values; «ارسال دوباره» with a confirmation, which for `Unknown` warns it
      may have arrived
- [x] Tests: `PrepareResend` from every status (domain); the list's order, names, Tehran day edges,
      filters, the total across pages, the range error, Staff refused; each resend outcome, the
      number changed since, the switches off, the hours' edges, a second click while sending, two
      saves at once, a run starting mid-resend; the warning's cases (integration); the page, the
      filters keeping the month, the resend and its refusals, the warning, the menu (frontend)

Closed 2026-10-08: 2140 backend tests (715 domain, 1425 integration; 44 new: 8 domain, 36
integration) and 987 frontend tests (16 new) green, zero warnings, lint, `format:check` and production
build pass. No migration: the history reads the `notifications` table as 10.1 built it. A release
still starts with `./backup.sh run`.

### 10.6 Go live with the Owner's account
Every server step is proposed and confirmed first, with `./backup.sh run` before the release.
The code of 10.1 to 10.5 is on the server since `20261010-2323-3428fa7` (1405/07/18), with the
provider `Fake` and every kind off. Switching it on needs no release, but taking the menu's
«آزمایشی» mark off does (`smsTestBadge` in `AppShell.tsx`), so plan a small frontend release for
the same night.
**Waits for 10.7 to 10.13** (decided by the developer, 1405/07/26): no hurry, SMS goes live as one
complete version with every kind below, not the four kinds first.
- [ ] The account that holds the dedicated line charged (no templates to wait for since 1405/07/16;
      it has credit: the test of 1405/07/26 was paid from it)
- [x] `docker-compose.prod.yml` passes `Sms__Provider`, `Sms__Kavenegar__ApiKey` and
      `Sms__Kavenegar__Sender` to the API from `SMS_PROVIDER`, `SMS_KAVENEGAR_API_KEY` and
      `SMS_KAVENEGAR_SENDER`; left out of `.env`, the provider stays `Fake`, so a release sends
      nothing. `deploy/env.example` lists them (1405/07/17)
- [x] Its API key and the line's number in the server's `.env` (2026-10-20, 03:00, right after the
      release below; `.env.bak-20261020` kept beside it). Every switch was checked off first, read-only,
      so nothing could go out; `docker compose up -d` rebuilt only the API, healthy, and the header
      shows the credit. Whether the key is limited to the server's IP in Kavenegar is the
      developer's to check
- [x] The Owner fills in the settings page and turns on the kinds they want (done by 1405/08/03,
      2026-10-25, the developer said)
- [x] The menu's «آزمایشی» mark on «پیامک‌ها» and «تنظیمات پیامک» removed (1405/07/28), released
      with 10.7 to 10.15 as the SMS release
- [x] Released in `20261020-0246-099e551` (previous `20261016-1747-c6ff9ec`) on 2026-10-20 at
      02:46: 10.6's menu change and 10.7 to 10.15. Seven migrations, each only adding and off at
      the start (`AddSmsDailyReport`, `AddBirthdayVisit`, `AddSubscriptionReceipt`, `AddSmsWelcome`,
      `AddSmsDebtReminder`, `AddSmsAbsence`, `AddSmsBroadcast`), so a rollback to `c6ff9ec` leaves
      the new columns in place and is not harmless. Before it: `npm run e2e` passed, the README
      pictures retaken, `./backup.sh run` → `gym-20261020-023611.dump` (771 KB, after 712 KB the
      night before), copied to `D:\gymbackups` with the same size. The provider was `Fake` until
      the `.env` step above

### More SMS kinds (10.7 to 10.13)
Asked by the developer on 1405/07/26 (2026-10-18), after the line's first messages arrived. One task
each, in this order (10.7 first: the developer promised it to the Owner). What is common to all:
- Every kind has its row on «تنظیمات پیامک»: on/off, its numbers and a send time, starting empty
  and off like the first four (§10 *SMS settings*); the Owner turns any of them off at any time.
- Every text ends with «لغو11» (10.4). The wording is chosen by the developer and kept in
  `SmsText` and `docs/sms-texts.md`, except the broadcast (10.13), which the Owner writes.
- **Offers and discounts may be sent** (settled by the developer with Kavenegar on 1405/07/26): the
  members signed up in the gym's own customer club and were registered at the desk, so any
  message to them may go from the line. Goes into §10 *Sending* with the first of these tasks.
- Each task starts with its rules in BUSINESS_RULES.md §10 (rules first), and asks before
  inventing any of what is listed as open below.
- A migration only adds columns, off and empty, and new kinds: the server's real data is carried
  forward (CLAUDE.md).

#### 10.7 Daily report to the Owner (گزارش روزانه)
Decided: one SMS a day to the Owner with the date, the number of entries, the number of
subscriptions sold, and the day's whole takings (دخل): cash, card and bank transfer each on its own,
the cash line left out on a day with no cash.
Settled with the developer on 1405/07/27 (2026-10-19), BUSINESS_RULES.md §10 *The daily report*:
- [x] The money is the dashboard's «دریافتی» for the day: refunds taken off, old debts included,
      without فروشگاه, آنالیز and متفرقه; cash, card and transfer each on its line
- [x] Entries are the members' check-ins, cardio-only included, guests and cancelled ones left out
      (the dashboard's attendance); plans and single visits sold, each counted on its own
- [x] Sent for **the same day at 22:45**, fixed in the code; this kind's hours run until midnight
      (a retry, a missed run and a resend until 23:59), the other kinds keep 08:00–22:00. "After the
      last check-out" was considered and dropped (the system cannot know which one is the last)
- [x] Its own number on its row of the settings page, apart from the cheques'
      (`Sms.DailyReportPhoneInvalid` for a number that is not an Iranian mobile)
- [x] The wording (`docs/sms-texts.md`): the date without the year, amounts in thousands of Toman
      rounded to the nearest thousand (two SMS parts instead of three), no cash line on a day with
      no cash; a day with nothing is not sent
- [x] Rules, settings row, the run, tests, UI: `NotificationKind.DailyReport`, `DailyReportFigures`,
      `SmsText.ForDailyReport`, `DailyReportCandidate` (the figures from `GetFinancialReportHandler`
      and `GetAttendanceReportHandler` for one day, so the SMS says what the dashboard says),
      `SmsSettings.IsWithinSendingHours(kind, …)`, Hangfire job `sms-DailyReport` at `45 22 * * *`;
      migration `AddSmsDailyReport` (two columns on `sms_settings`, off and empty, `report_date` on
      `notifications` with the unique index `ix_notifications_one_daily_report_per_day`, the kind
      and event check constraints widened; no existing row is touched); the «گزارش روزانه» section
      on «تنظیمات پیامک» and its label on «پیامک‌ها»; the demo sends it at 22:45

Closed 2026-10-19: 2250 backend tests (739 domain, 1511 integration) and 1025 frontend tests green,
zero warnings, lint, `format:check` and production build pass. One migration, `AddSmsDailyReport`,
which only adds (the switch starts off, the numbers empty) and refuses no existing row. It goes out
with the SMS release (10.6), which still starts with `./backup.sh run`.

#### 10.8 Birthday: one text and a free visit (تولد و ورود رایگان)
Replaces the «Future — Free entry on the birthday» notes. Decided:
- One text instead of two, sent 1 to 7 days before the birthday (the days on the settings page, as
  now), telling the member that on their birthday the gym is free for them.
- On the birthday the visit uses **no session** of the plan, like a guest's; anything else (cafe,
  services such as cardio, desk sales) is paid as usual.
- A frozen member gets the SMS too. If they come, they are unfrozen as any frozen member who comes
  in (§4 *Freeze*).
Settled with the developer on 1405/07/27 (2026-10-19), BUSINESS_RULES.md §7 *Birthday visit* and §10:
- [x] 1–7 days only: never on the day itself, so the member can plan the visit; a 0 already saved
      becomes 1. Members greeted this year keep their row (one per member and year)
- [x] Only an **active member holding a plan** gets the SMS: a membership active, frozen or bought
      for later on the day it is written (not a single visit, not used up or ended); replaces "every
      member with a birth date, deactivated ones included"
- [x] Freezing stays as §4 says: **several times**, the days adding up (the developer, 1405/07/27)
- [x] The free visit is **automatic**: the first check-in on the Jalali birthday that lands on a
      membership plan uses no session (frozen ones are unfrozen as usual; a plan sold at the locker
      that day counts too, decided by the developer); a single visit is used as usual; the second
      visit that day uses a session; a cancelled one gives nothing back and frees the free visit
      again. No money moves, so nothing at zero is recorded; the visit is marked «تولد»
- [x] The wording (`docs/sms-texts.md`): «{name} عزیز، {date} روز تولد شماست؛ آن روز مهمان باشگاه
      پاسارگاد هستید و ورودتان رایگان است. پیشاپیش تولدتان مبارک!», the month and day without the year
- [x] Rules, migration, check-in, tests, UI: `BirthdayVisit.FreeYear`, `JalaliCalendar.IsBirthday`,
      `Attendance.BirthdayYear` and `ConsumedSession`, `SmsAudience.HoldsPlanForBirthday`, one
      `SmsText.ForBirthday`; migration `AddBirthdayVisit` (`birthday_year` on `attendances`, empty for
      every visit before, the unique index `ix_attendances_one_birthday_visit_per_member_and_year`,
      the check `ck_attendances_birthday_visit_on_plan`, the settings' range 1–7 with a 0 carried
      forward as 1); the check-in box says it before and after, «تولد» on the board, the locker's
      box and both histories; the settings page says 1–7

Closed 2026-10-19: 2283 backend tests (758 domain, 1525 integration) and 1029 frontend tests green,
zero warnings, lint, `format:check` and production build pass. One migration, `AddBirthdayVisit`,
which only adds (an empty column, an index, a check) and carries a saved 0 forward as 1, refusing
no existing row. It goes out with the SMS release (10.6), which still starts with `./backup.sh run`.

#### 10.9 Subscription receipt (رسید خرید اشتراک)
Decided: sent when the subscription is **fully paid**, so a member who got it has surely paid; a
subscription paid in parts gets it when the last part is paid.
Settled with the developer on 1405/07/27 (2026-10-19), BUSINESS_RULES.md §10 *The subscription receipt*:
- [x] What it says: the sessions, the dates **without the year**, and the price; a plan queued behind
      another gives its days and «پس از اشتراک فعلی» instead of dates. «مبلغ» and «پایان» were taken
      out so the usual text stays in two SMS parts (the queued one takes three)
- [x] Plans only: a single visit never gets one, nor a free plan
- [x] Sent at once after the payment, as a Hangfire background job, so the desk never waits for
      Kavenegar; a payment outside 08:00–22:00 has it sent **at 10:00 the next morning** (fixed)
- [x] Cancelled after the SMS: nothing more. Checked again when sent: switched off since, cancelled
      or the member deactivated (the last proposed by Claude, approved with the plan) sends nothing
- [x] Only payments made while the switch is on: turning it on later sends nothing for older ones
- [x] Rules, settings row (on/off only), the job, tests, UI: `NotificationKind.SubscriptionReceipt`,
      `SmsText.ForSubscriptionReceipt` and `ForQueuedSubscriptionReceipt`, `SmsAudience.EarnsReceipt`,
      `ReceiptStillDue` and `IsQueuedBehindAnother`, `SmsSettings.ReceiptDeferredUntil`;
      `SubscriptionReceipts` called after the commit of `RegisterPaymentHandler` and
      `SettleMemberDebtHandler`, `ISubscriptionReceiptScheduler` (Hangfire `Enqueue`/`Schedule`),
      `SendSubscriptionReceiptHandler` run by `Jobs/SubscriptionReceiptJob` one at a time, `SmsRequest`
      shared with the daily run; migration `AddSubscriptionReceipt` (one switch, off, and the kind and
      event check constraints widened; the existing index already allows one per subscription and
      kind; no existing row is touched); «رسید خرید اشتراک» on «تنظیمات پیامک», its label on
      «پیامک‌ها» and the audit screen; the demo sends them on its own clock

Closed 2026-10-19: 2339 backend tests (786 domain, 1553 integration) and 1032 frontend tests green,
zero warnings, lint, `format:check` and production build pass. One migration, `AddSubscriptionReceipt`,
which only adds (one switch, off) and widens two check constraints, refusing no existing row. It goes
out with the SMS release (10.6), which still starts with `./backup.sh run`.

#### 10.10 Welcome (خوش‌آمد)
Decided: once per member, when they buy their **first plan**; single-session visits never get it.
Settled with the developer on 1405/07/27 (2026-10-19), BUSINESS_RULES.md §10 *The welcome*:
- [x] Members who hold plans already never get it (their next plan is not their first); a member
      moved over from the paper notebook gets it with their first plan in the system
- [x] Sent **at the sale** of the first plan, paid or not, as its own kind: a first plan paid at once
      gets two SMS, the welcome and then its receipt. At once, or at 10:00 for a sale after 22:00
- [x] The wording: «{name} عزیز، به باشگاه پاسارگاد خوش آمدید!», one SMS part
- [x] No free-plan rule: a plan's price is its sessions × the session price (§3), and any first plan
      gets it whatever it cost
- [x] Rules, settings row (on/off only), the job, tests, UI: `NotificationKind.Welcome`,
      `SmsText.ForWelcome`, `SmsAudience.IsFirstPlan` (sold before it by `CreatedAt`, then id),
      `SmsSettings.DeferredToMorning` (was `ReceiptDeferredUntil`); `Welcomes` called after the commit
      of `SubscriptionSeller.SellMembershipAsync` (assign, renew) and of `CheckInHandler`,
      `IWelcomeScheduler`, `SendWelcomeHandler` run by `Jobs/WelcomeJob` one at a time; migration
      `AddSmsWelcome` (one switch, off, the unique index `ix_notifications_one_welcome_per_member`,
      the kind and event checks widened; no existing row is touched); «خوش‌آمد» on «تنظیمات پیامک»,
      its label on «پیامک‌ها» and the audit screen; the demo sends them on its own clock

Closed 2026-10-19: 2382 backend tests (799 domain, 1583 integration) and 1035 frontend tests green,
zero warnings, lint, `format:check` and production build pass. One migration, `AddSmsWelcome`,
which only adds (one switch, off, and a unique index) and widens two check constraints, refusing no
existing row. It goes out with the SMS release (10.6), which still starts with `./backup.sh run`.

#### 10.11 Debt reminder (یادآوری بدهی)
Decided: the Owner sets on the settings page the number of days and the minimum amount.
Settled with the developer on 1405/07/27 (2026-10-19), BUSINESS_RULES.md §10 *The debt reminder*:
- [x] The days count from the **oldest unpaid sale** (the receivables' ages), not the last payment;
      sent once it is at least that many days old (*N* = 1: yesterday's debt today)
- [x] **Once per debt**: no other until everything owed at the last reminder is paid; a debt that
      builds after that has its own (refined from "until the debt is zero", approved with the plan)
- [x] The amount is the member's **whole open account** (§5), newer sales included
- [x] **Deactivated members get it too**: money owed is owed; guests and walk-ins have no account
- [x] The wording (`docs/sms-texts.md`): «{name} عزیز، مانده حساب شما در باشگاه پاسارگاد {amount}
      تومان است. لطفاً در مراجعه بعدی تسویه بفرمایید. سپاس!», two parts
- [x] A daily run at the time chosen on the page (08:00–22:00, quarter hours); days 1–90; the
      minimum amount 1,000 Toman or more
- [x] Rules, settings row, the run, tests, UI: `NotificationKind.DebtReminder`, `Notification.DebtSince`,
      `OpenDebt`, `SmsAudience.IsDebtReminderDue`, `SmsText.ForDebtReminder`, the four
      `SmsSettings.DebtReminder*` fields with `CheckDebtReminderMinAmount` and
      `CheckDebtReminderComplete`; `DebtReminderCandidate` reads each member's debt from `SaleRows`
      (the receivables' query) and their latest reminder; Hangfire job `sms-DebtReminder` at the
      chosen time; migration `AddSmsDebtReminder` (four columns on `sms_settings`, off and empty,
      with their checks; `debt_since` on `notifications` with the unique index
      `ix_notifications_one_debt_reminder_per_member_and_debt`; the kind and event checks widened;
      no existing row is touched); «یادآوری بدهی» on «تنظیمات پیامک» with `MoneyField`, its label on
      «پیامک‌ها» and the audit screen; the demo turns it on (30 days, 200,000)

Closed 2026-10-19: 2443 backend tests (833 domain, 1610 integration) and 1051 frontend tests green,
zero warnings, lint, `format:check` and production build pass. One migration, `AddSmsDebtReminder`,
which only adds (four columns, off and empty, one column and a unique index) and widens two check
constraints, refusing no existing row. It goes out with the SMS release (10.6), which still starts
with `./backup.sh run`.

#### 10.12 Absence SMS (پیامک غیبت)
Moved here from «Future — Absence SMS». Decided: the Owner sets the number of days on the settings
page.
Settled with the developer on 1405/07/27 (2026-10-19), BUSINESS_RULES.md §10 *The absence SMS*:
- [x] Only an active member with a **plan usable today** (§4 `Active`): the members of «دیگر
      نمی‌آید» on «نیاز به اقدام»; not a frozen plan, a plan for later, an ended one or a single visit
- [x] **Once per absence**: nothing more until the member comes again; the next absence has its own
- [x] A member who **never came** on the plan is counted from the plan's start, as on the board
- [x] The wording (`docs/sms-texts.md`): «{name} عزیز، جای شما در باشگاه پاسارگاد خالی است!», one part
- [x] Days away **7 to 60** (proposed by Claude, approved with the plan), a send time 08:00–22:00 on
      a quarter hour; the board's own 10 days stay as they are
- [x] Rules, settings row, the run, tests, UI: `NotificationKind.Absence`, `Notification.AbsentSince`,
      `Absence.Since` and `DaysAway` (Domain/Attendances, now used by the board too, so both count
      the same way), `SmsAudience.IsAbsenceDue`, `SmsText.ForAbsence`, the three `SmsSettings.Absence*`
      fields (`Sms.AbsenceDaysOutOfRange`); `AbsenceCandidate` reads each plan's last visit and the
      member's latest absence SMS; Hangfire job `sms-Absence` at the chosen time; migration
      `AddSmsAbsence` (three columns on `sms_settings`, off and empty, with their checks;
      `absent_since` on `notifications` with the unique index
      `ix_notifications_one_absence_per_member_and_absence`; the kind and event checks widened; no
      existing row is touched); «پیامک غیبت» on «تنظیمات پیامک», its label on «پیامک‌ها» and the
      audit screen; the demo turns it on (14 days, 11:30)

Closed 2026-10-19: 2498 backend tests (868 domain, 1630 integration) and 1058 frontend tests green,
zero warnings, lint, `format:check` and production build pass. One migration, `AddSmsAbsence`,
which only adds (three columns, off and empty, one column and a unique index) and widens two check
constraints, refusing no existing row. It goes out with the SMS release (10.6), which still starts
with `./backup.sh run`.

#### 10.13 Broadcast (پیامک گروهی)
Decided: the Owner writes the text each time (e.g. the gym closed for a few hours, a piece of news);
the one kind not fixed in the code.
Settled with the developer on 1405/07/27 (2026-10-19), BUSINESS_RULES.md §10 *The broadcast*:
- [x] Who it goes to: the Owner chooses each time, «همه اعضای فعال» or «اعضای دارای پلن» (a plan
      usable today, the absence SMS's members); never a deactivated member, a guest or a walk-in
- [x] The text: «{name} عزیز، » before the Owner's own, «لغو11» after it; at most **3 parts** for
      every recipient, measured with the longest first name among them (`Sms.BroadcastTooLong`)
- [x] Every member's SMS now names them by the **first name only** («سید» skipped), replacing
      "the first 6 words" (`SmsText.FirstName`); messages written before keep their text
- [x] The page «پیامک گروهی» (Owner only, in the audit log): the text with its characters and
      parts as it is typed, then a confirmation with the recipients, the exact parts and the cost
      «حدود» (from the latest charged message) beside the credit left
- [x] Sent at once in the background, only 08:00–22:00; no chosen time. Its own switch on «تنظیمات
      پیامک», off at the start (`Sms.BroadcastOff`); one at a time (`Sms.BroadcastInProgress`)
- [x] Stopped (credit, hours, a switch, an error) → «متوقف شد» with its reason, and «ادامه ارسال»
      sends to those of the group with no message of it yet; a server restart continues it by itself
- [x] On «پیامک‌ها» one row per recipient, of the kind «پیامک گروهی»; the broadcast page lists each
      broadcast with its group, state, sent/failed/unknown and cost
- [x] Rules, migration, endpoints, tests, UI: `SmsBroadcast` (`Create`, `CheckLength`, `Finish`,
      `Stop`, `Resume`, `xmin`), `SmsParts` (70, then 67 a part; the frontend's `smsParts` counts the
      same), `SmsBroadcastErrors`, `NotificationKind.Broadcast`, `Notification.BroadcastId`;
      `SmsBatchSender` taken out of `SendDailySmsHandler` so a run and a broadcast write, send, retry
      and stop on credit the same way; `GET /api/sms/broadcasts/audiences`,
      `POST /api/sms/broadcasts/preview`, `POST /api/sms/broadcasts`,
      `POST /api/sms/broadcasts/{id}/resume`, `GET /api/sms/broadcasts`; Hangfire `BroadcastJob`
      (one at a time, no automatic retry); migration `AddSmsBroadcast` (the table `sms_broadcasts`
      with the partial unique index `ix_sms_broadcasts_one_sending`, `broadcast_enabled` on
      `sms_settings`, off; `broadcast_id` on `notifications` with
      `ix_notifications_one_per_broadcast_and_member`; the kind and event checks widened; no
      existing row is touched); the page, its menu item, the labels on «پیامک‌ها» and the audit
      screen; the demo turns it on
- [x] Review fixes: the switches and the hours are read again before every message, so 22:00 or
      a switch turned off stops a broadcast in the middle (`SmsBatchSender`'s `mayGoOn`, `Halted`);
      a broadcast saved but not queued says so on the page instead of «در حال ارسال»; the job
      measures the text again and stops with `TooLong` if a longer first name joined; at start
      `BroadcastRecoveryService` hands a broadcast still sending to its job again, and
      `StopBroadcastOnFailureFilter` stops one whose Hangfire job failed (`RecoverBroadcastsHandler`)

Closed 2026-10-19: 2602 backend tests (917 domain, 1685 integration) and 1084 frontend tests green,
zero warnings, lint, `format:check` and production build pass. `DemoSeederTests.SeedDemo_…` fails
when run late at night (after about 23:30 nobody is still inside, so no open visit), whatever the
code; it passed earlier the same evening. One migration, `AddSmsBroadcast`, which only adds (a
table, a column off, a column and a unique index) and widens two check constraints, refusing no
existing row. It goes out with the SMS release (10.6), which still starts with `./backup.sh run`.

### 10.14 The SMS credit in the header (اعتبار پیامک)
Asked by the developer on 1405/07/27 (2026-10-19): the panel warned only once the credit had run out,
and only on the SMS pages. Decided, BUSINESS_RULES.md §10 *The credit in the header*:
- [x] The Owner sees the credit on every page, beside the cheques alert, opening «تنظیمات پیامک»:
      the whole box flashing solid red below 1,000 Toman, red and blinking below 100,000, orange
      from 100,000 to 200,000, green above
- [x] Asked from Kavenegar when the panel opens and every 10 minutes (a send's answer carries only
      its cost, and the account is charged outside the panel, so the figure is never worked out);
      no answer keeps the last figure, in grey; none yet says «نامعلوم»; hidden in test mode
- [x] An SMS to two numbers below 100,000 was considered and dropped by the developer
- [x] `SmsCreditBadge` in the header, `useSmsCredit`'s `lastKnownToman` and `refetchInterval`
      (one cache entry with the SMS pages); no backend change, no migration

Closed 2026-10-19: frontend 1096 tests green, lint, `format:check` and production build pass. No
migration and no endpoint change. It goes out with the SMS release (10.6).

### 10.15 The SMS settings page: a card per kind with its message (تنظیمات پیامک)
Asked by the developer on 1405/07/28 (2026-10-20): the broadcast belongs under the SMS settings,
each kind should show the exact SMS it sends, and the page left most of a wide screen empty.
Decided, BUSINESS_RULES.md §10 *SMS settings*:
- [x] Each kind is a box in a grid (three a row on a wide screen, two, then one): its switch beside
      the title, its few fields only as wide as their numbers, the range inside the empty box, and
      at its foot the message drawn as on a phone, with its SMS parts
- [x] The texts come from `GET /api/sms/samples` (Owner), built by `SmsText` with a sample member
      and figures (`GetSmsSamplesHandler`), so the frontend keeps no copy of the wording
- [x] The kinds grouped: «پیامک به اعضا», «پیامک به شما (مدیر)» and «ارسال دستی» (the last two
      side by side on a wide screen); the master switch on a card of its own; «ذخیره» stays at the
      bottom of the screen while the settings scroll
- [x] The broadcast is one card: its switch, writing and sending one with a live preview (the
      group's longest first name), and the latest broadcast only while it is sending or stopped,
      with «ادامه ارسال» (`LatestBroadcast`); its own page, route, menu item and list of sent
      broadcasts removed (they are on «پیامک‌ها», which links back to the card, `#broadcast`)
- [x] Tests: the samples are the runs' own texts and parts, Owner only (integration); every card's
      preview, an unreadable preview, the grouping, the broadcast card (frontend)

Closed 2026-10-20: 2605 backend tests (917 domain, 1688 integration) and 1100 frontend tests green,
zero warnings, lint, `format:check` and production build pass. No migration; one new endpoint,
`GET /api/sms/samples`, which reads nothing from the database. It goes out with the SMS release (10.6).

### 10.16 Send again what Kavenegar cancelled (ارسال دوبارهٔ پیامک‌های لغوشده)
Found on 1405/07/30 (2026-10-22): «اعتبار پیامک: نامعلوم» on the server. The cause was the
server's DNS, only Google's (`8.8.8.8`, `8.8.4.4`), which from inside Iran sometimes does not answer
(`NameResolutionError` in the logs). Fixed on the server the same night, no code: ParsPack's
resolver `45.139.11.231` and Shecan's `178.22.122.100`, `185.51.200.2` beside Google's, in
`/etc/systemd/resolved.conf.d/iran-dns.conf`; the API reaches them through Docker's
`host(127.0.0.53)`. The logs then showed no SMS had failed for DNS, but «پیامک‌ها» showed many
«کاوه‌نگار لغو کرد» (13) between about 18:00 and 20:10, on 07/29 and 07/30, while the messages before
and after reached the phone. A ticket to Kavenegar about it is the developer's. Decided with the
developer on 1405/08/01, BUSINESS_RULES.md §10 *Sending*:
- [x] The Owner's resend also takes a sent message Kavenegar cancelled (`PrepareResend`); the same
      row, its last request's id, cost, moment and delivery cleared
- [x] Automatic resend (`ResendCancelledSmsHandler`, Hangfire every 15 minutes, `CancelledSmsResendJob`):
      asks Kavenegar about today's messages (`CheckSmsDeliveryHandler.CheckSentSinceAsync`), then sends
      each cancelled one again 30 minutes after its last request, at most 5 times
      (`PrepareAutoResend`, `auto_resends` with a check constraint), the same day, within the
      kind's hours, with the switches on; every kind
- [x] The nightly 23:30 check and the 15-minute one may meet: a conflict is logged and asked again
      next time instead of failing the job
- [x] «پیامک‌ها»: «ارسال دوباره» on a cancelled row, with «کاوه‌نگار این پیامک را لغو کرد و به گوشی
      نرسید» in the confirmation, and «N بار خودکار دوباره فرستاده شد» under the status
- [x] Migration `AddSmsAutoResends`: one column, 0 for every existing row
- [x] Tests: domain (resend and automatic resend, the limit), integration (every rule above, the
      schedule, the constraint, the Owner's resend of a cancelled message), frontend (the button,
      the warning, the count)

Release: with 10.17, from `main`, before Phase 13's look; it has a migration, so `./backup.sh run`
first.

### 10.17 Three changes to the SMS settings (تنظیمات پیامک)
Asked by the developer on 1405/08/01 (2026-10-23), to go out with 10.16. Decided, BUSINESS_RULES.md
§10:
- [x] The daily report's time is the Owner's: 08:00 to 23:45 on a quarter hour, an hour and a
      minute box on its card (the kinds' 22 has only :00; the report's 23 has every quarter). It was
      22:45, fixed in the code; the migration keeps 22:45 (`daily_report_send_time`, check
      constraint, `Sms.DailyReportSendTimeOutOfRange`)
- [x] «پایان اشتراک» also says the sessions left: «… به پایان می‌رسد و فقط ۱۲ جلسه از آن مانده
      است.» Still two SMS parts (`SmsText.ForRunningOut`, docs/sms-texts.md)
- [x] «جلسات رو به اتمام» by the plan's size (`LowSessionsSettings`): plans of 5 sessions to a first
      size (8 at first), to a second (15), and bigger, each row with its own number of sessions left,
      1 to 4. The migration renames the old number to the first row's and carries it into all
      three, capped at 4, and sets the sizes to 8 and 15; check constraints for every range and for
      "on means filled"
- [x] Tests: domain (the time's window, the rows' ranges, which row a plan falls in, the text),
      integration (each row's plans in a run, the endpoint's refusals under each box, the
      constraints, the migration carrying the old number forward), frontend (the rows named by
      the sizes typed, the report's hours, what is sent)

Release: with 10.16, as one release from `main`; both have migrations, so `./backup.sh run` first.

### 10.18 New wording for three SMS kinds (متن تازهٔ پیامک غیبت، خوش‌آمد و تولد)
Asked by the developer on 1405/08/01 (2026-10-23), to go out with 10.16 and 10.17, all three in
spoken Persian. BUSINESS_RULES.md §10, docs/sms-texts.md. Messages already written keep their text.
- [x] Absence: «{name} عزیز، جات توی باشگاه پاسارگاد خالیه! {days} روزه که باشگاه نیومدی و منتظر
      حضور گرمت هستیم!», two SMS parts (accepted by the developer; it was one). *{days}* is the
      member's real days away (`Absence.DaysAway`), not the settings' number (chosen by the
      developer); the sample on «تنظیمات پیامک» says ۱۲
- [x] Welcome: «درود بر {name} عزیز، به باشگاه پاسارگاد خوش اومدی، امیدوارم ساعات خوشی رو توی
      باشگاه داشته باشی», two SMS parts (it was one)
- [x] Birthday: «{name} عزیز سلام، {month/day} روز تولدته؛ اون روز مهمون باشگاه پاسارگاد هستی و
      ورودت رایگانه. پیشاپیش تولدت مبارک رفیق!!», still two parts
- [x] Tests: domain (each text, its parts, no zero days), integration (a member away longer than the
      setting reads the real days; the samples; the birthday run), frontend (the samples)

Found by the pre-release run on the same day, a 1st of the month, and fixed with it:
- [x] The dashboard opened with «امروز» lit instead of «این ماه» on every Jalali month's 1st, when
      the two are the same day (`presetOf`, §12 *Dashboard*): the default now wins a tie
- [x] `ServiceChargeBox`'s void test waited one second for its notice and sometimes ran out under
      the whole suite: three, as the other slow notices

No migration. Release: with 10.16 and 10.17, one release from `main`.

- [x] Released in `20261023-2305-6bcb031` (previous `20261020-0246-099e551`) on 1405/08/01
      (2026-10-23) at 23:05, the gym closed early that night: 10.16, 10.17 and 10.18. Two
      migrations (`AddSmsAutoResends`, `SmsSettingsLowSessionsRowsAndReportTime`); the second
      renames `low_sessions_threshold`, so a rollback to `099e551` is **not** safe (fix forward, or
      restore the dump below). Before it: every test green (965 domain, 1740 integration, 1110
      frontend), `npm run e2e` passed, the README pictures retaken; read-only, the low-sessions
      number was 1 (carried into all three rows) and absence, welcome and birthday were on;
      `./backup.sh run` → `gym-20261023-230118.dump` (994,906 bytes), copied to `D:\gymbackups`,
      the same `sha256sum` (`42a09964…2b7a67c8`). After it: all three containers on the new tag and
      healthy, `/health` 200, no error in the API's log, the row counts unchanged (226 members, 245
      subscriptions, 418 payments, 931 attendances, 121 notifications, 151 cafe orders),
      `auto_resends` 0 everywhere. The developer then set the low-sessions rows to 1, 2 and 3 and
      the daily report to 22:30 on the new page

### 10.19 Did the absence SMS work? (اثر پیامک غیبت)
Asked by the developer on 1405/08/04 (2026-10-26); reopens the panel. BUSINESS_RULES.md §12 *The
absence SMS's effect*. Branch `task/10.19-absence-sms-effect` from `main`, in its own worktree, so
it does not mix with 15.1.
- [x] Asked first (1405/08/04): came back = a visit within **14 days** of the message (not 7 or
      30); only messages sent and not given back by the provider; by the day of sending, inside
      the dashboard's range; the card shows the rate, the three counts, the average days to come
      back and the cost, and opens the list of names
- [x] Domain: `AbsenceSmsEffect` (which messages count, and each one's outcome), unit tests
- [x] `GET /api/reports/absence-sms?from&to` (Owner only): the counts, the average, the cost and
      the list; integration tests (the 14-day edge, waiting, a cancelled or cardio-only visit, a
      visit before the message, a failed or cancelled message, the range by the day of sending)
- [x] The card «اثر پیامک غیبت» beside the renewal and conversion rates, and its list in a dialog
      opened by «فهرست نام‌ها» (`StatCard` took an `action`); a visit on the day itself reads
      «همان روز آمد», the window's last day «امروز روز آخر است» (committed as `ad199ff`)

Second round, the same day, after the developer saw it running: "a new month empties it" and "a
plan that ends inside the window gives wrong data". Decided with the developer:
- [x] The window is **5 days** (14, then 7, then 5: the closer to the message, the more a visit is
      its answer)
- [x] **Not measurable** («قابل سنجش نیست»), apart from the rate: the plan held on the day of
      sending ends inside the window or was cancelled (known from that day, so it leans the
      figure neither way), or it was frozen inside the window before the member came. Rate = came
      back ÷ (came back + did not)
- [x] No control group (members left without the SMS): declined by the developer. Instead, how
      soon those who came back came, day 0 to day 5, as a sign of the message's effect
- [x] «اثر پیامک غیبت» in «نیاز به اقدام», under «بدهی قدیمی»: every message since the first,
      whatever the range (`GET /api/reports/absence-sms/overall`), with the counts, the cost per
      return, the days to come back and the same month by Jalali month; no names. The card in
      «خلاصهٔ بازه» stays, with the same rules (`AbsenceSmsEffectReader` serves both)

Third round, the same day, asked by the developer:
- [x] The card in «خلاصهٔ بازه» taken off: one place only. The report has no range any more
      (`GET /api/reports/absence-sms`; the range query, its validator, the reader and `/overall`
      removed; `StatCard`'s `action` with them)
- [x] «فهرست نام‌ها» moved to the box in «نیاز به اقدام»: the last **30 days** only, so it stays
      short (`AbsenceSmsNamesDialog`, counted back from the report's own today)
- [x] The box takes the place of «بدهی قدیمی», which moves to the end of the panel (`ListFrame`
      moved to a file of its own, shared by the panel and the box)

No migration: everything is read from `notifications`, `attendances` and `subscriptions`.
- [x] Released 1405/08/05 (2026-10-27) as `20261027-0220-387aa1d`, with 6.5.38 and 10.20; the
      record is under 10.20

### 10.20 Welcome back (خوش برگشتی)
Asked by the developer on 1405/08/04 (2026-10-26), right after 10.19; reopens the panel.
BUSINESS_RULES.md §10 *The welcome back*. Branch `task/10.20-welcome-back` from `main` (10.19 and
6.5.38 on it, not released yet).
- [x] Asked first (1405/08/04): **half an hour after the check-in**; on the first visit after the
      absence SMS **however late**; until midnight, not 22:00; **six texts in turn** for each
      member, not at random; a member who came back before the release gets nothing after it
- [x] Domain: `NotificationKind.WelcomeBack` (its event is the member and `AbsentSince`),
      `SmsText.WelcomeBackTexts` and `ForWelcomeBack`, `SmsSettings.WelcomeBackEnabled`, its hours
      until midnight and its moment (`WelcomeBackAt`), unit tests
- [x] Application: `WelcomeBacks` asked after the commit of `CheckInHandler` and
      `CardioOnlyCheckInHandler`; `IWelcomeBackScheduler`; `SendWelcomeBackHandler` checks it all
      again and picks the text by the member's turn; the settings' switch; integration tests
- [x] Infrastructure: `Jobs/WelcomeBackJob` one at a time; migration `AddSmsWelcomeBack` (one
      switch, off; the unique index `ix_notifications_one_welcome_back_per_member_and_absence`, named
      beside the absence SMS's on the same columns; the kind and event checks widened; no row touched)
- [x] UI: «خوش برگشتی» on «تنظیمات پیامک» with its six texts, its label on «پیامک‌ها» and the
      audit screen; the demo

Release: **with 10.19 and 6.5.38, one release from `main`** (the developer, 1405/08/05, replacing "a
night of its own"); it has a migration, so `./backup.sh run` first. The switch starts off: the Owner
turns it on.

#### Release `20261027-0220-387aa1d` (1405/08/05, 2026-10-27, 02:20)
6.5.38, 10.19 and 10.20 from `main`, with 14.2's map of the streets (merged into `main` with 15.0's
docs before 6.5.38, so it went out to the public site too). 15.1 and 13.5 stay on their branches.
- [x] Before: domain 1018, integration 1808 (`DemoSeederTests.SeedDemo_EmptyDatabase_FillsThreeMonthsUpToNow`
      failed once just after midnight, an older flake, green again), frontend 1202; lint, format and
      build clean; `npm run e2e` 7/7; `npm run screenshots` retaken (`387aa1d`)
- [x] The server before: `20261025-0344-23fdcdd`, all healthy, 51 GB free, 2.9 GB memory available;
      rows 258 members, 289 subscriptions, 507 payments, 1256 attendances, 225 notifications; no plan
      the 30-session constraint refuses (0 rows)
- [x] `./backup.sh run` → `gym-20261027-021839.dump` (1247072 bytes), copied to `D:\gymbackups`,
      sha256 `0c17718116f03940d5f2dc98c1b8e3237434d1039fb6a1415f22d44d90b63f4b` the same on both
- [x] `deploy/release.sh gym@94.184.45.96` → `Released 20261027-0220-387aa1d (previous:
      20261025-0344-23fdcdd)`, both migrations applied
- [x] After: the panel's `/health` and the public site 200, the live `site.js` carries `townMap`;
      no error in the API's last 15 minutes of logs; the same row counts
- [x] Checked on the live panel by the developer: the absence SMS's box and its names (10.19), 31
      sessions refused with the friendly message, the sale not finished (6.5.38), the «خوش برگشتی»
      card with its six texts (10.20)

---

## Phase 11 — Audit UI and Hardening

### 11.1 Audit UI
Decided with the developer on 1405/07/18 (2026-10-10), BUSINESS_RULES.md §11 *The audit screen*:
sign-in rows hidden behind a switch; the changes in Persian, formatted; the member's name wherever the
record belongs to one; the page is «گزارش تغییرات».
- [x] Rules first: BUSINESS_RULES.md §11 *The audit screen*
- [x] `GET /api/audit-logs` (Owner): the latest first, paged; filtered by Tehran day, user or «سیستم»,
      kind of record, one record, action and member; `RefreshToken` and `TrustedDevice` left out unless
      `IncludeSignIns` or chosen as the kind (`ListAuditLogsHandler`); the member found through the
      record, a payment's subscription, charge or order, an order line's order (`AuditMembers`);
      `Audit.InvalidDateRange`, `Audit.ConflictingUserFilter`
- [x] `GET /api/audit-logs/users` (Owner): every account, the Owner and deactivated staff included
      (`IUserNames.ListAllAsync`)
- [x] `IAppDbContext.AuditLogs` as an untracked `IQueryable`, so Application can only read the log
- [x] The page «گزارش تغییرات» (Owner menu, `/audit-logs`): opens on today; a member or a record shows
      their whole history; each row opens to its fields in Persian (`auditFields.json`, `labels.ts`)
- [x] Tests: each filter, Tehran day edges, paging, the member through every link, insert and delete
      values, reading changes nothing, Staff refused, 400 codes; every audited entity and field has a
      label in `auditFields.json` (integration); the value formats, the hidden fields, the page, its
      filters, the record and member links, the menu (frontend)

Closed 2026-10-10: 2160 backend tests (704 domain, 1456 integration; 21 new) and 1013 frontend tests
(23 new) green, zero warnings, lint, `format:check` and production build pass. No migration: the
indexes on `audit_logs` were built in task 1.6. A release still starts with `./backup.sh run`.

### 11.2 Security review
Decided with the developer on 1405/07/18 (2026-10-10), BUSINESS_RULES.md §1: refresh and logout
limited to 60 a minute per IP, together; user-name discovery through `Auth.LockedOut` accepted.
The review itself, item by item with its evidence: `docs/security-review.md`.
- [x] CORS (Development only), cookie settings, JWT validation, the 500 response, forwarded
      headers, Postgres and the API's user checked: nothing to change
- [x] Security headers: a Content-Security-Policy on the panel (`script-src 'self'`, no inline
      script; the theme snippet moved to `web/public/theme-init.js`), Permissions-Policy and
      Cross-Origin-Opener-Policy; a CSP, `X-Frame-Options` and Permissions-Policy on the public page
- [x] Rate limits: refresh and logout get the `session` policy (`RateLimiting:Session`, 60 a minute
      per IP, one bucket), separate from login's
- [x] Secrets: no key, password or `.env` anywhere in the git history; `npm audit fix` for the
      dev-only `source-map-js`; NuGet has no known vulnerabilities
- [x] The Hangfire dashboard stays Development-only (the stale comment in `Program.cs` corrected)
- [x] OWASP Top 10 (2025) checklist with the accepted risks: `docs/security-review.md`
- [x] Tests: the refresh limit, logout sharing its bucket, login keeping its own
      (`SessionRateLimitTests`); the policy's `script-src` and `frame-ancestors`, no inline script
      or handler in `index.html` (`ContentSecurityPolicyTests`); in Chrome against the production
      images on `https://localhost`, the app works with no violation and an injected script is refused
- [x] Released in `20261010-2323-3428fa7` (1405/07/18); the headers checked on the live panel

Closed 2026-10-10: 2167 backend tests (704 domain, 1463 integration; 7 new) and 1013 frontend tests
green, zero warnings, lint, `format:check` and production build pass. No migration. Fixed on the way:
`AuditLogsEndpointTests.List_Paging_…` from 11.1 assumed rows written in one millisecond get
increasing ids, which a version 7 Guid does not promise; it now checks the total and that no row is
on two pages. A release still starts with `./backup.sh run`.

### 11.3 Performance and logging review
Measured with three years of a busy gym's data in a throwaway database, not with production's few
hundred rows. The review, its method and its numbers: `docs/performance-review.md`.
- [x] N+1 queries: none. `QueryCountTests` calls 44 read endpoints with 1 row and with 25 behind
      them and fails if one sends more SQL commands for 25 (`QueryCounter`, test project only)
- [x] Missing indexes: `payments.cafe_order_id` (migration `AddPaymentsCafeOrderForeignKey`). Every
      member's debt read the whole payments table once per cafe order: 18 to 23 s for «بدهکاران»,
      the receivables report, the dashboard and a year's financial report; now 0.06 to 0.15 s
- [x] Postgres JIT off on the app's connections (`-c jit=off`): 410 ms of compiling for a debt
      query that runs in 60 ms (`DatabaseTuningTests`)
- [x] Foreign key on `payments.cafe_order_id`, in the same migration (production had no payment
      without its order; `PaymentConstraintTests`)
- [x] Review real production logs and error handling: four days read over ssh with read-only
      commands (2 errors, 12 warnings). A cancelled request was logged as a 500 error (the
      request log moved outside the exception handler); .NET 10 had stopped logging a handled
      500's exception (`SuppressDiagnosticsCallback`); four totals queries warned about
      `FirstOrDefault` (now `SingleOrDefault`); the Kerberos message at every start (GSS off);
      the board's successful refreshes, 79% of the log, now at Debug
- [x] Alerting on errors (open since 11.2): decided with the developer to leave it for later
- [x] Playwright end-to-end test for the front desk flow: `npm run e2e` runs the production images on
      `https://localhost` (compose project `gym-e2e`, empty database, the release's migration
      bundle); a staff member signs in, checks a member in from a free locker, sees the locker
      taken on the board and checks them out, then a reload on `/members` loads a lazy page.
      Local, before a release; not in CI
- [x] The 942 kB bundle note (6.4): every page but the login and the locker board loads when first
      opened (main file 1,015 kB → 436 kB, first download 280 → 252 kB gzipped); a tab opened
      before a release reloads once when a page file is gone (`staleChunkReload.ts`); a page
      still downloading shows «در حال بارگذاری…»; the jsdom tests render the pages already
      loaded (`renderApp`)
- [x] `artifacts/` (a 147 MB migration bundle) left out of the Docker build context
- [x] Released in `20261010-2323-3428fa7` (1405/07/18), after checking that no payment pointed to
      a missing cafe order

Closed 2026-10-10: 2184 backend tests (704 domain, 1480 integration; 17 new) and 1017 frontend
tests (4 new) green, zero warnings, lint, `format:check` and production build pass; `npm run e2e`
passes. One migration, `AddPaymentsCafeOrderForeignKey` (an index and a foreign key; production
had no payment without its order, so it refuses no row). A release still starts with
`./backup.sh run`.

### 11.4 Opening hours: no check-in while the gym is closed (DROPPED)
**Dropped by the developer** on 1405/07/18 (2026-10-10), when asked how night-time development would
stay unblocked: nobody checks a member in while the gym is shut, so the rule is not needed.
BUSINESS_RULES.md §0 and §7 *Opening hours* now say the system has no opening hours. Check-out is
unchanged: by hand, or by *Auto-checkout* at `Gym:ClosingTime` (an unpaid guest and a cardio-only
visit with no amount stay open, as before). The items below were never built and stay as the record.
- `Gym:OpeningTime` = 06:00 setting next to `Gym:ClosingTime`
- Check-in between `Gym:ClosingTime` and `Gym:OpeningTime` refused with a stable error code, mapped
  to a Persian message
- Domain tests for the window edges and an integration test for the refusal

Nothing to release: no code changed, only the two documents. On 1405/09/23 the Owner asked for the
end of the day instead, set day by day: 6.5.40 *The last entry of each day*.

### 11.5 Password policy after NIST (asked by the developer, 1405/07/04)
The old rule (8 characters, a letter and a digit) was too weak for a panel on the public internet.
BUSINESS_RULES.md §1 *Password policy*. Done on branch `task/11.5-password-policy-and-lockout`.
- [x] `PasswordPolicy` moves to Domain: 12–128 characters, English only, no user name, no
      repetition or keyboard run, not on the blocklist; no composition rules
- [x] Blocklist: the SecLists 100,000 most common passwords plus the gym's own words, as an
      embedded resource (`CommonPasswords.txt`)
- [x] `PasswordPolicyValidator` replaces `LetterAndDigitPasswordValidator`; Identity refusals keep
      the policy's error code
- [x] A login whose password fails the current policy sets `MustChangePassword`
- [x] UI: live checklist under every new-password field, show/hide button, Persian-keyboard warning
- [x] Tests: every rule (domain and frontend); the old-policy login, the codes from change password
      and create staff (integration); the checklist, the server's blocklist error, the warning and
      the eye button (frontend)

Done when: a password like `Football2024!` is refused with a Persian message under the field, and
a user whose password predates the policy is sent to change it at the next login.

### 11.6 Lockout that an attacker cannot turn against the gym (asked by the developer, 1405/07/04)
Anyone who knows a user name can keep that account locked by sending five wrong passwords every
15 minutes. BUSINESS_RULES.md §1 *Lockout*, docs/adr/0004-password-policy-and-lockout.md.
- [x] Trusted devices: a browser that logged in successfully gets a device cookie; failed attempts
      from unknown devices lock only unknown devices, and a trusted device has its own count
- [x] Owner: «باز کردن قفل» for a locked staff account, without a password reset
- [x] Server console: `./server.sh unlock <user>`, `./server.sh set-password <user>`,
      `./server.sh rename <old> <new>` (the Owner's user name is `Owner`, easy to guess)
- [x] Guessable user names (admin, owner, manager, …) refused for new accounts and renames
- [x] Tests: an attacker's lockout leaves a trusted device working; a trusted device locks only
      itself; a planted cookie is never trusted; change password and reset forget devices; unlock
      (integration); the console commands in process; the unlock button (frontend)
- [x] Released as 20260927-0310-9eb8f63 (2026-09-27); the Owner's user name was changed on the
      server with `./server.sh rename`, which also proved the console commands work in production

Done when: five wrong passwords from a browser without the device cookie lock the account for
unknown browsers only, the front-desk PC still logs in, and `./server.sh unlock` opens both doors.

---

## Phase 12 — Portfolio Polish

Done 1405/07/19 (2026-10-11), all four in one session at the developer's request. The developer
chose the seeding approach (a console command through the real handlers, not seeding through the
API) and screenshots on desktop in both themes; phone screenshots wait for Phase 13's mobile work.
**New screenshots with every release** (asked by the developer): step 3 of the release checklist in
docs/DEPLOYMENT.md.

- [x] **Demo seed data.** `admin seed-demo` (`src/Gym.Api/Admin/Demo/`, ADR 0009): ninety days of a
      made-up gym written through the real handlers and validators, on a `DemoClock` the seeder moves
      day by day, as a `DemoActor` (the Owner for office work, two staff accounts at the desk, nobody
      for the nightly jobs), with the fake SMS sender whatever the configuration says. About sixty
      members, members inside right now, guests, cafe orders, هوازی, debts mostly paid on the next
      visit, a plan sold by mistake then refunded and cancelled, a freeze, a deactivation, a price
      rise, expenses, cheques and instalments, SMS from the day it was turned on. Seeded randomness.
      Refuses a database holding anything but the Owner and what the migrations add
      (`Demo.DatabaseNotEmpty`), a missing Owner (`Demo.NoOwner`), and on Production anything without
      `Demo:Allowed=true` (`Demo.NotAllowedHere`), which only the screenshot run passes, to that one
      command. No `server.sh` command for it
  - [x] Since 2026-10-15 `DemoSeederTests.SeedDemo_EmptyDatabase_FillsThreeMonthsUpToNow` fails:
        no frozen subscription. `FreezeSomeoneAsync` (12 days before today) is a `TryAsync` and
        finds no one with today's date, silently. Date-dependent; it passed on the day it was
        written. Find which condition empties the list and make the freeze certain. Never runs on
        the server; the screenshots are still made (they show no freeze)
        - Fixed on 1405/07/26 (2026-10-18). The freeze did succeed: a day's visits are planned in
          the morning and the freeze comes at 13:00, so on some days the frozen member still had a
          visit planned for that evening, and checking in unfroze the plan (§4 *Freeze*). Run as if
          on eleven days from 2026-10-14 to 10-25: 10-14, 15, 19 and 21 failed. `CheckInAsync` now
          skips a frozen member's planned visit; all eleven pass. A new test pins 2026-10-15
          (`SeedDemo_FrozenMemberHadAVisitPlannedThatEvening_PlanStaysFrozen`): red without the fix,
          green with it
- [x] **README with architecture diagram and screenshots.** The diagram was there. Added what the
      system does, what is worth a look in the code, and the screenshots; the long deployment and
      backup sections moved to docs/DEPLOYMENT.md. `npm run screenshots` (in web/) builds the
      production images, runs them empty, runs `seed-demo`, and saves nine screens in the light and
      the dark theme to `docs/screenshots/`
- [x] **Complete ADRs.** 0005 Result values, 0006 Gregorian storage and Jalali display, 0007
      invariants in the database, 0008 money never deleted and debt calculated, 0009 the demo. 0005 to
      0008 record earlier decisions, with reasons taken from BUSINESS_RULES.md and LEARNING.md
- [x] **Deployment guide.** docs/DEPLOYMENT.md: the release checklist as releases have actually been
      done (tests, `npm run e2e`, screenshots, late at night, look at the server, read-only checks for
      new migrations, backup with matching `sha256sum`, release, checks after, record it), going back
      and when a rollback is not safe, domains, server accounts, backup and restore, the go-live wipe
      record. SERVER-SETUP.md stays the guide for a new server
- [x] Tests: `DemoSeederTests` (a full ninety-day run and what it made, the empty-database, Owner and
      missing-services guards, `IsAllowedHere` per environment)

---

## Phase 13 — Look, feel and mobile

Deliberately last, and deliberately in one pass. Phases 7 to 9 add whole screens; restyling
before they exist means restyling them twice, while a shared set of components built here would
be built against screens that do not exist yet. The exception is 6.5.2, which builds the bar,
the badge and the primary button early because the board needs them anyway.

**13.1 and 13.2 were built on the branch `task/13.2-visual-language`** (24 commits) and merged into
`main` on 1405/08/01 (2026-10-23), after the SMS releases (see *Release order* at the top).

#### Merged with the SMS work (1405/08/01, asked by the developer)
`main` had moved on by 41 commits (10.7 to 10.18) since the branch last took it in. Merged into the
branch first, then the branch into `main`. Every SMS rule stays as it is; only how it looks changed.
- [x] Conflicts: the header, three visit tables, the two locker boxes, the SMS history and settings
      pages kept the new look and took the SMS work: «تولد» on the board, both histories and the
      visit box (a solid pink `Badge` variant `birthday`, beside `cardio` and `guest`), the resend of
      what Kavenegar cancelled and the automatic resends on «پیامک‌ها», the birthday notice in the
      check-in box
- [x] «تنظیمات پیامک» (built in 10.15 after the look was finished): `PageHeader`, the page's states,
      every box and the «همهٔ پیامک‌ها» box with the page's strip, `SaveRow`, `StaleAlert` and
      `useUnchanged` in its sticky save bar, Persian digits in every number box as typed and as
      loaded (the three rows of «جلسات رو به اتمام», the debt reminder's days, the absence days)
- [x] The SMS credit in the header (10.14) edged like the cheque alert beside it (a faint frame, a
      thick start edge in its colour) instead of a round pill; on a phone only its coloured icon
      (BUSINESS_RULES.md §10 *The credit in the header*), so the cheque alert keeps its words
- [x] On a phone only: the rows of «جلسات رو به اتمام» narrower so each stays on one line; no
      sideways scroll on «تنظیمات پیامک» at 390px
- [x] Tests: the SMS settings' boxes expect Persian digits, one new test types English digits in
      four of them; the credit's colour tests read its edge. README screenshots retaken

Closed 2026-10-23: 2705 backend tests (965 domain, 1740 integration) and 1193 frontend tests green,
zero warnings, lint, `format:check` and production build pass; `npm run e2e` (4, the phone run
included) and `npm run screenshots` pass. No package added, no API change, no migration.

#### Release `20261025-0043-0d08196` (1405/08/03, 2026-10-25, 00:43)
13.1, 13.2 and 14.5, previous `20261023-2305-6bcb031`. Frontend and Caddy files only: nothing in
`src/` changed and no migration, so a rollback to `6bcb031` is safe.
- [x] Before it: every test green (2712 backend, 1193 frontend), `npm run e2e` (4) and
      `npm run screenshots` on 2026-10-24. On the server: `TAG` was `6bcb031`, all three containers
      up, API and Postgres healthy, disk 13% used (50 GB free), 2.9 GB memory available
- [x] `./backup.sh run` → `gym-20261025-004013.dump` (1,088,258 bytes, after 771 KB on 2026-10-20),
      copied to `D:\gymbackups`, both `sha256sum` equal (`f972029d…b38335e`)
- [x] `deploy/release.sh gym@94.184.45.96` → `Released 20261025-0043-0d08196`
- [x] After it, from outside: the panel and `/health` 200, the public page 200, www and the .com
      301. The developer checked the panel on a phone: works. The API log after the release was not
      read that night (the developer's call; no backend change)


### 13.1 Mobile
Not cosmetic. The reception PC is a Windows desktop, but the gym loses power: during an outage
the desk has to keep working from a phone, and the Owner checks the gym from home on one.

Split into three sessions with the developer on 1405/07/20 (2026-10-12), on the same branch as 13.2
(`task/13.2-visual-language`; nothing is released before SMS is live): (a) the frame and the desk,
(b) tables as cards, (c) forms, dialogs and touch. One rule over all of it, set by the developer:
**every change is for the phone only, and the computer's screen is not touched at all.** "A phone"
is below Tailwind's `lg` (1024px), where the side menu becomes a drawer: `max-lg:` in the classes,
`useIsPhone()` in the code. The desk's PC and the backup tablet are wider.

- [x] **13.1a The frame and the desk on a phone** (1405/07/20). Check-in, check-out and the
      board fully usable on a phone, the flows that cannot wait for the power to come back. The
      side menu is a drawer from the right, opened by «منو» at the header's start and closed by
      choosing a page, its ✕, Escape or a tap beside it (Radix's dialog, no new package); the
      menu's rows are finger-sized in it. The header drops the user's name and the word «خروج»; the
      page has a 16px gutter and `h-dvh`, so the browser's address bar does not hide its bottom.
      «ورود با کمد» (BUSINESS_RULES.md §6, decided by the developer while looking at it): a smaller
      title with the name search beside it; under them on one line only free, occupied, guest and
      cardio-only, smaller (no out-of-service count, no legend for «بدهکار» or the long-stay bar);
      no «نقشهٔ استفاده» and no hourly chart (not even asked for); the cabinets wrap three to a
      row, each keeping its six doors, the doors sized to fill the row; every locker first, then
      the desk panel at full width and height, then the reserve places. Measured at 1920px before
      and after: the computer's screen is the same to the pixel. Left for 13.1b: «داخل باشگاه»'s
      table still scrolls sideways (check-out on a phone goes through the map). Tests: the drawer
      (opens, closes on a page and on ✕, absent while the password must change, never opens on a
      computer), the panel's place on each screen, the chart neither drawn nor fetched on a phone,
      and an end-to-end run at 390×844 with touch: check-in and check-out on the map, no sideways
      scroll, the drawer. No package added, no API change
- [x] **13.1b Tables become cards** below the breakpoint instead of scrolling sideways
      (1405/07/20). One rule in the shared `Table` for all eighteen lists, as `max-lg:` classes:
      the headings hide and every row is a card framed like the desk panel (`tone-edge`), its
      thick edge at the start in the page's tone. A cell's `label` (its heading) is drawn before
      its value by CSS, so the computer never shows it; a cell without one (the row's title, its
      buttons) takes the whole line, and an empty cell is left out. Rows that belong together stay
      one card through `joins`: a payment's items under its heading, a cafe order's lines under a
      debt, and every edit panel under its row. The members page, decided by the developer while
      looking at it (BUSINESS_RULES.md §2): the search beside the title with «عضو جدید» under them,
      and the six filters on one line. Cards have 12px side padding on a phone instead of 24px.
      Found on the way: the dashboard's charts widened the whole page on a phone (a grid column
      with no minimum), now held to the screen; the attendance heatmap still scrolls sideways in
      its own box, on purpose. Measured at 1920px before and after on thirteen pages: the same to
      the pixel, except what moves by itself (the long-stay bars and an animated door on the map).
      Tests: a label stays out of the cell's text, and everything a label
      or a join adds is `max-lg:` only; an end-to-end run at 390×844 checks out from a card on
      «داخل باشگاه», with no sideways scroll there or on the member list, and the filters on one
      line. The phone e2e now measures the frame's scrolling column too (the window alone never
      showed sideways scroll), and its «بستن» taps name the text button, since the dialog's ✕ has
      the same name. No package added, no API change
- [x] **13.1c Forms and dialogs** open full-screen on a phone, including the service-charge panel
      from 6.5.2; touch targets, and the Jalali date picker and MoneyField on a real phone keyboard
      (1405/07/21). Decided by the developer: only a box that holds a form fills the screen
      (`fullScreenOnPhone` on `DialogContent`: check-in and check-out, the visit, the cafe, هوازی
      and the sales); a short confirmation and a sale's "saved" message stay a card. In a full
      box the row of buttons (`dialogActionsClassName`, also on `SaveRow` and the desk's
      `ConfirmButtons`/`CloseButton`) stays at the screen's bottom while the form scrolls, and the
      ✕ stays in the corner. The row's classes act only inside a box marked `data-phone-full`
      (Tailwind's `in-*` variant), so a form shared with a page carries them harmlessly. Touch, on
      a phone only: buttons 44px (small ones 40px), inputs, selects and the date's three boxes
      44px, the date list's rows taller, the ✕ and the date's clear button 40–44px targets. The
      eight problems found on the locker screen after 13.1a, all chosen by the developer: the
      visit's buttons and the cafe's total and «ثبت» stay at the bottom (1, 3); «تسویه یکجا»
      scrolls its form into view (2); doors two cabinets to a row, about 77px, with the holder's
      name (4, chosen over numbers only); the name search's result under the box (5); the move
      map fills the screen (6; moot once moving left the phone, below); the reserve places three to a row (7); amounts, the check-in time
      and a found member's mobile number never break in the middle (8). Then, looking at it, the
      developer took «جابه‌جایی کمد» and «تاریخچه امروز این کمد» off the phone on every page
      (`max-lg:hidden`), which leaves the visit's bar one row: «ثبت خروج» and «لغو ورود»; and
      on a phone «ورود مهمان» and «ثبت ورود مهمان» in the guest's blue, «خارج از سرویس کردن این کمد» red-edged, the visit's name
      larger and bold. The cafe's two columns
      start at `lg` instead of `md` (the same on every computer). Measured at 1920px before and
      after (`git stash`) on eighteen pages and ten dialog steps: the same to the pixel, besides
      the pulsing dot and two new wrappers that sit exactly where their content was. Tests: the
      full box's classes are `max-lg:` only and the button row's act only inside it; «تسویه
      یکجا» scrolls into view on a phone and not on a computer; an end-to-end run at 390×844 with
      touch: the check-in, visit, هوازی boxes fill the screen with no sideways scroll, the move and
      history buttons are absent, «ثبت
      خروج» and the check-out's confirm are on screen unscrolled, an amount typed in Persian
      digits is grouped and spelled out, a birth date is chosen by touch. The real keyboard on a
      real phone is left to the developer (`npm run dev -- --host`). No package added, no API
      change

#### 13.1 follow-up: three small things on the computer (asked by the developer, 1405/07/21)
Found on the computer while 13.1 was measured, and left alone then because 13.1 changed the phone
only. The developer asked for all three, as suggested:
- [x] A date and time read «۱۴۰۵/۰۷/۲۰، ۲۰:۵۱» with the Persian comma. ICU joins them with a Latin
      one, so `formatDateTime` puts the two together from their parts, like `formatLongDate`; every
      table and page that shows a moment changes at once
- [x] The «تسویه یکجا» receipt's button says «باشه». In the visit box the box's own ✕ is «بستن»
      too, and this button closes only the receipt
- [x] Plain number boxes show Persian digits as they are typed, as `MoneyField` does:
      `withPersianDigits` in `lib/forms.ts` wraps a `register`, rewrites English and Arabic digits
      and puts the caret back. On the custom plan's «تعداد جلسات» (the one found) and, the same gap,
      the instalment's two numbers, the sale's quantity and the SMS settings' threshold. What is
      sent does not change: the parsers already accepted both
- [x] Tests: `withPersianDigits` (English and Arabic digits, the caret in the middle, other
      characters left alone), the comma in `formatDateTime`, the receipt's «باشه». No package, no
      API change

#### UX review fixes (asked by the developer, 1405/07/21)
A review of the running app (the check-in timed step by step, a contrast and font-size scan of
seven pages in both themes) found twelve things; the developer asked for all of them. Decided with
the developer: the card after check-in shows both plans, labelled; a session count means
*remaining* everywhere; the renew date stays the server's, only its text is tidied; «سود خالص»
first on the dashboard.
- [x] After a check-in that took the plan's last session while a plan is queued, the box said
      «۶ از ۶» for the queued plan. It now says «این ورود آخرین جلسهٔ اشتراک … بود؛ ۰ جلسه مانده» and
      labels the plan below «اشتراک بعدی (در صف)», in the check-in, the visit and the check-out
      boxes (`useMemberSubscription` finds the visit's plan in the current card's lookback)
- [x] The locker box's matches say what the check-in will meet: «بدهی …», «پلن تمام‌شده»,
      «جلسات تمام», from what the member list already returns
- [x] The second click of a double click (`detail` above 1) is dropped on the desk's confirm
      buttons and the single-visit sale (`singleClick`): each step put its main button under the
      last one, so a double click on a member could confirm, and a third could sell
- [x] «X از Y» is «remaining of total, مانده» everywhere: `SessionsBar` (its bar now empties), the
      subscription history, the visit box (its extra «… جلسه مانده» line went)
- [x] ↓ ↑ and Enter in the locker box's search choose a member (Enter alone with one match).
      Enter still never confirms, and the result box still closes only by hand (both decided
      earlier, left as they were)
- [x] The birthday pink as text: `--party-pink-ink`, 5.75:1 on white (was 2.58). Menu group
      headings and the gym's name 11.2 → 12px, all at full muted contrast (5.24:1); the name on a
      locker door 11 → 12px
- [x] Dashboard: «سود خالص» is the first card
- [x] Member debt card: «جزء به جزء» right beside the amount
- [x] Renew: plan, amount (bold) and start on three short lines instead of one paragraph
- [x] «خروج» on a member row is «ثبت خروج», as elsewhere; the header's is «خروج از حساب»
- [x] Tests: the hints, the keys, the double click, both check-in cards; the session-count and
      dashboard-order tests follow the new wording and order. No package, no API change
- [x] Follow-up (asked by the developer, 1405/07/22): the session count is back to *used*, as
      before the review, and only «۴ از ۱۲» everywhere (first written «۴/۱۲», changed the same day) (`formatSessionsUsed`): `SessionsBar` (its bar
      fills again), the visit and check-in box, the subscription history. Orange still marks 3 or
      fewer left (§7), now also in the visit box, which was red. Tests follow the wording
- [x] Follow-up, same day: in the locker box's matches the phone never breaks onto two lines and a
      long name ends in «…» (the whole name on hover), on the computer too
- [x] Follow-up, same day: every tag is solid again, as before 13.2i (one «پرداخت‌شده» was edged,
      another filled). Same colours as the edged ones (green, red, grey, amber for running out),
      plus the `Badge` variants `warning`, `cardio` («فقط هوازی») and `guest` («مهمان»); «لغو شده»
      and «ابطال شده» red everywhere. `stateEdge` stays for the rows' buttons. The dashboard's
      change tags («… بیشتر از بازهٔ قبل») stay edged

### 13.2 One visual language
Split into four sessions with the developer on 1405/07/19 (2026-10-11), in this order: (a) the
foundation and the frame, every page on the shared components; (b) the coloured dashboard; (c) the
edit forms' save behaviour; (d) the font and figures, a last look at every screen in both themes,
new README screenshots. The brand colour, chosen by the developer the same day: a deeper blue, kept
apart from the green (free, paid, profit) and the red (held, debt, loss) that mean something on
every screen, rather than the gym's green or a neutral black.

- [x] **13.2a Foundation and frame** (1405/07/19). Tokens in `index.css` for both themes: a cool
      off-white page with white cards, greys leaning to the brand blue, the deep blue brand
      (`--primary`), `--sidebar`, three shadows (`shadow-card`, `shadow-raised`, `shadow-overlay`),
      a larger radius, a dialog that fades in (not for anyone who asked for less motion). The frame:
      a sticky header with the gym's logo on the brand blue, «مدیریت باشگاه» and «باشگاه پاسارگاد»,
      the user's initial; the side menu in five titled groups (پذیرش، فروش بوفه، مالی، مدیریت، حساب
      و سیستم) in the order it always had, sticky beside the page; compact enough (rows 32px, the
      clock on one row) that the whole menu fits a 900px-tall screen with no scrollbar (asked by
      the developer). A window under 820px packs it tighter (the `short:` variant, rows 28px), so
      a small laptop or a zoomed page still fits it; one shorter still shows a thin scrollbar
      beside the menu (hiding the bar was tried and dropped: nothing showed there was more below). Shared components: `PageHeader`
      on every page (title, a line on what the page is for, its buttons), `Table` for all eighteen
      lists, `LoadingState`, `EmptyState`, and `Alert` with an icon per kind. The locker map's look
      (§6) is untouched. No package added, no API change
- [x] Colour, typography and spacing tokens; every screen built from the same components (13.2a)
- [x] **13.2b The coloured dashboard** (1405/07/19). Brought back from the tag
      `dashboard-colour-v1` as it is, not redesigned (`docs/design/dashboard-colour.md`): the green
      banner with the logo and the range pills (kept green, not the brand blue: chosen by the
      developer the same day), a tone and an icon per card, list and chart, the receivables in one
      card with a bar by age, the skeleton cards while loading. The content made since the tag
      stays: «دریافتی متفرقه» gets a new `--tone-rose` and the Package icon, and the staff table
      keeps the shared `Table` of 13.2a. The cards use 13.2a's `shadow-card` and `shadow-raised`
      instead of their own shadows. No package added, no API change
- [x] Decide whether the whole app gets a dark theme: yes, as a switch in the header, light by
      default (6.5.22)
- [x] The Persian font renders numbers and text consistently across screens (13.2d)
- [x] Empty states, loading states and error states that look deliberate (13.2a, 13.2d)
- [x] **13.2d Font, figures and a last look** (1405/07/19). Every page read in the browser for digits
      that reach the screen unformatted: two did, the sessions column of a member's plans («1 / 21»,
      now through `formatNumber`) and the four threshold boxes of «تنظیمات پیامک» (now filled with
      `toPersianDigits`, like the instalment boxes). Every thousands separator is the Persian «٬»,
      no Arabic-Indic digit anywhere, and every element is set in Vazirmatn, charts included. The
      four pages that still said «در حال بارگذاری…» or their error as grey page text (ویرایش عضو,
      پروفایل عضو, تنظیمات قیمت, تنظیمات پیامک) use `LoadingState` and a red `Alert` like every
      other page; the app-level guards keep `PageMessage`. The light screenshots showed one fault in
      the restored dashboard: on a 1440px screen «بدون تغییر نسبت به بازهٔ قبل» ran into the
      breakdown's «انتقال»; the change line now keeps clear of the breakdown column like the figure
      and the hint do. New README screenshots in both themes
- [x] Every edit form saves the way «تنظیمات پیامک» does since 1405/07/16 (asked by the developer):
      «ذخیره» always enabled; pressed with nothing changed it sends nothing and says «تغییری
      نداده‌اید»; every outcome (saved, nothing changed, someone else saved, a server error) is shown
      beside the button, not at the top of a page the user has scrolled away from; an edit clears it.
      Forms that add something keep their own messages
- [x] **13.2c Edit forms' save behaviour** (1405/07/19). The SMS page's pattern made shared:
      `SaveRow` (the buttons and the last outcome beside them, one at a time: someone else saved, a
      server error, nothing changed, saved), `StaleAlert`, and `useUnchanged` (the request the
      values would make against the one they opened with, so «۷۵٬۰۰۰» over «75000», or a value
      changed and put back, is no change). On: تنظیمات پیامک, تنظیمات قیمت, ویرایش عضو, ویرایش
      هزینه, ویرایش چک و قسط, ویرایش محصول بوفه, ویرایش مبلغ خدمت, and the two category renames
      (whose one-line «تغییری نداده‌اید» sits right under the box and its buttons). Forms that close
      on a save keep closing, with the message they showed before (the developer's choice, the same
      day); «تغییرها ثبت شد» beside the button is for the two settings pages, which stay open. A
      form shared by adding and editing takes `editing`; adding is unchanged. No package added, no
      API change
- [x] **13.2e Colour on every page** (asked by the developer, 1405/07/19: only the dashboard is in
      colour). Its own session, on `task/13.2-visual-language`, before 13.2 is released, so the panel
      changes once. Confirmed by the developer the same day: level 1 (level 2 asked after seeing
      it), the tones of the table below, the brand blue for the active item, and the strip on
      **every** card (not only the main ones). Built: the menu in `app/navigation.ts` with a tone
      per group and `sectionFor`; `AppShell` sets `--tone` on `<main>` and hands the menu item's
      icon to `PageHeader` (`PageSectionContext`); the menu's icons in their group's tone with a dot
      by each group's title; `PageHeader`'s icon in a tinted square (grey in «حساب و سیستم»); every
      `Card` with a 4px strip in the page's tone (`tone-strip`, a background, so no dropdown inside
      a card is cut off), the dashboard's two own-coloured cards opted out (`accent={false}`). Asked
      by the developer while looking: the dashboard's banner and range pills from green to violet,
      the colour of «مالی» beside it. Tones moved to `lib/tone.ts`. No package added, no API change
- [x] **13.2f Level 2 and a modern side menu** (asked by the developer, 1405/07/19, with a picture
      of a glowing menu to take ideas from, not to copy). Level 2 of the 13.2e plan: `EmptyState`'s
      icon circle in the page's colour (`tone-soft` and `tone-ink` now fall back to grey without a
      `--tone`), and a shared `StatTile` (`components/StatTile.tsx`) for the totals of «چک و قسط»
      (three tiles over the line that explains them) and of «تاریخچه» (each tab's totals), with
      the same accessible names as before. The side menu became a floating panel: the gym's logo
      and name moved from the header into it, above the clock and the menu; a 1px edge from the
      brand blue into violet, a soft shadow by day and a blue and violet glow at night (tokens
      `--sidebar-edge-*`, `--sidebar-glow`, utility `sidebar-panel`); group titles in their own
      colour; the active item a brand-blue gradient with a faint ring and a bar on its start edge.
      The header covers only the content column. The whole menu still fits a 900px-tall window
      (it needs about 860px, as before). No package added, no API change
- [x] **13.2g The sign-in page and the last loose ends** (asked by the developer, 1405/07/19, after
      a look for what 13.2 had left; mobile and the public site put aside for now). The sign-in page,
      untouched since Phase 1, takes the frame's look: the logo in the menu's blue-to-violet square
      over «باشگاه پاسارگاد», a soft blue and violet glow behind the card, the card raised with a
      blue-to-violet top edge. The app-level guards: «در حال بارگذاری…» with the turning circle
      (`PageLoading`), «اجازهٔ دسترسی به این بخش را ندارید.» under a lock in a circle (`PageMessage`).
      The member's profile, the one working page without `PageHeader`: the name is its title, the
      active/inactive badge (and, when inactive, why it matters) the line under it, «ویرایش» and
      «غیرفعال‌سازی» its buttons, the details in a card «مشخصات»; its three empty lines (no visit,
      no subscription, no debt) are `EmptyState`s. Found while looking: the profile's «اشتراک‌ها»
      table, the one list whose rows were still bare `<td>`s, ran its start date, end date and
      sessions together with no space between them; its rows now use `TableRow` and `TableCell`
      like every other list. The friendly message during an API-only restart
      (Phase 5's note): a 502, 503 or 504 now reads «سرور در حال راه‌اندازی دوباره است؛ چند لحظه
      دیگر دوباره امتحان کنید.» on every form and page, the sign-in page included, instead of the
      general error. Unchanged: a session whose refresh hits the restart still goes to the sign-in
      page. No package added, no API change
- [x] **13.2h Page by page, from the developer's notes** (asked by the developer, 1405/07/20: the
      panel did not read as one design). Three mock-ups of the locker page were drawn first and all
      turned down; the developer then marked up screenshots on a canvas instead, and each note is
      applied in the code and shown back as a new screenshot. One or two pages done together this
      way, then the rest follow the same rules. Done so far, on «ورود با کمد» and the frame:
      a banner like the dashboard's (`PageHero`) in the page's menu-group colour, darkened only in
      lightness (`hero-tone`), slim, the gym's logo at its far end, the lockers' counts on a card
      inside it with the name search and «نقشهٔ استفاده» at that card's end; under each menu group's
      title a line in its colour that drops from the dot and runs straight to the far edge; a 48px
      header and less room above the page; the desk panel's top line in the banner's gradient.
      Then, the same day (the menu "did not belong to the page beside it"): the side menu lost its
      floating panel, edge and glow and sits on the page's own colour with no line beside it, its
      logo row as tall as the header so the header's line runs under it; group titles and icons
      grey, the colour only on each group's dot and line; the menu's marks («به‌روز شد»,
      «آزمایشی», «جدید») and the user's initial removed. One edge for everything, like a locker
      door's (`tone-edge`): a faint frame and a thick start edge in the page's tone, on the active
      menu item, the banner (now one slim card-coloured row, no fill or glow, the logo masked in the
      tone; `hero-tone` removed), the name search, «نقشهٔ استفاده», «ورود بدون کمد» and the hourly
      chart's legend (now beside its title). Frameless on the page's colour with only that edge: the
      doors (BUSINESS_RULES.md §6: no frame or face of their own), the desk panel, the open «ورود
      بدون کمد» box, the hourly chart, and a `Card` with `edge`. A free door tinted faintly green
      from its corner and its number a soft grey; the «بدهکار» tag red letters on a faint red (§6).
      The header: the cheque alert at the end, edged orange (red past its date), then the user, the
      theme and «خروج» in one box. «داخل باشگاه», «تاریخچه» and «اعضا» take the banner (the
      members' search and «عضو جدید» on it) and `Card edge`; `StatTile` is edged too (so «چک و
      قسط»'s totals as well). Found and fixed: the hourly chart's screen-reader table (`sr-only`
      on a `<table>`, which does not collapse) made the page about 685px taller than the layout, so
      the sticky menu was pushed up at the bottom of the locker page; the table is now inside a
      hidden `<div>`. The average's label («میانگین ۱ دوشنبه باز در ۴ هفتهٔ گذشته») stays as it is,
      once explained (the developer's choice). Left: the rest of the pages. No package added, no API
      change
- [x] **13.2i Pages in the panel's look: «داخل باشگاه», «تاریخچه», «اعضا», then «فروش بوفه»** (asked by the
      developer, 1405/07/20–21, from marked-up screenshots). The rules, now in `web/src/lib/edges.ts`
      so every page draws them the same way: a table row is edged at its start in the page's tone
      (`tone-row-edge`, a curved bar on the first cell; a history settlement spans its items with
      one); a row's buttons and tags have no fill and a thick edge at their end in a state's colour
      (`stateEdge`: green for «ثبت خروج», «داخل باشگاه», «پرداخت»/«پرداخت‌شده»; red for «لغو ورود»,
      «پرداخت‌نشده», «استرداد», a member's debt and «تک‌جلسه»; amber for «پلن تمام‌شده»; grey for
      «خارج شده» and «پرداخت جزئی»); filter boxes (dates, member, the dropdowns, the members'
      search) sit on the page's colour, edged in the tone with the thick edge at their end
      (`filterEdge`, `tone-edge-end`), each as wide as what it holds; the chosen tab looks like the
      active menu item (start edge) and the chosen choice of a filter group like a filter box (end
      edge, `choiceClass`). The history's payment-status tag is edged there only (`edged`), the
      cafe, profile and locker box keep the filled one for now. «عضو جدید» is edged in the tone on
      the banner. Shared changes: the date calendar floats over the page instead of pushing the
      table down, on the page's colour with the tone's edge; a `<select>`'s open list is styled
      where Chrome allows it (customizable select, 135 and later: the page's colour, the tone's end
      edge, the chosen row in the tone; older browsers keep their own list); the banner's logo
      sits at its far end on every page; the page column scrolls instead of the window, so the
      scrollbar is on the left, away from the menu (the column is `relative`, so the hourly chart's
      hidden text cannot make the window taller). Kept as asked: «لغو ورود» stays on every row
      (the 30-minute window is checked by the API only). Left: the member profile and the other
      pages, then the light theme, which this work was not checked in: the tone's edge, mixed with
      the near-black text colour, turns almost black there, and the page and the cards are nearly
      the same white. Then «فروش بوفه»'s three pages the same way (asked by the developer,
      1405/07/21: "exactly like the reception pages"): the banner on each, the other cafe pages'
      links on it edged in the tone like «عضو جدید» (`toneAction`, the members' page moved onto it);
      `Card edge`; the product and member searches, the date boxes and «نمایش دسته‌بندی» as filter
      boxes; «فقط پرداخت‌نشده — مهمان» a filter choice instead of a checkbox; each product on the
      till a locker door (start edge in the tone, its count in the cart an edged tag); the orders'
      and the menu's rows edged, their tags and buttons in `stateEdge` («پرداخت‌شده», «موجود»,
      «ثبت پرداخت» green; «پرداخت‌نشده», «لغو شده», «لغو», «حذف» red; «ناموجود» and «مهمان» grey); a
      category carries only «ناموجود», no «موجود» on every shelf (asked by the developer).
      Through the shared parts, the member profile's orders and the locker box's product buttons
      take the same look. A form's main button («ثبت سفارش», «افزودن», «افزودن محصول», «ذخیره») edged in the tone too
      (`toneButton`, asked by the developer: the blue was the one colour out of place), and the new
      product's box edged like the cards. A banner's tools sit at its far end, beside the logo, on
      every page (asked by the developer for «بازگشت به بوفه»). The menu's
      group line and dot are now drawn in the edges' colour (`tone-ink`) instead of the raw tone,
      so «فروش بوفه»'s line matches its pages (asked by the developer). The tone and the text colour
      are now mixed in `oklab` instead of `oklch`, which had pulled the orange towards pink; every
      group's edges keep their own hue. The header's cheque alert, while a payment is only close, is
      a new `--tone-yellow` instead of the amber `--warning`, so it is not read as the cafe's orange
      (both asked by the developer; `--warning` itself is unchanged). Then «مالی»'s three pages
      the same way (asked by the developer, 1405/07/21: "like «پذیرش» and «فروش بوفه»"). «هزینه‌ها»
      and «چک و قسط»: the banner, «ثبت هزینه» and «ثبت چک یا قسط» on it as `toneAction`, `Card
      edge` for the lists, the new boxes and «دسته‌بندی‌ها»; the expenses' dates and category as
      filter boxes and their total an edged `StatTile`; «چک و قسط»'s status as tabs (start edge)
      and its kind as a filter's choices (end edge); rows edged, tags and buttons in `stateEdge`
      («پاس شد»/«پرداخت شد» and paying green; «در انتظار» amber; «سررسید گذشته», «باطل شده»,
      «ابطال» and «برگشت به در انتظار», which undoes a payment, red; «از چک و قسط» grey); the
      forms' main buttons `toneButton`, the red confirmations («تأیید ابطال») kept as in the cafe.
      The dashboard "exactly like the others" (the developer's choice): the violet banner
      (`DashboardHero`, `--hero-*`) gave way to `PageHero`, the range beside the title; the
      presets and «دلخواه» are a filter's choices under it and the dates filter boxes; the stat
      cards, «کل مطالبات» and its buckets edged like `StatTile`; «خلاصهٔ بازه»'s cards all in the
      page's violet (asked by the developer; `StatCard`'s tone is optional now, and without one it
      takes the page's), except «هزینه‌ها» orange and «سود خالص» green (asked by the developer,
      after trying the sale tiles' colours on the cards of the same name and turning them down);
      «امروز»'s each in its own tone for now; the change since the range before
      an edged tag; the charts,
      «نیاز به اقدام» and its lists `Card edge` / edged, a past-due cheque a red start edge
      instead of a fill; the staff table's rows edged. The coloured version stays in the tag
      `dashboard-colour-v1` (docs/design/dashboard-colour.md). No package added, no API change
- [x] **13.2j The light theme and the member profile** (asked by the developer, 1405/07/21: "the
      dark theme is done, do the light one"). The light theme, without moving the dark one: edges
      and lines (`tone-edge`, `tone-line`) keep the tone's full colour on white and stay mixed
      towards the light ink on the dark page (`--tone-edge-share`); green and amber text uses new
      `--success-ink` and `--warning-ink`, mixed towards the ink on white, where the plain colours
      were too faint to read (amber from about 2.8:1 to 4.8:1); text in a tone stays `tone-ink`.
      The menu's group line leaves the end of its title, bends once and runs to the far edge (a
      second sketch from the developer). Then the member profile, «عضو جدید» and «ویرایش عضو»
      like «اعضا» (asked by the developer, from a marked-up screenshot): full width, the banner
      with the member's name and «فعال», «ویرایش» on it as `toneAction` and «غیرفعال‌سازی» red
      with no fill (green «فعال‌سازی»); «مشخصات» and «بدهی» at the start facing «اشتراک فعلی»
      on a wide screen; every card `Card edge`, the tabs `choiceClass`, every list's rows edged;
      the visit's and subscription's tags in `stateEdge` («باز», «فعال» and «پرداخت» green;
      «جلسات تمام‌شده» amber like «پلن تمام‌شده»; «لغوشده» and «استرداد» red; «منقضی», «فریز»,
      «در انتظار شروع» and «بسته» grey) and the payment status edged; «ثبت پرداخت» and
      «تأیید پرداخت» green, «لغو اشتراک» and «استرداد» red with no fill; «فروش اشتراک», «تأیید
      تمدید» and the member form's button `toneButton`. Kept as they were: «تأیید فروش» and
      «تسویه یکجا», which also open in the locker box, a dialog with no page tone, where a
      `toneButton` would turn grey; the red confirmations. The other pages («مدیریت», «حساب و
      سیستم») keep their look: the developer chose not to change them. No package added, no API
      change

#### 13.2e plan

**The level.** Three were discussed: (1) a colour per menu group, carried into each page's header
and main cards, tables and forms left calm; (2) also the summary boxes as dashboard-style stat
cards and tinted empty states; (3) a banner on every page like the dashboard. Recommended: **1,
with the two parts of 2 as optional steps at the end**; 3 is too much for working screens (the
desk must stay fast, a 160px banner only takes room). *Confirm the level.*

**The rule that bounds it.** Green and red mean something on every screen (free / paid / profit,
held / debt / loss), amber means attention (`--warning`), and the brand is the deep blue. A page's
colour is decoration only: never green, red or amber, always beside words, `aria-hidden` on every
tinted icon. The locker map's look (BUSINESS_RULES.md §6) is untouched; the dashboard keeps its
own tone per card.

**Tones per menu group**, from the dashboard's `--tone-*` (each already has a dark value).
*Confirm:*

| Group | Tone | Why |
| --- | --- | --- |
| پذیرش | sky | apart from the brand blue, calm for the screen used all day |
| فروش بوفه | orange | the same hue as the «بوفه» tile in the locker box |
| مالی | violet | the dashboard's charts section is violet already |
| مدیریت | teal | |
| حساب و سیستم | none (muted grey) | two utility pages |

**Steps**

1. *Shared tones.* Move `features/dashboard/tone.ts` to `src/lib/tone.ts` (`Tone`, `toneStyle`,
   `toneColorStyle`) and update the dashboard's imports; move the tone tokens' comment in
   `index.css` from "the dashboard's accents" to "the panel's accents". No new token.
2. *One source for the menu.* Move `navigation` (groups, items, icons, roles, badges) out of
   `AppShell.tsx` into `src/app/navigation.ts`, add `tone?: Tone` to `NavigationGroup`, and a
   `sectionFor(pathname)` that returns the group and item a path belongs to by its longest
   matching prefix (`/members/new` and `/members/:id/edit` → «اعضا»; `/` matches only itself).
   Unit tests for `sectionFor`.
3. *The page's tone from the frame.* `AppShell` sets `--tone` on `<main>` with `toneStyle` from
   `sectionFor(location.pathname)`, so every page inherits its group's colour without each page
   saying it. A page outside the menu, or in «حساب و سیستم», gets no tone, and everything below
   falls back to the muted look.
4. *Menu.* Each group's icons in its tone (`tone-ink`), its title with a small tinted dot. The
   active item keeps the brand highlight it has now, so "where am I" stays one colour.
   *Confirm: brand highlight for the active item, or the group's tone.*
5. *PageHeader.* An icon in a tinted square (`tone-soft tone-ink`, `aria-hidden`) before the
   title, the same shape as the dashboard's `SectionHeading`. The icon comes from the menu item
   by default (`sectionFor`), so the menu and the page cannot disagree; a page can pass its own.
   The locker page gets it too, above the map, which is not touched. *Confirm.*
6. *Cards.* An `accent` prop on `Card` draws the 4px strip on top in `var(--tone)`, as the
   dashboard's stat cards do. Given to each page's main card(s) only (the list or the form the
   page is for), not to cards inside dialogs or the member profile's smaller cards.
   *Confirm: main cards only, or every card on the page.*
7. *Optional (level 2).* `EmptyState`'s icon circle in `tone-soft tone-ink`; the summary boxes
   (چک و قسط's totals, the history's totals) as dashboard-style stat cards. Each its own step,
   done only if the developer wants it after seeing 1 to 6.
8. *Look and record.* Every page in both themes in the browser (the developer's Chrome forces
   its own dark mode on light pages; check light through `npm run screenshots`), a phone width
   glance, `npm run screenshots` for the README, ROADMAP, ARCHITECTURE's one-visual-language
   rule (the page's tone comes from the frame), LEARNING 13.2e.

**Tests.** `sectionFor` (each route, the nested member routes, `/` not matching everything); the
menu still lists the same items per role (the existing AppShell tests); PageHeader's icon is
hidden from screen readers; no test may look for a class name. Frontend suite, `format:check`,
lint. No package, no API change, no backend file.

**Known limit.** The backup tablet's Chrome 109 cannot show `oklch` or `color-mix` (already true
of the whole app; the fix agreed is a newer browser, not code); the tints simply do not show there.

### 13.4 The panel on the phone's home screen (PWA)
Asked by the developer on 1405/08/03 (2026-10-25), opening the closed panel for it: «نصب» in Chrome
made only a shortcut (Chrome's badge on the icon, a browser tab with an address bar), because the
panel had no manifest. For the Owner's phone and the Staff's, Android and iPhone both. Branch
`task/13.4-panel-pwa`.

Decided by the developer: the **dark** icon (of a dark and a light one rendered for them), the name
**«Management»** under the icon (in full «Pasargad Gym Management»; the members' app of Phase 15
will be «Pasargad Gym»), and Claude's proposals for the rest:
- [x] Icons from the brand logo, in the favicon's bronze on the dark theme's background: 192 and
      512 (`any`), 512 `maskable` (the logo inside Android's safe circle), 180 for the iPhone (no
      transparency there). Rendered once in the installed Chrome with Playwright; no package
- [x] `web/public/manifest.webmanifest`: standalone from `/`, `dir: auto` (English names, Persian
      shortcuts), dark opening screen; three long-press shortcuts (Android only) to pages Staff
      can open too: «ورود با کمد», «داخل باشگاه», «اعضا»
- [x] `index.html`: the manifest, the iPhone's icon and title, `theme-color`; the status bar follows
      the theme (`theme-init.js` before the first paint, `applyTheme` on every switch)
- [x] **No offline mode and no service worker** on purpose: the panel shows money and who is
      inside, which must never be an old copy, and a cache could keep an old version after a
      release. Chrome no longer needs a service worker to install
- [x] Caddy: the manifest as `application/manifest+json` (Caddy has no type for `.webmanifest`),
      `no-cache` like every file outside `/assets`. The CSP (`default-src 'self'`) already allows it
- [x] Tests (integration, reading the files): the manifest's display, names, every icon's real
      size, Android's three icons, the shortcuts, `index.html`'s tags and their order, the
      iPhone's icon, both colours written alike, Caddy's type. Frontend: the status bar follows
      `applyTheme`; every shortcut has an icon (Android may drop one without); the four copies of the
      two colours agree. End-to-end (`install.spec.ts`): **desktop** Chrome's own installability
      check (`Page.getInstallabilityErrors`) finds nothing missing on the production stack, with no
      service worker, the only error being `in-incognito` (Playwright's contexts are off the record,
      where Chrome installs nothing); the manifest and the icons are served with their types.
      `npm run e2e`: the four front-desk tests and the three new ones pass. Android's install, its
      shortcuts and the iPhone's status bar are checked on the phones after the release
- [x] **Released 1405/08/03 (2026-10-25), 03:44, as `20261025-0344-23fdcdd`** (previous
      `20261025-0043-0d08196`), `./backup.sh run` first and the dump copied to `D:\gymbackups`.
      The first `release.sh` stopped at "Building the migration bundle … Build failed": the
      developer's personal site's API was running in another `dotnet` process; with it stopped and
      `dotnet build-server shutdown`, the second run went through (the server is untouched when the
      bundle fails, since nothing is shipped before it). After it, from outside: the manifest 200 as
      `application/manifest+json` with `no-cache`, the icons 200 `image/png`, the panel's page carries
      the manifest and `theme-color`, the panel and `/health` 200, the public page 200, www and the
      .com 301
- [x] The developer's Android phone (Samsung, 1405/08/03): the first install gave the dark icon
      and «Management» but with Chrome's badge: Google's WebAPK server did not answer from Iran and
      Chrome fell back to a shortcut. Installed again with a VPN on: the app, without the badge. The
      steps are in docs/DEPLOYMENT.md *The panel on a phone*
- [x] The Staff's phones, by those steps (Android with a VPN for the install; an iPhone in Safari,
      signed in once inside the app); the three shortcuts on Android and the iPhone's status bar
      looked at: everything works (the developer, 1405/08/03). 13.4 is done

Not changed: every screen. Only `<head>` tags and files nobody sees in a page, so the computer's
screens stay as they are; a desk computer's Chrome may now offer to install the panel too.

Closed 2026-10-25: 2723 backend tests (965 domain, 1758 integration; 11 new) and 1194 frontend tests (1 new)
green, zero warnings, lint, `format:check` and production build pass; `npm run e2e` (7, 3 new)
passes; `code-reviewer` found nothing to fix and four improvements, all applied (shortcut icons,
one test for every copy of the colours, the iPhone's status bar and the desktop-only e2e said as
they are). No package, no API change, no migration; nothing in `src/`, so a rollback to
`20261025-0043-0d08196` is safe.

Queued by the developer the same day, not started:
- **The locker map on a phone:** the developer asked whether smaller doors would fit the map on one
  screen. The doors are about 77px with the holder's name under the number (13.1c, the developer's
  choice over three cabinets to a row with numbers only); smaller doors would lose the names. To be
  looked at again from a screenshot with occupied lockers before anything changes

### 13.5 Today's summary on the Owner's phone (خلاصهٔ امروز)
Asked by the developer on 1405/08/03 (2026-10-25), right after 13.4: a home-screen widget is
something a web app cannot have, so a page instead, one press from the icon. Branch
`task/13.5-live-summary`. Rules: BUSINESS_RULES.md §12 *Today's summary*.

Decided by the developer, from a mock-up at a phone's width (light, dark and Android's long-press
menu): the figures are «داخل باشگاه» now, «ورود امروز», «دریافتی امروز» and the plans and single
visits sold; **Owner only**; a page of its own in the menu plus a long-press shortcut, the first
screen staying the locker map. Asked when the page opens, when the phone comes back to it and on
«به‌روزرسانی», **never on a timer** (first proposed every 15 seconds; the developer asked why it could
not simply ask on opening, and chose that with a button). Claude's proposals, confirmed: guests
count as inside, said under the figure; a Staff member who opens the shortcut lands on the locker
map, not on a refusal.
- [x] `GET /api/reports/today` (Owner only, in the reports group): the money and the visits come
      from the dashboard's own handlers for a range of one day, as the daily report SMS does, so the
      three never disagree; "inside" counts open visits in one query, guests apart
- [x] «خلاصهٔ امروز» at `/today`: the menu's «مالی» group for the Owner; one wide card for who is
      inside, one for the money, three small ones side by side; the time of the figures at the top;
      a failed refresh keeps the figures and says how old they are. `refetchOnWindowFocus` for this
      query only (the app turns it off for the desk)
- [x] `RequireRole`'s `otherwise`: Staff are sent to the locker map from `/today`
- [x] The manifest's fourth shortcut, «خلاصهٔ امروز», first in the list
- [x] Tests: integration (a busy day: one inside, one left, one cancelled, a guest, matched against
      the dashboard's reports; nothing yet gives zeros; Staff 403; no token 401; the manifest's
      shortcuts); frontend (the figures in Persian digits, no guest line without guests, «به‌روزرسانی»
      and the page becoming visible each ask again, a failed refresh keeps the figures, Staff sent
      to the map without a request, the menu item for the Owner only)
- [x] The page shown to the developer at a phone's width with real-looking figures, before the
      release (asked by the developer). Light, dark and the menu, from the screenshots' demo stack;
      the developer renamed the button «تازه کن» to «به‌روزرسانی»
- [x] `code-reviewer`: nothing to fix; applied: the shortcut sends to the locker map only when the
      role is known (a failed `/me` keeps the Owner on the page), the date stays on screen when a
      refresh fails (figures left from yesterday cannot pass for today's), and a test that a visit
      still open from yesterday is inside but no check-in today
- [x] Released 1405/08/08 (2026-10-30) as `20261030-0329-ad005a3`, with Phase 15's Release 1
      (the record is under Release 1). Then the Owner's phone. The page is
      there at once (menu); the new long-press shortcut needs Android to rebuild the installed app,
      which Chrome does through the same Google server as the install (13.4), so from Iran it may
      take opening the app with the VPN on once, or installing again with it (docs/DEPLOYMENT.md
      *The panel on a phone*). An iPhone has no long-press shortcuts

Closed 2026-10-25: 2728 backend tests (965 domain, 1763 integration; 5 new) and 1202 frontend tests
(8 new) green, zero warnings, lint, `format:check` and production build pass. No package, no
migration; one new endpoint, read only, so a rollback to `20261025-0344-23fdcdd` is safe.
`npm run e2e` and `npm run screenshots` are left for the release night.

---

## Phase 14 — The public site (سایت اصلی)
Moved out of Phase 13 (it was 13.3) on 1405/07/26 (2026-10-18), asked by the developer: the public
site at `pasargadgymplus.ir` is its own work and has **no link to the panel** for now; the developer
says when something does. Static, no API. Its work goes on its own branch and is released on its
own, never inside the SMS release (*Release order* at the top). 14.0 is what was built and released;
the open work is 14.1 onwards.

### 14.0 Built and released (was 13.3)
- [x] Replace the placeholder on the apex with a real page for the gym: hours, address, contact,
      services. Static, no API. Live since the release of 2026-10-15
      - 1405/07/22 (2026-10-14), branch `task/13.3-public-site`: first page built (direction "Stone and
        steel"), buttons still do nothing; placeholder Unsplash photos in `web/public-site/img/`, to be
        replaced by the gym's own; address, telephone and Instagram still «به‌زودی». The public CSP
        now allows the site's own script (`script-src 'self'`). Not released.
      - Same day, second pass: a hero slider of athletes (4 s, arrows, swipe) between two layers of
        drawn bronze smoke, the background lit by the pointer; the real logo (the panel's); photos for
        every service (massage and analysis still «عکس به‌زودی»); a wide photo; a schematic plan of the
        1000 m² hall with each zone's floor; the phone's bottom bar. Services and floors from the gym.
      - 2026-10-15, third pass: the plan is now the gym's own drawing (lobby, rooms, walls, two doors)
        and a walk on scroll: the stage stays on screen, a bronze line goes from the door through 13
        stops (bodybuilding four, CrossFit two), the lit room's photo fills the screen and its name
        rises in; a click on the plan goes to the nearest stop. One hard rubber floor everywhere. The
        address and telephone are in (tel: links); Neshan/Balad links and Instagram still to come.
        Every service has a photo (massage and analysis added); `tour-*.webp` are 1920×1080 crops for
        the stage.
      - Same day, by the developer: «امکانات» and the tour showed the gym twice, so they are one
        section now, «امکانات و فضای باشگاه»: each stop's line is its service's description, the
        list of services and its photos are gone. Floors: club rubber everywhere. The opening
        line mentions the air («هوای خنک و تازه»), nothing more about it on purpose.
      - Same day, from the gym's next drawing: «استیج فیگور», a narrow room on the right wall above
        CrossFit (which got smaller), is stop ۱۲ of the walk; the walk now has 14 stops. The opening
        line is the developer's own, with its four points in a row of signs that draw themselves
        and move (a hall, a lamp, a door at ground level, a fan); the numbers sit on barbell plates.
      - Same day: a «ثبت‌نام» button in the top bar (phone and computer). It does nothing yet; what
        it opens is the member accounts phase below.
- [x] Released in `20261015-1423-4f9347d` (previous `20261010-2339-7ebfb0d`) on 2026-10-15 at
      14:23, by day at the developer's choice: the panel's look did not change (nothing of 13.2's
      branch is in `main`); it also carries 6.5.37 and the SMS settings wording. Before it: e2e
      green, frontend 1018/1018, lint, format and build clean, backend Release build with no warning,
      2190 of 2191 tests (the one red is the demo seeder's, below in Phase 12; it never runs on the
      server), screenshots retaken (`4f9347d`). `./backup.sh run` first →
      `gym-20261015-141449.dump`, copied to `D:\gymbackups`, both `sha256sum` equal. No migration.
      After it, from outside: `pasargadgymplus.ir` 200 with the new page, `Cache-Control: no-cache`
      on the page and `site.js`, `www.` and `.com` 301 to it, the panel and `/health` 200, no error
      in the API log. A rollback to `7ebfb0d` is safe: the schema did not change. The first
      `release.sh` run stopped before reaching the server: a local `dotnet run` of the API locked
      `bin/Debug` and the migration bundle could not build
- [x] Released in `20261016-1717-7ed7006` (previous `20261015-1423-4f9347d`) on 2026-10-16 at
      17:17, by day at the developer's choice: the public site's phone fixes, the six faceless
      slides, «پاسارگاد پلاس» without «جیم», calisthenics; the panel only gained its tab icon. No
      migration, so a rollback to `4f9347d` is safe. Before it: frontend 1018/1018, lint, format
      and build clean, e2e green, screenshots retaken (`7ed7006`); no backend test, the backend
      unchanged since the last release. Server first: API and Postgres healthy, 50 GB disk and
      2.8 GB memory free. `./backup.sh run` → `gym-20261016-171258.dump` (593 KB), copied to
      `D:\gymbackups`, both `sha256sum` equal. After it, from outside: the public page 200 with the
      new content, `site.css`/`site.js` `no-cache`, the panel, its icon and `/health` 200, `www.`
      and `.com` 301.
      - Found after it: a phone that had seen the site kept showing the old slides. The photos have
        no `Cache-Control`, so a browser guesses how long its copy stays fresh (hours), and the new
        slides kept the old file names (my miss: only the page, site.css and site.js were checked).
        Built the same day, for the next release: `no-cache` on every file of the public site in
        `deploy/Caddyfile`, and `web/Dockerfile` stamps each address in the page with its file's
        fingerprint (`?v=`), so even a phone holding an old copy fetches a changed file. Checked
        in a local build: 53 addresses stamped, none left plain, `caddy validate` passes, all 35
        photos load on a phone and a computer
- [x] Released in `20261016-1747-c6ff9ec` (previous `20261016-1717-7ed7006`) on 2026-10-16 at
      17:47, half an hour after the one above, to fix the stale photos it showed: `no-cache` on
      every file of the public site and a fingerprint (`?v=`) in each address of the page. Only
      `deploy/Caddyfile` and `web/Dockerfile` changed; no migration, a rollback to `7ed7006` is
      safe. `./backup.sh run` first → `gym-20261016-174554.dump` (595 KB), copied to
      `D:\gymbackups`, both `sha256sum` equal. After it, from outside: the page's addresses all
      stamped (`slide-1.webp?v=b45d33dca8`, none plain), the page, site.css, the photos and the font
      `no-cache`, a photo asked again with its ETag answers 304; the panel and `/health` 200,
      `www.` 301. The developer's phone, which kept the old slides, shows the new ones
- The server's restart, noted here on 2026-10-16, is now item 4 of *Release order* at the top
- Queued by the developer on 2026-10-15 (what is still open is 14.1 and 14.2):
  - Trainers (مربیان), open in 14.1: the gym has two or three; one card each (photo, name, specialty,
        experience). The gym sends the names and photos later. Later still, a member picks a trainer
        (that needs the member accounts phase). The developer: "we have to work on it a lot"
        - 2026-10-15: the stage is built (section ۰۵): three bronze cards under one light, the one in
          front tilts with the pointer and turns over on a tap (certificates, honours, hours at the
          gym, «انتخاب این مربی، به‌زودی»); arrows, keys and a swipe go round. Every detail says
          «به‌زودی»; the placeholder photos are athletes seen from behind, so no stranger's face
          stands under a trainer's name. Waiting for the gym's names, photos (portrait 4:5, one
          plain dark wall for all) and details
  - [x] Shop (فروشگاه): a showcase of the categories (protein, creatine, supplements, shakers and
        bands, sportswear, perfume), with photos and no prices
        - 2026-10-15: built (section ۰۶): a phone swipes one row of tall shelves, a computer sees a
          grid with protein big; on hover the photo comes closer and a band of light crosses it.
          Placeholder Unsplash photos without a brand on them. Same day, by the developer: no «استعلام
          قیمت» on the shelves; the wide photo «۱۰۰۰ متر. بدون ستون.» and «بدون ستون» in the plan
          removed
  - Neshan and Balad links for «مسیریابی», open in 14.2
- [x] Before the next release, check these first (found by the developer on 2026-10-15; the release of
      that day is live with them):
  - [x] The photos are the computer's photos, and a phone crops them to its tall screen, so they show
        far too zoomed in (the tour's `tour-*.webp` are 1920×1080: a phone sees a narrow strip of
        each). Likely a tall crop per photo for the phone (`<picture>` with a `max-width` source)
        - 2026-10-16: each stop has a 900×1600 `*-tall.webp` cut from the same Unsplash original
          (three with a focus point chosen by eye: the door, bodybuilding 1, analysis), picked by
          `<picture>` below 900 px. The developer chose this over a framed wide photo: the stage
          stays full-screen, and the gym's own photos will need both cuts. The hero's two wide
          slides gained nothing from a tall cut and stay as they are
  - [x] The tour's plan is so small on a phone that its rooms cannot be told apart
        - 2026-10-16: first a window on half the plan that followed the walker; the developer found
          it far too big and wanted the whole plan on screen, so the camera went. Now the whole
          plan nearly edge to edge, every name drawn as large as its room allows (the developer
          wanted the small rooms named too); the figure stage says «فیگور» on a phone, its full
          name does not fit
  - [x] The trainers' cards are too small: each card should be big, close to the whole screen
        - 2026-10-16: on a phone the card is the screen's width less 3rem (at most 26rem)
  - [x] The top bar's links are far too small on a phone. They go: the three-line button opens and
        closes a menu that holds them
        - 2026-10-16: a drawer under the bar from the button's side (the left), over a shade, not
          the whole screen (the developer's correction of a first full-screen menu; then narrowed
          twice, as too wide, to under a third of the screen, `min(30vw, 7.5rem)`); the button
          becomes a cross; a link, the button, a tap on the shade or Escape closes it. On a phone
          the bar's blur became a darker glass, so the fixed drawer is laid out on the screen. The
          links now go to their sections on the computer too (asked by the developer); the hero's
          two buttons still do nothing
  - [x] The panel has no logo in its browser tab: the public site shows the gym's logo there (and in
        Google), but `web/index.html` has no `<link rel="icon">`
        - 2026-10-16: `web/public/favicon.png`, the logo in bronze, 192×192: the brand file is white
          and would not show on a light tab. The public site uses the same file since the same day
          (`img/favicon.png`)
  - [x] 2026-10-16, asked by the developer: six hero slides instead of four. The old ones showed
        one model's face, which could be taken for someone local; the new ones are free Unsplash
        photos where no face shows clearly (one series from one gym, then three dark ones), found
        from the developer's own examples (two of them are among the six). 1100×1650, the
        originals' 2:3, one file for phone and computer. Two new lines, picked by the developer:
        «نور عالی، تهویه مناسب، طبقه همکف.» and «استیج فیگور، برای تمرین ژست‌ها.»
  - [x] 2026-10-16, asked by the developer: calisthenics (کلیستنیکس), for calisthenics people to
        know they can train here. The CrossFit room is split along the hall's length: calisthenics
        above, CrossFit below, and of CrossFit's two stops the first is calisthenics now (a photo
        of rings, which the gym has; the kettlebells photo went). Named in the band of services,
        the hero's line (کراس‌فیت، کلیستنیکس، ...), the description for Google, and the figure
        stage's line (it is beside calisthenics now); «۹ بخش» became «۱۰». Two hero slides
        (a tattooed back, a dumbbell curl) gave way to the gym's own kit: the rings, and the
        pull-up and dip station
  - [x] 2026-10-16, asked by the developer: the name is «پاسارگاد پلاس», no Persian «جیم» anywhere:
        the hero's «جیم پلاس» line is gone and the carved word has a bronze plus; the top bar says
        «پاسارگاد+»; the title, description and footer say «پاسارگاد پلاس»
  - [x] 2026-10-16, asked by the developer: the ticks under the plan fill from the left (phone and
        computer), with the walk that starts at the door on the plan's left; they filled from the
        right, the page's reading direction
  - Checked on 2026-10-16 (before the ticks, the one change meant for both): the computer's page is unchanged at 1440, 1024 and 900 px (full-page
    pixel comparison with the last commit; the few differing pixels are the clock's, the same
    between two shots of the old page)

### 14.1 Trainers (مربیان)
The stage is built (14.0, section ۰۵). Since 1405/10/04 its cards are the trainers of «مربیان» (the last
item below), not released yet.
- [x] The first trainer, علی شریفی پور: photo, specialty, 12 years, certificates, hours (2026-11-05,
      released); «انتخاب این مربی» opens the app's trainers since 15.4d
- [x] The second, کیاوش رادور زنگنه, 1405/10/03 (2026-12-24), branch `task/14.1-trainer-cards`,
      merged, released the same evening (17.1): photo, «مربی کلیستنیکس», «کمک‌مربی بادی‌کراس», 8 years (5 since later that day, corrected by the developer). Same day
      علی شریفی پور's card says «مربی بادی‌کراس» and what it is, and his hours are corrected
      - Both trainers' hours and «شاگرد فعال» (the active ones of «شاگردان من») were read from the
        server that day, read-only, and typed in: the page does not follow the app. Read them again
        before a release
- [ ] Waiting for the gym: کیاوش رادور زنگنه's certificates; the third trainer, if there is one
- [x] Asked by the developer (1405/08/07, at 15.4's start), for when the photos come: the app's
      trainers' list shows each trainer's photo too, and pressing one opens that trainer's own page
      with everything about them (specialty, experience, certificates); the details then live with
      the trainer (the Owner enters them in «مربیان»), not only on the public page
      - Built 1405/10/03 (2026-12-24), branch `task/14.1b-trainer-profiles`, released the same evening
        (17.1) (BUSINESS_RULES.md §15 *A trainer's card*). The form in «مربیان» takes a photo, title,
        specialty, years and certificates; the photo shows on the panel's own boxes too (asked that
        day). In the app: the photo and title in «انتخاب مربی» and «مربی من», and `/trainers/{id}`
        with everything. The hours come from the weekly pattern and «شاگرد فعال» from «شاگردان من»
      - Migration `AddTrainerCards` adds only empty columns to `trainers`
      - A member with no trainer sees the gym's trainers on the home itself, in «مربی من»
        (`GymTrainers`), asked by the developer the same day after seeing it in pictures; branch
        `task/14.1-trainers-on-home`. Their years show under the name, not their number of students,
        which side by side would send everyone to the busier one
      - On the day of the release: set `trainerCardNewUntil` (`features/trainers/trainerCard.ts`) to
        a week later. After it, the Owner enters the two trainers' details and photos once
- [x] Found by the code review of the trainers' cards, and a real fault: **«ذخیره» and closing worked
      while a photo was still going up** (`TrainerFormDialog`, `TrainerPhotoField`), so the photo could
      be lost behind «تغییرات مربی ذخیره شد», its error reached nobody, or the save was refused with
      «این مربی هم‌زمان تغییر کرد»
      - Fixed 1405/10/03 on `fix/14.1-trainer-photo-save`, before the release, since the Owner enters
        two photos right after it: while a photo is being saved (`useTrainerPhotoSaving`) neither
        button works and the dialog does not close, by the ✕ or Escape either; the photo waits while
        the form is saved. Walked in the panel with a slowed upload, at 390 and 1280 px
- [x] The review's three small ones, left for later by the developer (1405/10/03, "write it in the
      plan, we will fix it later"); done 1405/10/04 on `fix/14.1-trainer-card-review`, no migration and
      nothing new on any screen:
      - With the same trainer's form open in two places, changing the photo in the older one lets its
        old texts and phone overwrite the newer ones. Fix: take the new version from the photo's
        answer only if the trainer's other values are still the form's
      - The trainer's page in the app does not try again after a dropped request (`retry: false` in
        `useTrainerCard`). Fix: no retry only for a 4xx, as `features/members/api.ts` does
      - Two API tests to add: a member who is a trainer is refused a card (422), and a student with no
        coaching period counts as active
      - Built as written. The photo itself is still saved and shown in the older form; only «ذخیره» is
        refused, with «این مربی هم‌زمان تغییر کرد». A 5xx is asked again too, as a dropped request is
- [x] The public page's cards read from «مربیان» too, so nothing is typed twice. Built 1405/10/04
      (2026-12-25) on `task/14.1c-public-trainer-cards`, plan approved that day (BUSINESS_RULES.md §15
      *A trainer's card*); **no migration**, so a rollback is harmless
      - `GET /api/site/trainers`, anonymous, 600 a minute per IP: whoever is a trainer now and has a
        photo. Caddy opens it and the photos' folder on the main domain, and sends
        `/app/trainers/{id}` to that trainer's page in the app
      - The page keeps two cards of its own (name, photo, title) for when there is no answer; the
        empty card ۰۳ and its Unsplash photo are gone. Days with the same hours share a line
        («روزهای زوج: ۱۰ تا ۱۲ و ۱۷ تا ۲۰»); a text longer than the card scrolls above the button
      - Asked by the developer with the approval: the number of active students beside each trainer's
        name in «مربیان»; and it stays on the public page
      - Reviewed with `code-reviewer`: nothing important in the code; its findings are fixed (an older
        iPhone has no `Intl.ListFormat`, which would have stopped the whole page's script). Tests:
        backend 4627 (1707 domain, 2920 integration), 1715 Vitest, the whole `npm run e2e` with
        `publicTrainers.spec.ts` (39, and the hidden showcase's 2 skipped)
      - **Before the release**: both trainers' photo and details are in «مربیان». With only one of
        them there, the other is not on the page. What the page said until now, to type there:
        علی شریفی پور, «مربی بادی‌کراس», 12 years, «حجم، تفکیک و کاهش وزن», on a second line
        «بدنسازی نچرال + فیزیکال فیتنس + اصلاحی و سلامتی» (asked by the developer, 1405/10/06; also on
        the page's own card) and on a third
        «بادی‌کراس: تلفیق بدنسازی + کراس‌فیت + اصلاحی سلامتی», «مربیگری بدنسازی و پرورش اندام، تغذیه‌ی
        ورزشی، حرکات اصلاحی»; کیاوش رادور زنگنه, «مربی کلیستنیکس و کمک‌مربی بادی‌کراس», 5 years
      - **On the day of the release**: set `trainerCardNewUntil` to a week later again

### 14.2 Finding the gym (مسیریابی و اینستاگرام)
- [x] Waiting for the gym: its location link for Neshan and Balad
      - 1405/08/13 (2026-11-04): the developer made the gym's place on both,
        https://nshn.ir/edrbrtVFp5Ew3a and https://balad.ir/p/43U8VBwuxUeApa. Balad's pin is one
        alley off; the developer fixes it on Balad later, and the link stays the same
- [x] «مسیریابی» opens them; Instagram in the footer and contact section instead of «به‌زودی»
      - Instagram known since 2026-10-25: `pasargad_plus` (https://instagram.com/pasargad_plus),
        written on the sign over the gym's door; the developer: the sign makes it the official page
      - 2026-11-04, branch `task/14.2-map-links`: the two buttons in section ۰۷ open Neshan and
        Balad; the phone's bar «مسیریابی» and a tap on the 3D map open Neshan; «@pasargad_plus» in
        the contact list and «اینستاگرام» at the end of the footer. All open in a new tab
- [x] The streets around the gym in 3D beside the address (section ۰۷), asked by the developer on
      1405/08/03 (2026-10-25), branch `task/14.2-finding-the-gym`; released 1405/08/05 in
      `20261027-0220-387aa1d` (with 6.5.38, 10.19 and 10.20)
      - Traced from a Neshan screenshot the developer sent: the gym is a shed at the south edge of
        the sports complex between شهید کاظمی and ۱۸ متری فرهنگیان, its door on فرهنگیان, عصر انقلاب
        to the east. Drawn by `site.js` (`townMap`) as isometric SVG in the site's colours: no map
        service, no package. The two streets to the door are lit, with light running along them;
        the shed rises and the bubble (logo, «پاسارگاد پلاس») drops in as the section comes on
        screen. Houses and the streets past the traced ones are filler, faded at the edges
      - A tap on the map opens Neshan (2026-11-04, above)
- Ideas from the photos of the gym's front (`D:\GymPicture\IMG_4245–4247.HEIC`, 2026-10-25),
  parked by the developer ("maybe in the future"; no more work on the end of the page for now):
  - [ ] The shed on the map as it really is: walls of brown tiles, a roof of dark grey corrugated
        sheet with a deep eave, the gable towards فرهنگیان (already so). Before it, the yard wall
        along the pavement: white with the black «FITNESS» bodybuilder mural to the west, then a
        low black wall («آکادمی بدنسازی پاسارگاد+») under a black iron railing, and the gate at the
        east end between two black pillars painted with Persepolis guards. The door behind the gate
        rather than in the middle, a black sign with yellow letters, the floodlight on the roof
  - [ ] «این‌جوری پیدامون می‌کنید»: a photo of the front beside the map, IMG_4245 (the whole front)
        on a computer and IMG_4247 (the gate and the guards) on a phone; a tap on the shed opens it.
        IMG_4247 needs straightening; both a little lift in the shadows and a crop that leaves out
        the rubble on the pavement. IMG_4246 repeats 4245 and is not needed. Windows' own HEIF
        decoder (WPF `BitmapDecoder`) opens the HEIC files; nothing to install
  - [ ] Maybe later: the Persepolis guards as a motif of the site (e.g. either side of «ثبت‌نام»)

### 14.3 The gym's own photos
- [ ] Waiting for the gym: photos of its own rooms, kit and slides, to replace the Unsplash
      placeholders in `web/public-site/img/`; each tour stop needs a wide (1920×1080) and a tall
      (900×1600) cut (14.0)

### 14.4 The buttons that do nothing yet
- [x] The hero's two buttons and «ثبت‌نام» in the top bar do nothing. Open: what each does until
      14.6 exists (e.g. call the gym, or hidden). Closed by 15.3b (1405/08/07): «ورود / ثبت‌نام» opens
      the app, the hero's buttons lead to their sections

### 14.5 The panel out of search results
Done 1405/08/02 (2026-10-24), asked by the developer. Checked on the live server first, read-only:
the panel already sent `X-Robots-Tag: noindex, nofollow` on every response (since 6.5.0), but its
`/robots.txt` was the panel's `index.html` (the SPA fallback), and the public page had no
`robots.txt`, no sitemap and no canonical address.
- [x] Confirm `panel.pasargadgymplus.ir` stays out of Google (`noindex` and `robots.txt` on the
      panel's domain) while the public site is indexed
- [x] Panel: a real `web/public/robots.txt` that **allows** crawling, on purpose: a crawler kept
      out by `Disallow: /` never reads the `noindex`, and a page linked from elsewhere can then be
      listed by its address alone. `<meta name="robots" content="noindex, nofollow">` in
      `web/index.html` too, in case the panel is ever served through another proxy (a shared edge
      Caddy in front of the gym, discussed on 2026-10-23, not started)
- [x] Public page: `robots.txt` open to all with the sitemap's address, `sitemap.xml` (one page),
      and `<link rel="canonical" href="https://pasargadgymplus.ir/">`, so www and the .com count
      as the same page
- [x] Tests: `SearchIndexingTests` (the panel's header and meta, no `Disallow` on either host, no
      `noindex` on the public page or its Caddy block, its canonical and sitemap)
- [x] Released with 13.1 and 13.2 in `20261025-0043-0d08196` (1405/08/03). Checked from outside
      after it: both `robots.txt` and `/sitemap.xml` answer 200 with the new files, the panel sends
      the `noindex` header and meta, the public page its canonical and no `noindex`. Search Console
      (adding the site and sending the sitemap) is the Owner's or the developer's, with the
      domain's DNS: not code

Closed 2026-10-24: 2712 backend tests (965 domain, 1747 integration; 7 new) and 1193 frontend tests
green, zero warnings, lint, `format:check` and production build pass; `npm run e2e` (4) and
`npm run screenshots` pass, and the built `gym-web` image holds both `robots.txt`, the sitemap, the
canonical link and the panel's meta. No package, no API change, no migration: nothing in `src/`
has changed since the last release (`6bcb031`), so a rollback to `20261023-2305-6bcb031` is safe.

### 14.6 Member accounts (later)
The «Future — Member accounts on the public site» section below, kept there until the developer
and the Owner decide; it is the one part of the site that would touch the panel (members, SMS
codes, a public API), so it needs an ADR first.
- 1405/08/03 (2026-10-25): decided by the developer and moved to **Phase 15**, together with the
  trainers' work. «انتخاب این مربی» on the trainers' cards (14.1) becomes 15.4.

---

## Phase 15 — Members and trainers on the site (اعضا و مربیان در سایت)
Asked by the developer on 1405/08/03 (2026-10-25), right after the panel was closed: the site's
main job is the work between the gym's trainers and their students, in this order of importance:
the daily timetable and attendance, the monthly assessment, nutrition. Both sign in on the site
with their phone and a one-time code. The decision is ADR 0010 (accepted 1405/08/03) and the rules
are BUSINESS_RULES.md §15, where each line says whether it is decided, proposed or open. Every
*Open* line there is asked at the start of its task, never assumed, and every *Proposed* line is
confirmed with that task's plan.

How it is built:
- On its own branch per task, merged into `main` when the task is green, as Phase 13 was. One task
  per session; a large one (15.1, 15.3) may be split into a and b when its plan shows it.
- **Released in five parts**, each one useful to someone on the day it goes out, each late at night
  with `./backup.sh run` first (docs/DEPLOYMENT.md). The production server holds real data: every
  migration only adds, and no existing member, plan or visit changes.
- Every task ends with green tests, a `code-reviewer` pass and a short LEARNING.md entry, as before.

### 15.0 The decision (docs only)
- [x] ADR 0010, BUSINESS_RULES.md §15 and this phase written, branch
      `task/15.0-site-accounts-and-trainers` (1405/08/03)
- [x] The developer read them and confirmed (1405/08/03): ADR 0010 accepted; the address
      `app.pasargadgymplus.ir`; the program offline; a deactivated member sees only a notice;
      photos under 18 like anyone's; students keep their history when a trainer is removed
- [x] CLAUDE.md's "No public access, no self-registration, no member logins" and §1's "Members
      never log in" changed: the panel is staff-only, members and trainers sign in on the site (§15)
- [x] The QR code on the Anea sheet: a barcode reader cannot open it (the developer, 1405/08/03)
- [x] The developer, outside the code: Kavenegar and Anea answered (1405/08/03). The one-time code
      goes as the verification template `gymExpiring` (same account and API key, sent from the gym's
      dedicated line `9981600378`, Kavenegar said 1405/08/07); Anea gives the PDF only, its Excel export (8 million, once) is
      not bought for now, and the trainer types the numbers (§15)

### Release 1 — Signing in, and «my plan» (15.1 to 15.5)
A member can sign up, sign in and see their own plan; trainers exist and take students. Nothing
of the trainers' tools yet, but nobody signs in to an empty page.

#### 15.1 Site accounts and the one-time code (backend)
- [x] Asked first (1405/08/03), written in §15: 5 digits valid 60 minutes, 5 wrong tries; no new
      SMS while a code is valid, the same code sent again after 2 minutes unless Kavenegar reported
      it delivered; 5 an hour per phone, 20 per 10 minutes per IP, 300 a day for the gym; code SMS
      kept out of the SMS history (count and cost only); 60 days signed in; development sends real
      codes to `Sms:AllowedReceptors`. Branch `task/15.1-site-sign-in`, split in two:
- **15.1a, the one-time code**
- [x] Request and verify a code: expiry, wrong tries, the send again, every limit checked
      before Kavenegar is called; `verify/lookup` with `gymExpiring`, delivery asked through
      `sms/status` (1405/08/04, not released)
      - `POST /api/site/auth/code` (anonymous, 20 per 10 minutes per IP); the check is
        `VerifyCodeHandler`, with no endpoint of its own until 15.1b signs the phone in
      - Tables `sign_in_codes` (one row per phone: a random seed, never the code) and
        `sign_in_code_sends` (each SMS that may have cost money: the limits and, later, the
        panel's count and cost); a new migration that only adds
      - The code is HMAC-SHA256 of the phone and the seed under `SiteAuth:CodeSecret`: locally in
        user-secrets (set on 1405/08/04), on the server **`SITE_CODE_SECRET` in `.env`, to be
        added before Release 1** (compose refuses to start without it; `openssl rand -base64 48`)
      - Each phone is locked (a Postgres advisory lock) for its request, Kavenegar's call
        included, so two presses at once send one SMS; the gym's sends too, so 300 a day is never
        passed; once Kavenegar is called the request cannot be cancelled (found by the review)
      - Code rows hidden on the audit screen with the other sign-in rows; the seed never audited
- **15.1b, accounts and the site's sign-in**
- [x] Asked first (1405/08/04), written in §15: 15 wrong tries in a gym day close the phone until
      the next day (first "three dead codes", changed after the review); no SMS to the Owner when the 300 is reached (the panel shows it,
      15.2); a member's site actions audited as «سیستم»; a linked member is not asked again; 15
      minutes after the code to sign up
- [x] Site accounts linked to a member; a new phone creates the member (name and birth date, §2's
      rules), an existing one links to it and is not asked again (1405/08/04, not released)
      - **The account has no phone of its own**: a sign-in finds the member by the verified phone
        and the account by the member, so a number the desk changes never opens the account for
        whoever has the old number (decided during the task, against "keyed by the phone" above)
      - `POST /api/site/auth/sign-in` (the code; a member signs in, a new phone gets a 15-minute
        sign-up ticket), `sign-up`, `refresh`, `logout`, and `GET /api/site/me`
- [x] The site's own authentication scheme (`SiteAuth:Issuer`, `Audience`, `SigningKey`), refresh
      tokens (`site_refresh_tokens`, the staff's rules through a shared `RotatingRefreshToken`) and
      cookie (`gym_site_refresh`, path `/api/site/auth`); every staff policy and the fallback name
      the staff scheme, the site's `SiteAccount` policy the site's; the API refuses to start with a
      site key, issuer or audience equal to the staff's
      - A deactivated member signs in and `/me` says `isActive: false`, read from the database on
        every call. The "nothing else" half is for the first site endpoint that shows anything
        (15.4, 15.5): it needs an active-member check, not written yet because nothing uses it
      - On the server **`SITE_JWT_SIGNING_KEY` in `.env` before Release 1**, with `SITE_CODE_SECRET`
- [x] The desk changing a member's phone revokes the member's site sessions (`PhoneChanged`), in
      `UpdateMemberHandler`: the panel's one change in 15.1 (§15, decided 1405/08/05)
- [x] Tests (integration): every endpoint the app maps is called with the other kind of token
      (`SchemeSeparationTests`); each limit; linking never duplicates a member; sign-up makes no
      plan and no SMS; a deactivated member's sign-in; refresh, reuse and logout

#### 15.2 Trainers in the panel (reopens the panel)
Split into a (backend) and b (the panel's screens) when its plan was approved (1405/08/05), on
branch `task/15.2-trainers`, made from `task/15.1-site-sign-in` after `main` was merged into it.
- [x] Asked first (1405/08/05), written in §15: a trainer is not a member but may also be one,
      with the same phone; a stopped trainer can be made one again, with a new period; site
      members are marked on the profile only, no tag or filter in the list; the code SMS shown in
      «پیامک‌ها», and the day's 300 in «نیاز به اقدام»

##### 15.2a The backend
- [x] `Trainer` with its `TrainerPeriod`s: make, correct, stop, make again; phones unique among
      trainers; one open period per trainer and no period ending before it starts, in the database
- [x] `/api/trainers` (Owner only): list, create, update (with `version`), stop, restart
- [x] Site accounts are a member's, a trainer's or both (`SiteAccountLinks`); the access token
      carries `site_role` (`member`, `trainer`), and the policies `SiteMember` and `SiteTrainer`
      wait for 15.4; refresh and «me» read the roles again, so a stopped trainer loses the
      trainer's area within 15 minutes; the Owner changing a trainer's phone ends the old phone's
      trainer-only sessions
- [x] The member's profile carries their site account; `/api/sms/sign-in-codes` (Owner only):
      today's code SMS of 300, this Jalali month's count and cost; «نیاز به اقدام» says when
      today's 300 is used up
- [x] Tests: domain (`TrainerTests`), integration (`TrainerEndpointTests`, `TrainerSignInTests`,
      `SiteInThePanelTests`); the 15.1 tests read «me»'s new shape
- [x] Persian messages for the `Trainers.*` codes in `errors.ts` (the error catalog test asks for them)
- [x] After the code review: a phone change at the desk or by the Owner takes the old phone's lock,
      so a sign-in finishing at that moment cannot outlive it (15.1's member edit too); the
      `member` role only for an active member; the scheme test counts every site policy; three
      answers of the developer written in §15 (a phone change with a member on it, a stopped
      trainer signing in again, a stopped trainer still signed in)
- [x] Stopping a trainer ends the links to their students: with the links, in 15.4a (1405/08/07)

##### 15.2b The panel's screens
- [x] «مربیان» (Owner only) in the menu under «مدیریت», after «کارمندان»: the trainers as small
      boxes (phone, since when, last sign-in on the site, past periods), add and edit in a dialog
      (a changed phone says the trainer will be signed out), «پایان مربی‌گری» with a
      confirmation, «شروع دوباره» in one click
- [x] The member's profile: «حساب سایت» in «مشخصات», with when it was made and the last sign-in
- [x] «پیامک‌ها»: a card «کد ورود سایت» (today of 300, this month's count and cost); «نیاز به
      اقدام»: a red line when the day's 300 is used up, with a link to «پیامک‌ها»
- [x] `/api/sms/sign-in-codes` answers the cost in Toman (`thisMonthCostToman`), like every other
      SMS amount; 15.2a had sent Kavenegar's Rial
- [x] Tests: `TrainersPage.test.tsx`, and the profile, «پیامک‌ها», dashboard and menu tests; the
      computer's screens elsewhere unchanged

#### 15.3 The site app: address, sign-in screens, PWA
Split into a (the app's screens, run locally) and b (on the server, installable, the QR) when its
plan was approved (1405/08/06), on branch `task/15.3-site-app`, made from `task/15.2-trainers`
after 15.2b was committed.

##### 15.3a The app's screens
- [x] A second entry in `web/` sharing `lib/` and `components/` and none of the panel's pages:
      page `web/site/index.html`, code `web/src/site/`, `vite.site.config.ts` (`npm run dev:site`
      on :5174; `npm run build` builds the panel, then the site into `dist-site/`);
      `boundary.test.ts` fails if a site file imports the panel's pages or sign-in, or the panel
      a site file (1405/08/06, not released)
      - The site's own session store, fetch and client (`/api/site/auth/refresh`, Web Lock
        `gym-site-refresh`), never the panel's; what both need moved to `lib/`
        (`emptyFailureAsProblem`, `readTokenClaim`, `memberFields`, `staleChunkReload`)
      - The first download kept under Vite's 500 kB: the sign-in screens use the plain field
        (`components/InputField.tsx`, re-exported by `FormField.tsx`) and no Zod; the sign-up
        page is downloaded when opened
      - Light or dark as the phone is (`site/public/theme-init.js`, `site/theme.ts`); Tailwind
        reads classes from `web/` (`source("..")` in `index.css`), the panel's CSS unchanged
- [x] Sign-in and sign-up in Persian, phone first: the phone, then the code (sent at its fifth
      digit), the four answers of «دریافت کد» (§15), «ارسال دوباره» counting down to the API's
      time, «تغییر شماره»; a new phone gets «ثبت‌نام» (name and birth date, §2's rules shared
      with the desk's form); its ticket kept in memory, so a reload asks for a new code
- [x] The code fills itself in: `autocomplete="one-time-code"` (iPhone) and WebOTP (Android
      Chrome), which works once the template line of §15 is added; typed by hand otherwise
- [x] The first screen: a member's area and a trainer's (their contents come in 15.5 and from
      15.6), both for one person; a member deactivated at the desk sees only the notice; a «me»
      with neither area shows «مربی‌گری شما تمام شده است» on the sign-in screen and signs out
      (§15 *Trainers*, 15.2); «خروج»
- [x] Tests: `SignInPage`, `SignUpPage`, `HomePage`, `siteAuthFetch` (the site's token only, its
      own refresh, a refused refresh leaves the panel's session alone) and the boundary
- [x] After the code review: the code is sent once even when the box is filled twice at once,
      and never with fewer than 5 digits (each would cost a try of §15's 15 a day); the WebOTP
      wait stops once the box is full; a sign-up ticket is dropped when anyone signs in or out or
      asks for a new code; every new token's «me» replaces the shown one, and «me» is read again
      when the app comes back to the front, so a stopped trainer is told without a reload; no
      phone form flashes while a reload restores the session; the boundary test covers the shared
      `lib/` and `components/` too. Accepted as it is: the countdown uses the phone's clock (a
      clock ahead only gets «کد قبلاً برای شما پیامک شده است» from the API)
- [x] Two answers of the developer (1405/08/06), written in §15: the site signs out only when the
      API says the session ended (a 401); no internet, a 5xx or a 429 keeps the person signed in
      behind «دوباره امتحان کنید» (`unreachable` in the site's store); and a trainer whose
      membership the desk deactivated gets neither area (`SitePerson.IsTrainer`, tested in
      `TrainerSignInTests`). The WebOTP line for `gymExpiring` given to the developer; Kavenegar
      approved the edited template (1405/08/07)

##### 15.3b On the server, installable, the QR
Built 1405/08/07 on `task/15.3-site-app`, not merged or released (Release 1 is at 15.5).
- [x] `app.pasargadgymplus.ir`: DNS record (the developer, checked 1405/08/07), Caddy site
      `{$SITE_DOMAIN}` serving `dist-site/` (`/srv-site`) and only `/api/site/*` of the API (any
      other `/api` there is a 404, and the panel's host answers 404 for `/api/site/*`); the panel's
      security headers and `noindex`; `sw.js` and `index.html` with `no-cache`. The API answers to
      both hosts (`AllowedHosts: DOMAIN;SITE_DOMAIN`), and `SITE_DOMAIN` is required in `.env`.
      The rate limits are the API's own (15.1), Caddy has none built in
- [x] Installable on a phone: manifest «My Gym» (named «Pasargad Gym» until the developer renamed it, 1405/08/08), icons (the gym's logo in dark stone on
      bronze, the panel's reversed: the developer's choice, 1405/08/07), a hand-written service
      worker (`site/sw.js`, filled with the build's files by `vite.site.config.ts`) that keeps the
      app's files, never `/api`, and updates itself; the card «نصب برنامه روی گوشی» on the sign-in
      and home screens: «نصب برنامه» on Android, Safari's steps on an iPhone, «بعداً» for 30 days
- [x] `https://pasargadgymplus.ir/qr`, a temporary (302) redirect to the app, so a printed poster
      never has to be printed again; the desk's QR in `deploy/qr/` (`qr.svg`, `qr.png`, level H,
      the app's icon in the middle, read back with a decoder) and the A4 poster (`poster.html` →
      `poster.pdf`), made with the npm package `qrcode` run once outside the repository (the
      developer's choice of tool, 1405/08/07)
- [x] The public page's top bar: one «ورود / ثبت‌نام» that opens the app (the developer's choice);
      the hero's two buttons lead to «امکانات» and «ساعت کاری» on the page. Closes 14.4
- [x] `www.pasargadgymplus.com` redirects to the public page like the other names:
      `www.{$REDIRECT_DOMAIN}` joined the redirect block (its DNS record already pointed here)
- [x] Tests: `npm run e2e` signs a new phone up on `https://app.localhost` (the code computed from
      its seed, as the API does) and reloads; the app installable in Chrome; manifest and `sw.js`
      served fresh; each host refuses the other's API; `/qr` is a 302 to the app.
      `siteAppOffline.spec.ts`: the worker keeps `/` and `/assets`, nothing under `/api`, and the app
      opens offline on «دوباره امتحان کنید». `InstallHint.test.tsx`; `ContentSecurityPolicyTests`
      covers the app's policy and page
- [x] After the code review: `deploy/release.sh` checks the new compose file against the server's
      `.env` before copying it (a missing `SITE_DOMAIN` would otherwise stop the nightly backup and
      the rollback while the old containers keep running); a missing `/assets/*` file is a 404 on
      both hosts, no longer `index.html` cached for a year (the panel had it since 6.5.0); the
      worker's plugin runs last, hashes `index.html` too and fails the build if a placeholder is
      left. Accepted as it is: a page load waits for the browser's own timeout before the offline copy (15.11 may add one)
- [x] After the developer tried it locally (1405/08/07): a sign-in that fails after the right code
      no longer uses the code up (checking it and finding or making the account are one transaction;
      a missing local migration had burnt a code and cost a second SMS); the code screen says the wait
      in words under its buttons («اگر کد نرسید، تا ۱:۰۳ دیگر …»), and when Kavenegar has reported the code
      delivered it says «این کد تا … دیگر معتبر است؛ بعد از آن می‌توانید کد تازه بگیرید» with «کد تازه»
      on the button, never «اگر کد نرسید» under «کد به گوشی شما رسیده است»; the install card shows on phones only
      (Chrome on Windows offered it too); the public page's button links
      `/app`, which Caddy redirects to the app like `/qr`, and `npm run dev:site` also serves the public
      page at `http://localhost:5174/public-site/`, so the whole way from the gym's page to signing in
      runs on one address locally

#### 15.4 A member picks a trainer
Plan approved 1405/08/07 (2026-10-29), on branch `task/15.4-pick-a-trainer`, made from
`task/15.3-site-app`; split in three: a (backend), b (the app's screens), c (the trainer's SMS).
- [x] Asked first, written in §15 *A member and their trainer*: one request waiting at a time, a
      new one replaces it; either side ends the link; the trainer sees name and phone; the trainer
      hears in the app and by SMS (one a day per member and trainer, 5 requests a day per member)

##### 15.4a The backend
Built 1405/08/07, not merged or released.
- [x] `Domain/Coaching`: `TrainerRequest` (waiting, accepted, declined, cancelled, replaced,
      trainer stopped; at most 5 a gym day) and `TrainerLink` (start, end, why it ended); one
      waiting request and one open link per member as partial unique indexes, ends not before
      starts and a reason exactly when ended as check constraints, `xmin` on both
- [x] One gym-wide advisory lock for every change to them (`LockCoachingAsync`): the member's
      request, cancel and end, the trainer's accept, decline and end, and the Owner's «توقف», so
      two presses at once, or an accept and a cancel at once, make one outcome
- [x] `/api/site/coaching`: the member's (`SiteMember`) `trainers`, `my-trainer`,
      `my-trainer/request`, `my-trainer/cancel-request`, `my-trainer/end`; the trainer's
      (`SiteTrainer`) `students`, `requests/{id}/accept`, `requests/{id}/decline`,
      `students/{memberId}/end`. Every handler reads the member or trainer from the database, so a
      deactivation at the desk or a stop by the Owner is refused at once, not 15 minutes later
- [x] The Owner stopping a trainer ends their links and waiting requests that day
- [x] Persian names for the two tables in the audit screen; Persian messages for `Coaching.*`
- [x] Tests: domain (`TrainerRequestTests`, `TrainerLinkTests`), integration (`CoachingTests`):
      one trainer at a time, the former trainer loses the member that day, accept and cancel at
      once, the two areas apart, the database refusing a second waiting request or open link

##### 15.4b The app's screens
Built 1405/08/07, not merged or released.
- [x] The member: «مربی من» on the home screen (no trainer, the trainer since a date, the waiting
      request, or both while changing), «انتخاب مربی» / «تغییر مربی» to `/trainers`, the
      trainers' list with «انتخاب این مربی» (the trainer now marked «مربی شما», the one asked «در
      انتظار پاسخ»), «لغو», «پایان مربی‌گری» (asks first)
- [x] The trainer: «درخواست‌ها» (only when there are any) with «پذیرفتن» and «رد کردن» (asks
      nothing: the member may ask again), «شاگردان من» with name, phone (a tap calls) and
      «غیرفعال», «پایان» (asks first). Both lists are read again when the app comes back to the
      front
- [x] The questions, chosen with the plan (the developer, 1405/08/07, «for now»): «مربی‌گری {مربی}
      برای شما از امروز تمام می‌شود. ادامه می‌دهید؟» and «مربی‌گری شما برای {شاگرد} از امروز تمام
      می‌شود. ادامه می‌دهید؟»; picking a trainer asks nothing
- [x] A change refused because the other side was first shows its message and reads the lists
      again
- [x] Tests: Vitest (`MyTrainerCard`, `TrainersPage`, `TrainerArea`), e2e
      `siteCoaching.spec.ts` (a member signs up and picks, the trainer on a second phone accepts)

##### 15.4c The trainer's SMS
Built 1405/08/07, not merged or released.
- [x] Its own kind, «انتخاب مربی», in «تنظیمات پیامک» under «پیامک به مربیان» (the panel's one change
      in 15.4, asked by the developer), off at first; sent at once, after 22:00 at 10:00; one a day
      per member and trainer, held by a unique index (`notifications.trainer_id`, the request's day
      in `report_date`); the text in `SmsText` and `docs/sms-texts.md`, shown on its card (§15).
      «لغو11» stays (Kavenegar adds it anyway)
- [x] Asked for after the request's commit (`TrainerRequestSms`), sent by a Hangfire job
      (`TrainerRequestSmsJob`, one at a time) that checks everything again: only a request still
      waiting, a trainer now and an active member get it (proposed by Claude, written in §15)
- [x] «پیامک‌ها» lists it under the trainer's name, with no link to the member
- [x] Tests: domain (`SmsTextTests`, `NotificationTests`, `SmsSettingsTests`), integration
      (`TrainerRequestSmsTests`, `SmsSettingsEndpointTests`), Vitest (the card, the switch saved)

##### 15.4d Coaching news in the app, and «انتخاب این مربی» on the public page
Plan approved by the developer 1405/08/14 (2026-11-05), after Release 2; built 1405/08/19
(2026-11-10) on `task/15.4d-coaching-news`, not merged or released.
- [x] In the app only (no SMS; push is not used, see *Later* below): a card with «دیدم» on the
      home, as «سانس لغو شد», for: the trainer accepted / declined (to the member), the trainer
      ended the link (to the member), the member ended it (to the trainer). Built as «خبر مربی»
      (`MyCoachingNewsCard`, under «سانس لغو شد») and «خبر شاگردان» (`StudentNewsCard`, at the top
      of the trainer's area), `web/src/site/coaching/CoachingNewsCard.tsx`; one «دیدم» sends the ids
      the card showed. API: `GET /api/site/coaching/my-trainer/news` + `POST .../news/seen`
      (`SiteMember`), `GET /api/site/coaching/students/news` + `POST .../news/seen` (`SiteTrainer`)
- [x] Answered 1405/08/19: a card stays until «دیدم», 30 days at most (Claude's proposal,
      `CoachingNews.ShownForDays`); a member who changes trainer tells the old one nothing, and the
      Owner stopping a trainer tells their students nothing ("not needed for now")
- [x] No new table: `trainer_requests.answered_on` + `answer_seen_at`, `trainer_links.end_seen_at`,
      with check constraints (only an answer has a day or is seen, only an end is seen); migration
      `AddCoachingNews` marks every earlier answer and end as seen, so the server's real rows bring
      no old news
- [x] The public page's «انتخاب این مربی» (the first trainer's card; the empty two keep «به‌زودی»)
      opens `pasargadgymplus.ir/app/trainers` (a Caddy redirect to the app's `/trainers`, and the
      same in `vite.site.config.ts` for development); the app keeps where a signed-out person was
      going (`site/auth/returnTo.ts`, `sessionStorage`) and opens it after signing in or up
- [x] §15 written with the decisions; tests: domain (`CoachingNewsTests`, request and link),
      integration `CoachingNewsTests` (19), Vitest `CoachingNewsCard.test.tsx` (8) and
      `returnTo.test.tsx` (4), e2e (`siteCoaching.spec.ts` extended, a new public page test in
      `siteApp.spec.ts`)
- [ ] The developer looks at the wording on the screenshots
- [x] Also on this branch: the public page hero's status wraps on a narrow phone (`66ebe2a`)

#### 15.5 The member's home, first part
Decided 1405/08/08 (§15 *The member's own records*): the member sees everything the panel's profile
holds about them except the SMS; nothing is edited from the app (the birth date least of all); the
desk's «یادداشت» and the staff's names and reasons on cancelled rows are left out. Split in two:
- [x] **15.5a, the backend**: read-only `/api/site/me/...` behind `SiteMember` (details with the
      day they joined and the day they signed up on the site, the plan now and the one bought for
      later, the debt item by item, check-ins with lockers, plans, payments, cafe purchases), each
      calling the panel's own handler with the member's own id and mapped to site records without
      the staff's fields; a deactivated member gets nothing; integration tests (a staff token
      refused, another member's data unreachable). Built 1405/08/08 on `task/15.4-pick-a-trainer`,
      not merged or released: `Application/SiteRecords/` and `SiteRecordsEndpoints.cs`, paths
      `details`, `plan`, `debt`, `visits`, `plans`, `payments`, `cafe-orders`; no path names a
      member. `plan` is `SubscriptionSchedule.CurrentPlan` (the member list's rule) and the soonest
      queued one after it. Left out: `notes`, `cancellationReason`, `cancelReason`, the refund's
      `reason`, `receivedByUserId`, `placedByUserId`, `recordedByUserId`, `voidReason` (voided
      charges are not listed at all, as in the panel). A deactivated member or a trainer who is not
      a member gets 403 `Coaching.MemberInactive`. Tests: `SiteRecordsTests` (30)
- [x] **15.5b, the screens**: compact cards for the plan, the debt and the trainer, the history
      in tabs; read-only. Vitest, an e2e, and shown in the developer's Chrome. Built 1405/08/09 on
      `task/15.4-pick-a-trainer`, not merged or released: `web/src/site/records/`. The active
      member's home is «اشتراک من» (sessions left, the last day and what is paid as three small
      boxes; a frozen plan says since when; the plan bought for later under it), «بدهی من» (the
      total and each item, or «بدهی ندارید.»), «مربی من», «سوابق من» (tabs «مراجعه‌ها»,
      «اشتراک‌ها», «پرداخت‌ها», «بوفه», ten rows a page, each read only when opened; a cancelled row
      marked, never explained) and «مشخصات من» (read-only, «برای اصلاح مشخصات به پذیرش باشگاه
      مراجعه کنید.»). The site keeps its own copies of the panel's Persian labels
      (`site/records/labels.ts`) instead of sharing them: the developer wants the panel kept apart
      (1405/08/09). Tests: Vitest `MyRecords.test.tsx` (12) and `HomePage.test.tsx`, e2e
      `siteRecords.spec.ts` (a desk member with a plan, a payment and a visit)
- [x] «خروج» asks first (asked by the developer, 1405/08/07): «با خروج، برای ورود دوباره یک کد
      پیامکی تازه لازم است. خارج می‌شوید؟» with «خروج» and «انصراف», since signing in again costs an
      SMS; built with 15.5b (the site's `ConfirmDialog`, full width)
- [x] **Release 1, 1405/08/08 (2026-10-30), 03:29, as `20261030-0329-ad005a3`** (previous
      `20261027-0220-387aa1d`), with 13.5 and the app's new name «My Gym». A quiet launch (the
      developer, 1405/08/08): no poster and no announcement until the developer, one or two
      trainers and a few trusted members have used it for some days; the trainers are entered in
      the panel's «مربیان» after the release, since the screen only exists from it on
      - Before: full suite on the merged `main` (3095 backend, 1307 Vitest, zero warnings, lint,
        `format:check`, build), `npm run e2e` 16 green, `npm run screenshots` committed
      - On the server: tag, health, 50 GB free; `SITE_DOMAIN`, `SITE_CODE_SECRET` and
        `SITE_JWT_SIGNING_KEY` appended to `.env` (two `openssl rand -base64 48`; the file before
        it kept as `.env.before-site`); `./backup.sh run` → `gym-20261030-031424.dump`, copied to
        `D:\gymbackups`, `sha256sum` equal on both sides
      - Tried first on a copy: that dump restored into a local database, the five migrations
        applied, every one of the 40 tables kept its row count, 8 new empty tables
      - After: the panel, `/health`, the app (Let's Encrypt), its manifest «My Gym», `/qr` 302,
        the public page all answer; `/api/site` is 404 on the panel's host and the staff API 404 on
        the app's; members 284, plans 326, payments 554, visits 1541 as in the dump, trainers 0; no error in the API log
      - A rollback to `20261027-0220-387aa1d` is safe: the migrations add tables, and to `notifications` and
        `sms_settings` columns the old code never names (a null trainer, a switch that starts off)
      - The developer signed in on the app with their own phone: it worked
      - Still open: the first real code SMS ends with `@app.pasargadgymplus.ir #<code>`; the
        poster printed when the trial is over

#### 15.5c What the member paid this month (هزینه‌های من)
Asked by the developer on 1405/10/03 (2026-12-24): a member should see in the app what the month has
cost them in all, the gym, the cafe and the rest together. Today «سوابق من» lists each payment and
each cafe purchase one by one, ten a page, and nowhere is there a sum.
- [x] Asked first; Claude's proposals, accepted by the developer the same day:
  - The sum is of **what was paid** in the Jalali month, less what was given back, by the day the
    money came in. What is still owed stays in «بدهی من», so nothing is counted twice
  - One total, then its parts: the plans and single visits, هوازی, the cafe, آنالیز, فروشگاه and
    متفرقه; a part with nothing in it is not shown
  - This month first, and the earlier months one step at a time, as «حضور من» does
  - The trainer's fee is not in it: the student pays the trainer directly and the gym does not
    record it. The card says so, or the total would look like everything they spent
- [x] Read from the payments there already are: no new table, no migration; only the member's own
      (`GET /api/site/me/spending`; branch `task/15.5c-my-spending`)
- [x] The card on the member's home, under «بدهی من», right at phone width (walked at 390 and 320);
      tests for a refund, a month with nothing and a payment at the month's edge in the gym's time zone
- [x] Released 1405/10/03 as `20261224-1947-ca917168` (17.1)

#### After Release 1: logos, a name, a colour (no hurry)
Asked by the developer on 1405/08/08 (2026-10-30), after Release 1, for later ("much later is
fine"), to go out with the next release:
- [x] **The icon.** The dark lines of the logo on the bronze icon are too faint, and the logo is
      too small inside it: there is room to make it bigger. Every size changes together
      (`web/site/public/icon-192.png`, `icon-512.png`, `icon-maskable-512.png`,
      `apple-touch-icon.png`, `favicon.png`); shown to the developer before it is replaced. An
      installed app takes the new icon only when Android rebuilds it (13.4)
- [x] **The logo on top of the app's first screen** (`SiteFrame`, today the panel's white logo in
      the panel's square) becomes the same as the app's icon: the logo in dark stone on bronze
- [x] **The panel's logo** (asked 1405/08/08): the white logo on the blue-to-violet square (the
      menu's top, the sign-in page) becomes the panel's own icon, the bronze logo on dark (13.4).
      This reopens the panel on purpose; the computer's screens change with it
- [x] **«حساب سایت» becomes «باشگاه من»** on the member's profile in the panel (asked 1405/08/08):
      the app's name in Persian, which the developer finds nicer; the empty line with it
      («در باشگاه من ثبت‌نام نکرده است.»)
- [x] **A single visit (تک‌جلسه) gets its own colour on the locker map** (asked 1405/08/08), so
      the desk tells it apart: today it is red like a member on a plan (`lockerState.ts`,
      `doorStyle.ts`). Taken: green free, red member, blue guest, yellow cardio. Claude proposes
      violet, confirmed at the start. Needs the API to say the open visit is a single visit (the
      locker response has no such field today), a state, its door colour, a count above the map
      and a legend entry; §6 *The desk screen's look* and §7 updated
- [x] Each icon keeps its own colours (the developer, 1405/08/08): the app dark on bronze, the
      panel bronze on dark
- [x] All of the above goes out with the next release (released 1405/08/12, below)
- Done 1405/08/11 (2026-11-02) on `task/after-release-1`, made from `main` so 15.6 stays out:
  - The icon: the logo stands 84% of the side (it was about 75%), 68% inside the maskable one's
    safe circle, its lines stamped a little bolder (1px of the brand file's own) in the same dark
    stone `#0e0f13` on bronze `#c89b57`; rendered once in the installed Chrome with Playwright as
    before (no package), shown to the developer beside the old ones and accepted. The panel's
    icons are unchanged
  - The app's first screen shows its own icon (`/icon-192.png` of `web/site/public`), and the
    panel's menu and sign-in page the panel's (`web/public`), with a thin ring so it keeps its edge
    on the dark theme's page; the blue-to-violet glow on both sign-in pages stays
  - The single visit's violet: `occupiedOnSingleVisit` on the locker response (true when the open
    visit consumed a single-session subscription, never on a cardio-only one), the `singleVisit`
    state, door, legend and count, and a reserve place from the board's `isSingleSession`; the audit
    log still names the record «حساب سایت», as it is the record, not the profile's row
  - On a phone the legend's five (free, occupied, single visit, guest, cardio) stay on one line
    beside each other, never under (asked by the developer, 1405/08/12): tighter gaps, a smaller
    swatch and text, measured at 390 and 360px with two-digit counts; the computer unchanged
  - Asked the same night, to go out with these (1405/08/12): the «بدهکار» tag in red letters with
    no ground, a little larger (12px on a door, 10px in the legend); and a «فریز» filter on the
    members list (`frozenOnly`, the row's `IsFrozen` test: frozen and not cancelled), with the
    phone's seven filter buttons tightened to stay on one line at 360px
  - And the doors' tint, softer and gathered on the left, fading out toward the coloured edge
    (`to right`, gone by 60%; the other states mixed 60% into the door, the free green at full
    strength since it is the palest)
  - The QR for everyone (asked by the developer, 1405/08/12, for a business card handed to the
    public): `/qr` now leads to the public page itself, not the app, so the poster and the card
    share one code (`deploy/qr/qr.png`, unchanged) and a member signs in from the page's
    «ورود / ثبت‌نام»; `/app` still leads to the app. A second code for the card was offered and
    turned down. Caddy's change goes out with the release; until then the printed code opens the app
  - «سایت باشگاه» at the foot of the app's home, above «خروج» (asked the same night): a quiet link
    to the public page, opened in the browser so an installed app keeps its place
  - The freeze question's wording (asked the same night): «هر اشتراک در مجموع ۳۰ روز فریز دارد؛
    تعداد دفعات فریز مهم نیست.» and «روزهای همهٔ فریزها با هم جمع می‌شود.», so the desk knows a plan
    can be frozen several times (§4 *Freeze* already said so); the rule itself is unchanged
- [x] **Released 1405/08/12 (2026-11-03) in two steps, both without a migration:**
  - `20261103-0103-e49e0a9` at 01:03, from another session that night, with everything above up to
    the doors' tint; its checks were not recorded here. It was running healthy when the next one began
  - `20261103-0247-3e3c7d0` at 02:47 (previous `20261103-0103-e49e0a9`), with the locker map's name
    search and usage switch back beside the legend on a computer (`33977ee`, `090635b`), the QR to
    the public page, «سایت باشگاه» and the freeze wording
    - Before: full suite on `main` at `3e3c7d0` (3098 backend, 1312 Vitest, zero build warnings,
      lint, `format:check`, build; Vite's 500 kB chunk notice for the site app's 545 kB script,
      to look at later), `npm run e2e` 16 green, `npm run screenshots` committed (`cf35a3b`)
    - On the server: tag, health, 50 GB free, 2.9 GB memory available; `./backup.sh run` →
      `gym-20261103-021204.dump`, copied to `D:\gymbackups`, `sha256sum` equal on both sides
    - Released with `--allow-dirty`: an untracked `deploy/qr/business-card/` (pictures for the
      card, made outside this release) was in the tree; no image or copied file includes it
    - After: the new tag healthy, no error in the API log; the panel, `/health`, the app and the
      public page answer 200; `/qr` 302 to the public page, `/app` 302 to the app; the app's script
      holds «سایت باشگاه»; members 319, plans 379, payments 679, visits 1959, site accounts 2,
      trainers 1, as before
    - A rollback to `20261103-0103-e49e0a9` is safe: no migration; `/qr` would lead to the app again

#### Samsung Internet (asked by the developer, 1405/08/12)

A Samsung phone's camera opens the QR in Samsung Internet, not Chrome. Seen on the developer's own
phone the same night: its dark mode repainted the public page and the bronze turned red; the code
SMS did not fill the box (WebOTP answers in Chrome only); and the app it installed, a package of
Samsung's making, was blocked by Google Play Protect as «Unsafe app». Chrome showed none of these.
- [x] The colours: `<meta name="color-scheme">` (`dark` on the public page, `light dark` on the
      app) and a `prefers-color-scheme: dark` rule in each stylesheet (`public-site/site.css`, the
      app's own `src/site/site.css`), which tell the browser the page has its own dark. Nothing
      changes in Chrome or on a computer. **It did not help in Samsung Internet** (checked on the
      developer's phone after the release, the new files served with `no-cache`): its dark mode
      repaints the page anyway, and the bronze comes back only when the person turns the browser's
      dark mode off (the menu's light-mode item). Kept: harmless, and it keeps Chrome's automatic
      dark off the page
- [x] The install card in Samsung Internet on Android offers «باز کردن در Chrome» (an Android
      `intent://` link to the same page in Chrome) instead of «نصب برنامه», with one line on why;
      chosen by the developer over showing both. Samsung's own menu can still install; nothing stops it
- [x] The developer checks both on the phone after the release (Samsung Internet can't be run here):
      the colours, see above
- [x] **Released 1405/08/12 (2026-11-03) as `20261103-0337-346bf42`** (previous
      `20261103-0247-3e3c7d0`), without a migration
  - Before: full suite on `main` at `dd5a3cb` (1080 domain, 2013 integration, 1314 Vitest, zero
    build warnings, lint, `format:check`, build; Vite's 546 kB notice for the site app's script,
    as before), `npm run e2e` 16 green, `npm run screenshots` committed (`346bf42`)
  - The commands were typed by the developer from one list (ssh-agent, server state, row counts,
    `./backup.sh run`, copy and `sha256sum`, `release.sh`, checks after); their outputs were not
    sent back, so the backup's name and the row counts are not recorded here
  - After, from outside: the panel, `/health`, the public page and the app answer 200, `/qr` 302;
    the `color-scheme` tag on both pages and the Chrome link in the app's script
  - A rollback to `20261103-0247-3e3c7d0` is safe: no migration
- Not fixable from the site: the code SMS filling itself in Samsung Internet; it is typed by hand;
  and the colours under Samsung Internet's dark mode, which is the person's own setting

#### Held doors red again (fix, 1405/08/13)
Seen by the developer on the panel the day after `20261103-0103-e49e0a9`: a held door's tint was
violet, not red. The softer tints of e35623e were mixed with `color-mix(in oklch, …)`; oklch
interpolates the hue, and from the red (hue 20) to the dark ground (hue 268) the shorter way runs
through magenta (about 335 at 60%). A cardio door turned greenish the same way.
- [x] The four state tints in `doorStyle.ts` mix in oklab, which does not turn the hue (`5a5a13c`)
- [x] **Released 1405/08/13 (2026-11-03) as `20261103-1408-cd5de81`** (previous
      `20261103-0337-346bf42`), by day at the developer's choice, without a migration
  - Before: on `main` 1314 Vitest, lint, `format:check`; the backend unchanged since the previous
    release; `npm run e2e` 16 green, `npm run screenshots` committed (`cd5de81`)
  - Server before: `TAG=20261103-0337-346bf42`, api and postgres healthy, disk 12%, 2.8 GiB memory
    available; `./backup.sh run` → `gym-20261103-140613.dump` (1,795,990 bytes, sha256
    `1f543741…096d`), copied to `D:\gymbackups`
  - After, from outside: the panel, `/health`, the public page and the app answer 200; the panel's
    stylesheet carries `color-mix(in oklab,var(--door-held) 60%,…)` and no oklch mix of it
  - A rollback to `20261103-0337-346bf42` is safe: no migration

### Release 2 — The timetable and attendance (priority 1)

#### 15.6 The trainer's timetable (سانس‌بندی)
- [x] First answers of the developer (1405/08/08), written in §15 *Timetable and attendance*: each
      trainer makes their own sessions (times, capacity, a day may differ from another); the member
      and the trainer both put a member in a session, within capacity; a cancellation goes by SMS
      and an in-app notice; on time up to 10 minutes after the start
- [x] Researched first, asked by the developer: how existing booking apps (a trainer's sessions,
      members booking them, then training at the gym) handle the pattern, booking and cancelling;
      shown to the developer before 15.6a's plan (1405/08/08). Mindbody and Glofox: a weekly
      repeating schedule with a single date's change, capacity per session, a booking window (how
      far ahead and how close to the start), a cancellation window, a waitlist, a member booking
      one date or the same slot every week. Claude's proposals for each part were given in the
      session, to be confirmed at each part's start
- [ ] Split into parts, each one thought through and decided at its start (the developer,
      1405/08/08), with §15's open lines asked there:
  - [x] **15.6a** the trainer's sessions: the pattern and how it repeats, each day's sessions,
        times and capacity, a single day's change. Decided 1405/08/09 (§15 *The trainer's
        sessions*): weekly with no end, a change from a date the trainer picks, one date changed
        on its own and kept through later pattern changes, overlaps allowed, 12 weeks ahead.
        Stored as the pattern and the changed days only; each date's sessions are worked out when
        read (no rows made ahead, no nightly job). Built 1405/08/09 on `task/15.6-timetable`:
        `/api/site/timetable`, «برنامه سانس‌ها» and «سانس‌های امروز» in the site app
  - [x] **15.6a-2** «کپی به روزهای دیگر» (the developer, 1405/08/10): in «تغییر الگو», a day
        with sessions copies them to the other days the trainer picks, in place of theirs; only
        the editor's draft changes, saved with «ذخیره الگو» as before. A step-by-step builder
        (length, hours, days off, a grid to cross out) was weighed first and dropped as too complex
  - [x] **15.6b** putting students in sessions (decided 1405/08/09, §15 *Who puts a member in a
        session* and *Students in sessions*): the trainer puts a student in a fixed weekly slot
        with an end date; the member sees their next sessions and leaves or moves one date; within
        capacity. A program is 6 to 8 weeks, so the fixed slot covers it at once. Split in two:
    - [x] **15.6b-1, the backend** (1405/08/09, `task/15.6-timetable`): `FixedSchedule`,
          `SessionSkip`, `SessionBooking` (migration `AddFixedSchedules`, one schedule per link
          held by an exclusion constraint); the places worked out like the timetable
          (`BookingRules.Places`); `/api/site/coaching/students/{memberId}/schedule` (+ `/check`),
          `/api/site/timetable/days/{date}/students` (+ `/remove`), `/api/site/me/sessions`
          (+ `/leave`, `/move`), and the warning before a timetable change
          (`/timetable/pattern/check`, `/days/{date}/check`, `/days/{date}/reset-check`); each
          session's `students` in «برنامه سانس‌ها»
    - [x] **15.6b-2, the screens** (1405/08/09, `task/15.6-timetable`, `web/src/site/bookings/`):
          «برنامهٔ ثابت» on each student of «شاگردان من» (its own page: the pattern's sessions as
          toggles, first date today, last date 8 weeks on; a full date named and nothing
          saved; «پایان برنامه» asks first); a date of «روزهای پیش رو» opens on «شاگردان سانس», with
          «حذف از این روز», and its editor behind «تغییر سانس‌های این روز»; each session shows
          «۳ از ۸ نفر»; the warning stands in place of the save buttons when a change touches
          students; the member's «سانس‌های من» card (next three dates) and page with «نمی‌آیم» and
          «جابه‌جایی». e2e `siteBookings.spec.ts`. Layout chosen by Claude, accepted by the
          developer "for now"
    - [x] **15.6b-3, after trying it** (1405/08/09, `task/15.6-timetable`): a change or an end of
          the fixed schedule applies from now (today's started sessions kept); «سانس برداشته شد»
          became «لغو شد» and wraps in a narrow box; «نمی‌آیم» leaves the date listed, faded, with
          «می‌آیم» to take it back (`POST /api/site/me/sessions/return`, `SkipReason`, migration
          `AddSessionSkipReason`); today's sessions that are over leave «سانس‌های من»
    - [x] **15.6b-4, students to reschedule** (1405/08/10, `task/15.6-timetable`): the warning's
          check also names the students whose fixed schedule loses sessions (`toReschedule`); after
          a pattern saved under the warning, «برنامهٔ تازه لازم است» lists them with links to their
          «برنامهٔ ثابت». Held in the page only: it is gone when the trainer leaves the page
    - [x] **15.6b-5, found while trying it** (1405/08/10, `task/15.6-timetable`): a session's
          problem (end not after start, the same times twice in a day) shows in red in its own box
          before anything is sent, with a line by the save button, in the pattern and a single
          date; a day stops adding at 20; «برنامهٔ ثابت» shows a session the pattern no longer has
          as «دیگر نیست», off, so the save is not refused for it
  - [x] **15.6e** VIP sessions (decided 1405/08/10, built 1405/08/11, `task/15.6-timetable`, §15
        *VIP sessions*): a «VIP» toggle in each session box of the pattern and of a single date,
        kept by «کپی به روزهای دیگر»; the label beside the session in the pattern, the days ahead,
        today's sessions, «شاگردان سانس», «برنامهٔ ثابت»'s choices, and the student's «سانس‌های من»
        and «جابه‌جایی». A label only; a migration adds `is_vip` (false) to both session tables
  - [x] **15.6c** cancelling a session: the SMS and the in-app notice to that day's students
        (decided and built 1405/08/12, `task/15.6-timetable`, §15 *A cancelled session*; the
        developer took Claude's four proposals). A save of the timetable (one date,
        «برگرداندن به الگو», the weekly pattern) that removes a session a student is in or moves its
        times writes a `session_cancellations` row per student and session, under one change id.
        The member's home opens with «سانس لغو شد» and «دیدم»
        (`/api/site/me/sessions/cancelled`, `/seen`); the student gets one SMS per save, kind
        `SessionCancelled` («لغو سانس» under «اپ باشگاه» in «تنظیمات پیامک», off at first), only for
        a date within 7 days, at 08:00 for a save after 22:00, checked again when it goes. Migration
        `AddSessionCancellations` (a new table, `notifications.timetable_change_id`,
        `sms_settings.session_cancelled_enabled` false); the panel's section «پیامک به مربیان» is
        now «اپ باشگاه»
  - [x] **15.6f** after trying it (the developer, 1405/08/13, `task/15.6-timetable`, §15 *The
        trainer's sessions*): the trainer's page is «تمام سانس‌های من»; «روزهای پیش رو» shows 4
        weeks (`TimetableRules.DaysShown`, 28 days; the timetable still reaches 12); a session runs
        from 07:00 to 22:00 on the quarter hour (`Timetable.OutsideHours`, `MinuteStep` 15), the
        hour boxes 07 to 22 and the minutes 00/15/30/45. Migration `LimitSessionHours` changes the
        time checks of the six session tables (none on the server yet)
  - [x] **15.6d, the student picks their sessions, the trainer confirms** (the developer,
        1405/08/09; **wanted later**, 1405/08/19; plan approved and built 1405/09/25, 2026-12-16,
        on `task/15.6d-member-picks-sessions` from 15.7r's `8bc8c38`). BUSINESS_RULES.md §15
        *The student picks their sessions*, §10 *SMS settings*, `docs/sms-texts.md`
    - **The permission**: `TrainerLink.SelfPickPerWeek` (1–7, `AllowSelfPick` needs a period,
      `StopSelfPick`); `PUT /api/site/coaching/students/{memberId}/schedule/self-pick`
      (`SetSelfPickHandler`; `null` takes it back and closes the pick waiting). The card
      «برنامه‌چینی شاگرد» on «برنامهٔ ثابت» (`StudentSelfPickCard`), 3 to start with
    - **The pick**: `ScheduleRequest` + `ScheduleRequestSlot` (Domain, Bookings), eight statuses
      (Waiting, Accepted, Declined, Cancelled, Replaced, Superseded, PermissionStopped,
      LinkEnded). `BookingRules.CheckSelfPick` (count, one a day), `SelfPickChoices` (the
      latest pattern's non-VIP sessions, «پر» when a date is full of others), `SelfPickEndsOn`,
      `PeriodRuns`. `POST /api/site/me/sessions/schedule-request` (and `/cancel`);
      `MySessionsResponse.SelfPick` feeds the grid (`SelfPickCard`, a real table, rows the times,
      columns the days with a session) and the home's line
    - **The answer**: `POST /api/site/coaching/schedule-requests/{id}/accept` saves through
      `FixedScheduleChange` (from now to the period's last day; full dates → nothing saved,
      `ScheduleCheckResponse.Full`), `/decline`. Listed in «درخواست‌ها»
      (`StudentsResponse.ScheduleRequests`, counted) and on «برنامهٔ ثابت»
      (`StudentScheduleResponse.ScheduleRequest`), both through `ScheduleRequestAnswer`. Closed by
      the trainer's own save (Superseded), the permission taken back, and every link end
      (`ScheduleRequests.CloseForEndedLinksAsync` beside the renewals')
    - **The SMS** `ScheduleRequest` to the trainer: «برنامه‌چینی شاگرد» under «اپ باشگاه», off at
      first, «جدید» until `scheduleRequestNewUntil` (set to the release night plus 8 days when
      releasing); `ScheduleRequestSms` after the commit, `ScheduleRequestSmsJob` /
      `SendScheduleRequestSmsHandler` at once or 10:00 after 22:00, only while the pick waits; one
      per member, trainer and day (partial unique index)
    - **Errors**: `Bookings.SelfPickNotAllowed`, `SelfPickTooMany`, `SelfPickOnePerDay`,
      `SelfPickNotOffered`, `PeriodOver`, `NoScheduleRequest`, `ScheduleRequestNotFound`,
      `ScheduleRequestNotWaiting`; `Coaching.SelfPickPerWeekOutOfRange`, `SelfPickNeedsPeriod`
    - **Migration** `AddScheduleRequests`: `trainer_links.self_pick_per_week` (null, 1–7 check),
      `sms_settings.schedule_request_enabled` (false), the tables `schedule_requests` (one waiting
      per link, partial unique) and `schedule_request_slots`, the notifications' kind, event and
      trainer checks widened. Additive: every server row passes as it is
    - **Tests**: domain (`ScheduleRequestTests`, the rules, `TrainerLink.AllowSelfPick`, the text,
      `Notification.ForScheduleRequest`); integration (`ScheduleRequestTests` 30,
      `ScheduleRequestSmsTests` 8, the settings and samples); Vitest (`SelfPick.test.tsx` 15, the
      SMS card). Filtered runs green: domain 1586, integration 981 (Coaching, Bookings,
      Notifications, Timetables, Architecture, Persistence, Admin, Audit, the error catalog),
      Vitest 472 (site, SMS, audit); lint, format and `tsc -b` clean. A new e2e,
      `siteSelfPick.spec.ts` (two phones at 390 px: allow, pick, confirm, the program on both
      sides), green alone on the production stack; its screenshots walked, which moved the home's
      «چیدن برنامه» to a primary button and gave «برنامهٔ ثابت» its own empty text. The full run,
      review and the whole `npm run e2e` with the batch after 15.7t
    - **No students' video for now**: only if the grid confuses them
    - **Answered by the developer on 1405/09/25 (2026-12-16)**, before the plan:
      - **Only the students the trainer allows** (one by one) define their own sessions; **never
        VIP** (15.6e), not at all
      - **One fixed weekly program for the whole coaching period**, picked once, not week by week.
        If a trainer later wants otherwise, a "varying, for the whole month" choice is added then
      - **The trainer sets the cap** (how many sessions a week)
      - **The trainer confirms** the student's program; once the student has built it, the trainer
        is told **in the app and by SMS** («فلانی برنامه‌اش را چید»)
      - **Simple**: a table (grid) of the trainer's sessions, picked with easy taps, so the student
        is not lost. The students' video only if it turns out to be needed
    - **Review and the full run** (1405/09/26, 2026-12-17, with the batch): fixed before the
      release:
      - the student's current program, when it ends before the period, could not be sent as it is
        (`nothingNewIn`)
      - two trainers saving at once could give a 500: `SetStudentSchedule` now takes the coaching
        lock before the trainer's, as every handler taking both does
      - a missing `slots` list gave a 500 in four validators: `Cascade(CascadeMode.Stop)`, now 400
      - a failed save left the lists stale (the error now refreshes them too); a trainer's own save
        refreshes «درخواست‌ها»
      - the home's and the card's texts for a period over or a pick waiting
      - **«تأیید» in the period's last week** (decided by the developer): `BookingRules.WithDatesLeft`
        leaves out a picked day with no date left; none left → `Bookings.PeriodOver`, the pick
        waits. The real fix is 15.6g
      - **Lowering the number or a later VIP**: accepted as sent (decided by the developer)
      - Tests added: domain `WithDatesLeft` 3; integration `ScheduleRequestTests` +7 (the last
        week, no day left, no list, another trainer's pick and student, the link ended by either
        side); Vitest `SelfPick.test.tsx` +2
  - [x] **15.6g, a pick holds its places while it waits** (decided by the developer, 1405/09/26;
        plan approved and built 1405/10/04, 2026-12-25, on `task/15.6g-pick-holds-places` from
        `main`, beside 17.4, and merged after it; not released). BUSINESS_RULES.md §15 *The student picks
        their sessions*. **No migration**: the places held are worked out from the waiting picks on
        each read (`BookingRules.WaitingPlaces`, read by `WaitingPlaces.OfTrainerAsync`), so a
        rollback is harmless
    - **Counted wherever room is**: `Fit` (the trainer's save, its check, «تأیید»), `CheckJoin`
      («جابه‌جایی», «می‌آیم», the openings) and `SelfPickChoices` (the grid and the send) each take
      them as an argument of their own, a `WaitingPlace`, never a `BookedPlace`: attendance, the
      top students and the cancelled sessions cannot take one for a student who is in. The
      student's own never counts against them
    - **«تأیید»** counts only the picks sent before it, or two over the room would block each other
    - **Whoever is in a session already** keeps their place before a pick that waits (decided by the
      developer after the review, 1405/10/04): `Fit` takes the student's places from before the
      save, and `SelfPickChoices` passes over the picks of others where the student is
    - **What the trainer sees**: `waiting` on the timetable's sessions, the date's students, the
      full dates (`FullSessionResponse`) and the warning before a change; `FullSessionsAlert` shared
      by «ذخیره برنامه» and «تأیید»
    - **What the first note expected and is not so**: `WithDatesLeft` stays (a day gone by has no
      place to hold), and «تأیید» can still find a date full once something changes after the pick
      was sent (§15 lists the four ways)
    - **Tests**: domain +17, integration +20 (each way of closing frees the places; a pick against a
      move for the last place, with the trainer's lock held by the test), Vitest +2,
      `siteSelfPick.spec.ts` sees the place held on the trainer's phone
    - **Reviewed** 1405/10/04 with `code-reviewer`: nothing important; its four small findings are
      fixed. The whole `npm run e2e` passed before those fixes (26, and the hidden showcase's 2
      skipped). After them: backend 4411 (1676 domain, 2735 integration) and the self pick,
      bookings and timetable end-to-end files again

#### 15.7 Attendance for the trainer (پیگیری حضور)
Decided 1405/08/13 (§15 *Attendance for the trainer*): on time up to 15 minutes after the start,
a check-in counts from 30 minutes before (earlier when the visit was still open at the start),
after the end it stays absent with «بعد از سانس آمد», leave and cancelled are not absent, the
alert is in the app only. Worked out from the check-ins, no table and no migration.
- [x] **15.7a, the backend** (built 1405/08/13, `task/15.6-timetable`): `PresenceRules` (Domain)
      gives each place its state from that day's check-ins (on time, late, absent with «بعد از
      سانس آمد», not yet; leave and cancelled from the place itself); `/api/site/coaching/today`
      (today's sessions, removed ones under their old times, each student's state and check-in
      time; the absent card reads it) and `/api/site/coaching/students/{memberId}/attendance?from&to`
      (62 days at most, up to today, each session with its state and an earlier trainer's name,
      the totals). Error `Bookings.AttendanceRangeInvalid`
- [x] **15.7b, the screens** (built 1405/08/13, `task/15.6-timetable`, `web/src/site/attendance/`):
      «حضور امروز» (`/today`, from «سانس‌های امروز»; a box per session with each student's
      state and check-in time, refreshes every minute and says when it last did); the card
      «غایبان امروز» at the top of the trainer's home, only when a session has ended with someone
      absent; «حضور» beside «برنامهٔ ثابت» in «شاگردان من» (`/students/:memberId/attendance`, a
      page of its own rather than a tab): a Jalali month with «ماه قبل» / «ماه بعد» up to this
      one, the totals in five small boxes, each session with its state and an earlier trainer's name
- [x] **Release 2, released 1405/08/14 (2026-11-05), 02:39, as `20261105-0239-0ed5c54`** (previous
      `20261103-1408-cd5de81`). It had been *held* (the developer, 1405/08/13) until a trainer
      could manage a student; released after all (the developer: «همه چی میخام بره»): 15.6, 15.7,
      14.2's links and the public page's day of work (the tour, the gym's own photos undarkened,
      the gallery, the first trainer's card, hours and contact in one section); 15.4d next
  - Before: on `task/15.6-timetable`, `dotnet build` 0 warnings, `dotnet test` 3365 green (1244
    domain, 2121 integration), 1379 Vitest, lint, `format:check`, `npm run build`; `npm run e2e`
    18 green; `npm run screenshots` committed (`a8d67d2`); merged into `main` as `0ed5c54`
  - Server before: `TAG=20261103-1408-cd5de81`, api and postgres healthy, disk 12%, 2.8 GiB memory
    available; six migrations (`AddTrainerTimetable` to `LimitSessionHours`), only
    `AddSessionCancellations` touches rows already there (three checks on `notifications`,
    widened): a read-only count of rows outside the new kinds gave 0. Rows: 342 members, 419
    subscriptions, 780 payments, 2204 attendances, 540 notifications. `./backup.sh run` →
    `gym-20261105-023452.dump` (1,967,310 bytes, sha256 `2c59e9d5…948bc`), copied to
    `D:\gymbackups`, the hashes matching
  - After: the new tag running, api healthy, no error in the API's log; the same row counts, 65
    migrations applied (the repository's 65); from outside the panel, `/health`, the public page
    and the app answer 200, and the public page is the new one (Ali Sharifipour's card, the
    Neshan links, the gallery, the 12-stop tour)
  - A rollback to `20261103-1408-cd5de81` is safe: the migrations only add tables, nullable
    columns and columns with defaults, and widen checks; the old version ignores them

#### 15.7c The app's pages downloaded when first opened
Asked for by the developer 1405/08/19 (2026-11-10), after 15.4d, and built the same day on
`task/15.7c-lazy-routes` (made from 15.4d's branch), not merged or released. The site app's main
script was 689 kB (545 kB on 1405/08/12), over Vite's 500 kB, so the first opening on a weak mobile
connection waited for every screen, the trainer's too.
- [x] The heavier pages became lazy routes, as the sign-up page already was (`lazyPage` in
      `site/routes.tsx`): «انتخاب مربی», «تمام سانس‌های من», «برنامهٔ ثابت», «سانس‌های من»,
      «حضور امروز», a student's «حضور»; each shows `LoadingState` when opened straight on its
      address. The two timetable pages took `JalaliDateField`, and with it the calendar package
      (`components/FormField.tsx`, 85 kB), out of the first download
- [x] Measured (the scripts `index.html` loads and what they import): the first download 689 →
      552 kB; Vite's warning is gone only because the shared code became its own file
      (`api-*.js`, 212 kB), not because the first download is under 500 kB. Left in it: React,
      the router and the other base packages (~370 kB), the sign-in screen with React Hook Form
      (~40 kB, never used by someone already signed in), `lib/errors.ts` (24 kB, every panel code)
- [ ] Later, if wanted (the developer, 1405/08/19: "not needed for now, we decide when we add
      more pages"): the sign-in screen as a lazy route (→ ~512 kB; a newcomer from the QR waits a
      moment more) and the site's own copy of the error messages it needs (→ ~490 kB, with a test
      that no site code is missing)

#### 15.7d More in the attendance (from the developer's list)
Decided 1405/08/19 (2026-11-10), §15 *More for the trainer, decided with 15.7d*; on
`task/15.7d-attendance-more` (worktree `D:\GymManagement-15.7d`, made from 15.7c's branch), not
merged or released. Worked out from the desk's check-ins as before: no table, no migration.
- [x] **Backend** (built 1405/08/19): «زودتر آمد» (`PresenceMark.MinutesEarly`) and the check-out
      (`PresenceMark.Visit`; `DayVisit.CheckedOutAt` and `AutoClosed`, read beside `LeftAt`, which
      the rules keep using) in both responses; `GetTrainerToday` became `GetTrainerDay`, behind
      `/api/site/coaching/today` (kept, for an app still on the old page) and the new
      `/coaching/days/{date}` (error `Bookings.AttendanceDayInFuture`), with `DayTotals` and
      «آمدند، بدون سانس» (`PresenceRules.OutsideSessions`, the trainer's links that day); the
      student's month lists `Outside` from the link's start. No migration
- [x] **Screens** (built 1405/08/19, `web/src/site/attendance/`, `coaching/`): `DayPage` replaces
      `TodayPage` (`/today?date=`, «روز قبل» / «روز بعد» and `JalaliCalendarField`, a later date
      opens today; only today refreshes), `DayTotalsBoxes` on it and in `TodayCountsCard` («امروز»
      on the home, only on a day with sessions), the check-out and «زودتر آمد» under
      `PresenceBadge`, «خارج از سانس» in the month, `TrainerRequestsCard` («درخواست‌ها (n)», the
      home's first card) split from `TrainerArea`, whose search box uses `matchesStudent`
- [x] **After seeing it** (the developer, 1405/08/19): a check-in after the session ended is its
      own state, `SessionPresence.CameAfter` («بعد از سانس آمد», not absent, out of «غایبان
      امروز»), with its own box in the day's counts and the month's totals; early and late show
      their minutes from the start (`MinutesEarly`, `MinutesLate`: «۱۰ دقیقه زودتر آمد», «۲۵ دقیقه
      تأخیر»)
- [x] **15.7e, notes on sessions (یادداشت سانس)** (backend, screens, migration; built 1405/08/20 on
      `task/15.7e-session-notes`, from 15.7j's branch; §15 *Session notes*). "Extra time" was asked
      on 1405/08/19 (the trainer putting a student in a date outside their fixed schedule, for those
      who work and cannot come at their time) and **dropped for now** by the developer the same day,
      not to be raised again unless asked. *Asked first, 1405/08/20:* both kinds of note; every
      student of the session sees them, those on leave too; only under the session; only the trainer
      writes
  - **Domain**: `PlannedSession`/`WeeklySession.Note` (kept trimmed, blank is none) on
    `WeekPatternSession` and `TimetableDaySession`, checked by `TimetableRules.CheckDay`
    (`SessionNoteText.MaxStandingLength`, 100); `SessionNote` (`Write`, `Rewrite`, `CheckChange`:
    until the session ends, 300 characters); errors `Timetable.NoteTooLong`, `DateNoteTooLong`,
    `NoteEmpty`, `NoteSessionEnded`, `NoteNotFound`
  - **Database**: migration `AddSessionNotes`: a nullable `note varchar(100)` on both session tables
    with `ck_…_note_not_blank`; `session_notes` (trainer, date, times, `text varchar(300)`, `xmin`),
    unique per trainer, date and times, the time checks and `ck_session_notes_text_not_blank`. It
    only adds: no existing row changes. In «گزارش تغییرات» as «یادداشت سانس یک روز» and
    «یادداشت ثابت» (`auditFields.json`)
  - **API**: `note` in the pattern and day saves and in «تمام سانس‌های من»;
    `PUT /api/site/timetable/days/{date}/note` and `POST …/note/remove` (under the trainer's lock,
    answering with «شاگردان سانس», which also gained `ended`); `note` and `dateNote` on each session
    of «شاگردان سانس», the day of attendance, and on every place of «سانس‌های من» and «برنامهٔ ثابت»
    (`TimetableDates.DateNoteOf`, read with the timetable)
  - **Screens**: «یادداشت ثابت» box under each session in the editors; `SessionNotes` (pin for the
    standing note, calendar for the date's) under the session in «الگوی هفتگی», «شاگردان سانس», the
    day page, «سانس‌های من», the home's card and «برنامهٔ ثابت»; a mark on a noted session in «روزهای
    پیش رو»; `DateNoteEditor` in «شاگردان سانس» («یادداشت این روز», «ویرایش یادداشت», «پاک کردن
    یادداشت»)

#### The developer's list, part two (asked 1405/08/19, after 15.7d's screenshots)
Each part on its own branch and session, in this order (proposed by Claude); 15.7e fits anywhere.
- [x] **15.7f, the counts open their students** (screens only, no rule; built 1405/08/19 on
      `task/15.7f-count-filters`, from 15.7d's branch): a box of «امروز» on the home is a link to
      `/today?show=…`; on the day page a box is a toggle (`aria-pressed`) that keeps only its students
      and the sessions with one of them, pressed again everything; «شاگردان» is the counted ones (no
      «مرخصی», no «لغو شد»); «آمدند، بدون سانس» only unfiltered; «کسی در این دسته نیست.» when empty;
      the filter stays on «روز قبل» / «روز بعد» (`inFilter`, `parseDayFilter` in `attendance/dayFilter.ts`)
- [x] **15.7g, «پایان» off the home** (screens only): out of «شاگردان من», so a finger cannot hit it
      by mistake. *Proposed by Claude, accepted by the developer:* a card «پایان مربی‌گری» at the foot
      of the student's «برنامهٔ ثابت» page, asking first as before; once ended, back to the home
      (`bookings/StudentSchedulePage.tsx`)
  - **The member's side too** (asked by the developer 1405/08/20, with 15.7e: "not so much in
    sight"): in «مربی من» on the member's home, «تغییر مربی» and «پایان مربی‌گری» are small grey
    text at the card's foot (`ConfirmDialog`'s `quiet`); not removed, since §15 lets the member end
    the link and change trainer. «انتخاب مربی», with no trainer, stays the card's button
    (`coaching/MyTrainerCard.tsx`)
  - **«شاگردان من» a page of its own** (asked by the developer 1405/08/20, so the home stays short
    and the list comes only when opened): on the trainer's home a card «شاگردان من (۱۲)», every
    student counted (inactive ones too, as the list shows them), with «دورهٔ مینا رضایی رسیدگی
    می‌خواهد.» when a period needs the trainer (ending within three days, over, or not given;
    two names at most, then «دورهٔ ۳ شاگرد رسیدگی می‌خواهد.», the developer's wording), since
    15.7h's marks are on the page now. It opens
    `/students` (`coaching/StudentsPage.tsx`, a lazy page of 3 kB: search, «حضور» and «برنامه»,
    the short name of «برنامهٔ ثابت», always on the student's line; the period's mark «۲ روز»,
    without «مانده», and «روز آخر», all the developer's, 1405/08/20);
    a student's «برنامهٔ ثابت» and «حضور» go back to it, and ending the coaching lands on it. The
    count comes from the same read as the requests' card, which the home makes anyway, so the data
    sent is the same as before
- [x] **15.7h, the coaching period (دورهٔ مربی‌گری)** (backend, screens, migration; built 1405/08/19
      on `task/15.7h-coaching-period`, from 15.7g's branch). *Decided by the developer:* a period is
      **one month** by default; **the trainer types the number of days when accepting a request**;
      this replaces the 6-to-8-week program. *Answered 1405/08/19* (§15 *The coaching period*): 30
      days to start with, 7 to 84; at the end the sessions stop and the link stays; «تمدید» always,
      after the last day; the links already on the server get no period and the trainer types their
      days left (1 to 84), the developer's own answer
- [x] **Domain**: `CoachingPeriod` (`DefaultDays`, `MinDays`, `MaxDays`, `MinDaysLeft`),
      `TrainerLink.Periods` and `Renew(days, today)`, `TrainerRequest.Accept(today, days = 30)`
      (a wrong number leaves the request waiting), `FixedSchedule.Create(…, periodEndsOn)` and
      `EndOnPeriodEnd`; errors `Coaching.PeriodDaysOutOfRange`, `Bookings.ScheduleAfterPeriod`
- [x] **Database**: migration `AddCoachingPeriods` (`coaching_periods`: link, first and last day;
      checks `ends_on >= starts_on` and at most 84 days; the exclusion constraint
      `ex_coaching_periods_link_id_dates`, by hand). No row for the existing links: nothing refused
- [x] **API**: `POST /coaching/requests/{id}/accept` takes an optional `{ days }` (none: 30, for an
      app still on the old page); `POST /coaching/students/{memberId}/period { days }` renews, or
      gives the days left, and cuts the old program past them (`RenewCoachingPeriodHandler`, the
      coaching lock then the trainer's); `periodEndsOn` in «شاگردان من», «مربی من» and the student's
      «برنامهٔ ثابت»
- [x] **Screens**: `PeriodDaysForm` (Persian or English digits, the dates under the box) on
      «پذیرفتن» and in the card «دورهٔ مربی‌گری» on «برنامهٔ ثابت» («تمدید»; for a student from
      before, «روزهای باقی‌مانده» with a warning when the program is cut); the program's last date
      is the period's by default, no new program once it is over; marks in «شاگردان من»
      (`coaching/period.ts`); the member's line under the trainer's name
- [x] **15.7i, leave by request (مرخصی با درخواست)** (backend, screens, migration; built 1405/08/19
      on `task/15.7i-leave-requests`, from 15.7h's branch). *Decided by the developer:* the student
      asks, the trainer accepts, then the student may stay away; coming anyway counts, «مرخصی داشت».
      *Answered 1405/08/19* (§15 *Leave by request*): by the day before; unanswered at the start is
      declined; an accepted leave frees the place; the trainer is told in their app; «می‌آیم» and
      moving left to Claude («می‌آیم» while there is room, moving free)
- [x] **Domain**: `LeaveRequest` (`Create` by the day before, `Accept`/`Decline` until the start,
      `TakeBack`, `StateOn`: waiting at the start reads declined), `LeaveRequestStatus`,
      `PresenceRules.MarkOnLeave` and `PresenceMark.HadLeave`; errors `Bookings.LeaveTooLate`,
      `LeaveAlreadyAsked`, `LeaveRequestNotFound`, `LeaveNotWaiting`
- [x] **Database**: migration `AddLeaveRequests` (`leave_requests`; the partial unique index
      `ux_leave_requests_one_live_per_place` on waiting or accepted; checks on status, times, and
      `requested_on < date`). The «نمی‌آیم» skips already saved stay leaves
- [x] **API**: `POST /me/sessions/leave` now asks (an app on the old page asks too);
      `POST /me/sessions/leave/cancel`; «می‌آیم» takes the accepted request back;
      `GET /coaching/leave-requests`, `POST /coaching/leave-requests/{id}/accept|decline` (accept
      skips the date as «نمی‌آیم» did, or removes a date moved to); `leave` on the member's dates;
      `hadLeave` in the day and the month; leaves read from the skips and the accepted requests
- [x] **Screens**: «درخواست مرخصی» (greyed out for today), «در انتظار تأیید مربی» with «لغو درخواست»,
      «مرخصی رد شد», «مرخصی» with «می‌آیم» in «سانس‌های من»; `LeaveRequestsCard` on the trainer's
      home; «مرخصی داشت» under the badge in the day and the month; e2e asks, accepts and takes back

- [x] **15.7j, «حضور من», the member's own attendance** (built 1405/08/19 on
      `task/15.7j-my-attendance`, from `main` after the merge of 15.7i and 16.1; no migration;
      §15 *The member's own attendance*). `AttendanceReading` (Application/Bookings) reads one
      member's month for both sides, so the trainer's «حضور» and the member's never differ;
      `GET /api/site/me/attendance?from&to` (`GetMyAttendanceHandler`, member only, 62 days at most,
      no «خارج از سانس», the trainer now unnamed); `/my-attendance` (`MyAttendancePage`) from a
      «حضور من» button in «سانس‌های من»; `AttendanceMonth` and `MonthNavigator` shared with the
      trainer's page

#### The developer's list, part three: the period and attendance (asked 1405/08/24)
A trainer renewed one student's period several times by mistake (a real screenshot) and could not
undo it. Rules settled the same day (§15 *The coaching period*, *Timetable and attendance*). Each
on its own branch and session, in this order (proposed by Claude, accepted):
- [x] **15.7k, «ویرایش دوره» and asking before «تمدید»** (built 1405/08/24 on
      `task/15.7k-edit-period`; no migration): the trainer types the days left (1 to 84 from today)
      while the coaching runs; later periods left out go, the one the last day falls in ends on it;
      shortening cuts the fixed program as the days left of a student from before do, warned first;
      the past never changes; audit log; «بله، تمدید» / «بله، ثبت» before saving. Fixes the real
      case by the trainer's own hand
  - **Domain**: `TrainerLink.SetDaysLeft(daysLeft, today)` (later than the period's 84 days: the
    rest is a new period right after it), `CoachingPeriod.EndOn`, error `Coaching.PeriodNotRunning`
  - **API**: `POST /coaching/students/{memberId}/period/days-left { daysLeft }`
    (`SetCoachingDaysLeftHandler`, the coaching lock then the trainer's); the cut shared with
    «تمدید» as `CoachingPeriods.CutAfterAsync`
  - **Screens**: «ویرایش دوره» beside «تمدید» while the period runs (`PeriodDaysForm`, the days left
    to start with, the cut warned); `PeriodQuestion` before both (`bookings/StudentSchedulePage.tsx`)
- [x] **15.7l, «شاگردان من»: active and inactive** (built 1405/08/28 on
      `task/15.7l-active-students`, from `main` after the showcase release; screens only, no API
      change: the list already carries `periodEndsOn`): a closed part «غیرفعال (n)» under the
      active students; search in both; the home's count and «رسیدگی می‌خواهد» active only
  - **Screens**: `isActiveStudent` (`coaching/period.ts`: not over), `StudentsPage` in two lists
    («شاگردان من», «شاگردان غیرفعال») under one search, the part a button with `aria-expanded`
    that a search opens by itself; the title and `TrainerArea`'s card count the active ones
  - **Tests**: three new Vitest cases (the closed part, a search finding an inactive student,
    every period over) and the marks' case updated; walked at 390 px and 1440 px with a mocked API
- [x] **15.7m, the new on-time window** (built 1405/08/28 on `task/15.7m-on-time-window`, from
      15.7l's branch; domain, screens, no migration): 15 minutes before to 5 after is on time;
      earlier «زودتر از موعد» with minutes from the start; later «تأخیر» from the start; earlier
      days by the same rule (`PresenceRules`), since nothing is stored
  - **Domain**: `PresenceRules.OnTimeBeforeMinutes` (15) and `OnTimeAfterMinutes` (5) in place of
    `OnTimeMinutes`; a state of its own, `SessionPresence.Early` (8), with `MinutesEarly` only for
    it; `IsPresent()` (early, on time, late) for every count and for «مرخصی داشت»
  - **API**: the month's totals carry `early`; the day's «حاضر» counts it (types regenerated)
  - **Screens** (the developer took both of Claude's proposals): a badge «زودتر از موعد ۱۲:۳۰»
    with «۳۰ دقیقه زودتر از موعد» under it, as «با تأخیر» has its minutes, in a turquoise of its
    own (`--early`, Badge `early`; the developer, after the first screenshots: not on time's green); the «حاضر» box
    shows the early too; the month's totals four a row, the first row came (زودتر از موعد،
    به‌موقع، با تأخیر، بعد از سانس), the second did not (غایب، مرخصی، لغو شد), for the trainer's
    «حضور» and the member's «حضور من» alike
  - **Tests**: the domain's edges (12:44 early, 12:45 and 13:05 on time, 13:05:40 still on time,
    13:06 late, an early visit still open at the start, leave and early), the integration cases
    moved to the new window, Vitest for the badge, the «حاضر» box and the seven boxes
- [x] **15.7n, the SMS of the period's last days (پیامک پایان دوره)** (built 1405/08/28 on
      `task/15.7n-period-end-sms`, from 15.7m's branch; backend, panel, site, migration): a new
      member kind with its *N* (3 to 14, 7 to start, off at first), once per link and last day, the
      text in `SmsText` and `docs/sms-texts.md`; the trainer's mark in «شاگردان من» from the same *N*
      (in place of 3 days). The developer took Claude's three proposals: *N* never empty, the
      trainer's name cut at 3 words, released with 15.7o (or left off until then). **At release**:
      set `periodEndingNewUntil` (`SmsSettingsPage.tsx`) to a week after the release day
  - **Domain**: `NotificationKind.CoachingPeriodEnding`; `Notification.ForCoachingPeriodEnding`
    with `TrainerLinkId` and `PeriodEndsOn`; `SmsSettings.CoachingPeriodEnding{Enabled,Days,SendTime}`
    (`DefaultCoachingPeriodEndingDays` 7, `CheckThreshold` refuses an empty number for this kind
    only), error `Sms.CoachingPeriodEndingDaysOutOfRange`; `SmsAudience.CoachingDaysLeftToText`
    (1 to *N* days left, the last period longer than *N*); `SmsText.ForCoachingPeriodEnding` with
    `GymSignature` on its own line (three SMS parts, pointed out to the developer)
  - **Database**: migration `AddCoachingPeriodSms` (adds only: three `sms_settings` columns, the
    days `NOT NULL` from 7 with a 3–14 check and "on means a time"; `notifications.trainer_link_id`
    with a foreign key and `period_ends_on`; the partial unique index
    `ix_notifications_one_period_ending_per_link_and_last_day`; the kind in the two kind checks and
    `ck_notifications_link_only_for_coaching_period_ending`)
  - **Application/API**: `CoachingPeriodEndingCandidate` in the daily run (an open link of an
    active member, its latest period ending within the window, no SMS yet for that last day); the
    settings' response, command and validator carry `coachingPeriodEnding`; the samples too, with
    «علی شریفی‌پور»; `StudentsResponse.PeriodSoonDays` (types regenerated)
  - **Panel**: the card «پایان دورهٔ مربی‌گری» among the members' kinds, its days, time, the note
    that the trainer's mark follows it, its sample, and «جدید» for a week (`KindCard`'s `badge`, only
    on that card); the kind's label on «پیامک‌ها»; the audit labels
  - **Site**: `periodMark(state, soonDays)` and `soonDaysOf` (`coaching/period.ts`) in place of
    `periodSoonDays = 3`, in «شاگردان من» and the home's «رسیدگی می‌خواهد»
  - **Tests**: domain (the window's edges, the short last period, a renewal starting tomorrow,
    the text, the settings' 3–14 and empty), integration (`CoachingPeriodEndingTests`: once per last
    day, a missed run's real days, the last day, the settings' number, a renewal's and an edit's
    new last day, none for ended/deactivated/unset/over/short/renewed, the kind off, the unique
    index and the checks; the settings endpoint; the samples; `periodSoonDays` on the list), Vitest
    (the card, its save and refusals, the badge's week, the site's mark at 7 and 10)
- [x] **15.7o, «درخواست تمدید»** (built 1405/08/28 on `task/15.7o-renewal-requests`, from 15.7n's
      branch; backend, screens, migration): the member asks in «مربی من» from *N* days left and
      after the end; one waiting per link, «لغو درخواست»; the trainer answers in «درخواست‌ها» with
      «تمدید» (days box, asked first) or «رد کردن»; a «تمدید» on «برنامهٔ ثابت» answers it; ending
      the coaching closes it. The developer took Claude's five proposals with the plan (§15 *The
      coaching period*, *Decided with 15.7o's plan*): the decline shows only while the last day is
      the one asked about; a later «ویرایش» answers it, an earlier one does not; a deactivated
      member's request is left out of «درخواست‌ها»; no confirmation and no daily limit for asking;
      no card for the member when renewed. Released with 15.7n (its SMS points here)
  - **Domain**: `RenewalRequest` (`Create(link, today, soonDays)`, `CanAsk`, `Renew`, `Decline`,
    `Cancel`, `CloseForEndedLink`, `ShowsDecline`; the last day asked about kept as
    `PeriodEndsOn`), `RenewalRequestStatus`; errors `Coaching.RenewalNotYet`, `NoRenewalRequest`,
    `RenewalRequestNotFound`, `RenewalNoLongerPending`
  - **Database**: migration `AddRenewalRequests` (adds only: `renewal_requests` with the partial
    unique index `ux_renewal_requests_one_pending_per_link`, an index on link and creation, checks
    on the status, «the answer has a day» and «not answered before asked»)
  - **Application/API**: `POST /my-trainer/renewal-request` and `.../cancel` (member);
    `POST /coaching/renewal-requests/{id}/accept { days }` and `.../decline` (trainer, the accept
    renews as «تمدید» does, under the coaching lock then the trainer's); «مربی من» carries `renewal`
    and `canAskRenewal`, the trainer's list `renewalRequests`; `RenewalRequests` (Application/Coaching)
    answers a waiting one from «تمدید» and a later «ویرایش», and closes it at each of the four ends
    of a link (the member, the trainer, a new trainer, the Owner stopping the trainer);
    `CoachingPeriods.SoonDaysAsync` shared with the trainer's mark; audit labels; types regenerated
  - **Screens**: «درخواست تمدید», «درخواست تمدید در انتظار پاسخ مربی» with «لغو درخواست» and
    «درخواست تمدید رد شد» in «مربی من» (`RenewalPart`); the renewals under the requests in
    `TrainerRequestsCard`, counted in its title, «درخواست تمدید، دوره تا …» or «… تمام شد», «تمدید»
    with the days box from the day after the last day and the question, «رد کردن» at once;
    `PeriodQuestion` and `renewQuestion` moved out of «برنامهٔ ثابت» to share them
  - **Tests**: domain (the window's edges, the settings' number, no period, an ended link, after a
    renewal, the answers and the decline's showing), integration (`RenewalRequestTests`, 35: asking,
    twice, too early, after the end, no period, no trainer, the trainer's token, the audit log;
    cancelling; «تمدید» before and after the end, the days out of range, taken back meanwhile,
    another trainer's; declining, asking again, the decline hidden by a moved last day; «تمدید» on
    the page and «ویرایش» later, earlier and the same; the four ends; a deactivated member; the
    index and the checks), Vitest (12: the member's three states and the refusal, the trainer's
    count, details, «تمدید» asked first, cancelling the question, a period over, declining, a
    refusal), e2e (the coaching spec accepts with 7 days, asks and renews); walked at 390 px and
    1440 px with a mocked API
- [x] **Released 1405/08/29 (2026-11-20), 01:57, as `20261120-0157-6c8876c`** (previous
      `20261119-1307-cd3178e`), late at night: 15.7l, 15.7m, 15.7n and 15.7o, merged into `main`
      as `cd183b6`. Left out on purpose (the developer): 6.5.39, the free plan for a guest, on its
      own branch. The monthly assessment (15.8/15.9) stays off the server
  - Before: on `task/15.7o-renewal-requests`, `dotnet test` 3915 green with no warnings, 1526
    Vitest, lint, `format:check`; `npm run e2e` 23 green after one test fix (`2a132f5`: the
    renewal case read the member's days before the server had answered, see LEARNING.md 15.7o);
    on `main`, the tree the same as the tested branch, plus `periodEndingNewUntil` set to
    2026-11-28 (`2966ff6`: «جدید» on the SMS card until 1405/09/06), `npm run build`, and
    `npm run screenshots` committed (`6c8876c`)
  - Migrations: `AddCoachingPeriodSms` (three `sms_settings` columns with defaults that pass their
    checks; `ck_notifications_event_matches_kind` and `ck_notifications_kind` the same clauses as
    before plus the new kind; the link check holds for every old row, whose new columns are empty)
    and `AddRenewalRequests` (a new table). No read-only query needed: no existing row can fail
  - Server before (read-only): api and postgres healthy, disk 16%, 2.8 GiB memory available.
    Rows: 441 members, 620 subscriptions, 1327 payments, 4174 attendances, 35 trainer links, 35
    coaching periods, 1114 notifications. `./backup.sh run` → `gym-20261120-015209.dump`
    (3,490,868 bytes, sha256 `ac2d0597…e34ca1`) and `files-20261120-015209.tar.gz` (113 bytes),
    both copied to `D:\gymbackups`, the hashes matching. The developer ran `release.sh` through
    a new ssh-agent, so the key's passphrase was typed once
  - After: the new tag running, api healthy, no `ERR`/`FTL` in the API's log since the start;
    from outside, the panel's `/health` (`Healthy`), the panel, the app, the public page,
    `/shop/`, `/contact/` and `sitemap.xml` answer 200. Rows the same as before, and
    `renewal_requests` there and empty
  - A rollback to `20261119-1307-cd3178e` is harmless while «پایان دورهٔ مربی‌گری» stays off in
    «تنظیمات پیامک» (it starts off): the old version ignores the new columns and table, but could
    not read a `CoachingPeriodEnding` row in the SMS history once one is sent

#### The developer's list, part four (asked 1405/08/29, after the release above)
Asked right after the 2026-11-20 release; the plan written that night, to be built in a session of
its own. The developer answered three questions and changed the third answer (below).
- [x] **15.7p, the inactive students' card, the student's profile, and every visit in the month**
      (built 1405/08/29 on `task/15.7p-student-profile`, from `main`; screens and the student's
      attendance read, no migration), with the developer's asks of the same day, after seeing the
      first build: **every count box in its state's colour**; **«خارج از سانس» a session's own
      state**, in place of «بعد از سانس آمد» (missed the session but came that day at another
      hour, before or after: not absent; absent only when they did not come that day at all; dark
      blue); visits get a row only on a day with no session to come to, **«روز دیگر»**; **eight
      boxes, four a row, for the trainer and «حضور من» alike** (the member sees their own «روز
      دیگر», all of the month); and **the phone number only on the profile**, a call icon in its
      place in every list (§15 *Attendance for the trainer*, *The member's own attendance*, *The
      student's profile and every visit in the month*). A middle build that made such a session
      «غایب» with «خارج از سانس» rows was a misreading, corrected before any commit
  - **The developer's second round** (1405/08/29), as built:
    - Domain: `PresenceRules.Mark` gives `OutsideSession` (9) once the session ends with no
      check-in for it but another that day (shown: the first after the end, else the last before
      the start), `Absent` with none; `SessionPresence.CameAfter` (7) removed, never stored so
      nothing to carry; `MarkOnLeave` keeps «مرخصی» for a check-in at another hour
    - Application: `DayTotals.OutsideSession` in place of `CameAfter`; `AttendanceTotals` (early,
      on time, late, outside the session, absent, leave, cancelled, other-day visits);
      `OtherDayVisit` and `OtherDays` in place of 15.7p's first `OutsideVisit`/`Kind`, only for a
      day with no session still in the timetable (a cancelled or leave day is one); `GET
      /me/attendance` sends them too (every visit of the range)
    - Screens: `AttendanceMonth` eight boxes and the «روز دیگر» rows; the day page's five boxes
      with «خارج از سانس» (`DayFilter.outsideSession`; an old `?show=cameAfter` shows everyone);
      token `--outside-session` and Badge variant `outsideSession`; `Person` shows `CallButton` (a
      round call icon, «تماس با …») in place of the number, which only the profile shows, beside it
    - Tests: domain 1486, `PresenceTests` 53; Vitest updated (the day page's boxes, filter and
      colours, the absent card, the month's rows and eight boxes for both, the call icon in the
      lists and the number on the profile)
  - **Built, beyond the plan below** (Claude's, to show the developer on the screenshots):
    - The count boxes take their badge's colour (`attendance/tones.ts`, `toneOf(variant)`, so a
      box and its rows never differ): a pale tint mixed with the card's colour, not see-through
      (on the page's coloured background a see-through tint was muddy), the number in the colour;
      in the month (the trainer's and the member's «حضور من»), on the day page and in the home's
      «امروز»; a pressed box on the day page fills with its colour (`«شاگردان»` dark). Tokens
      `--early-ink` and `--other-day` (light and dark), Badge variant `otherDay`
    - The profile's period is one line, «تا …، n روز مانده» / «… تمام شد» / «مشخص نشده است», in
      amber when «شاگردان من» would mark it, instead of a badge repeating it; its back arrow goes
      to the list the student is in
    - On the day page a name is a link only for someone still the trainer's student (an earlier
      day may show a former one), from the students' read the home makes anyway
    - `studentsOf` and `StudentPart` in `coaching/period.ts`, so the home's cards do not pull the
      lazy list pages into the first download (15.7c); the two list pages share `StudentList.tsx`
    - The month's list is named «حضور ماه» (it holds visits too); with visits and no session the
      visits still show
  - **Tests**: integration `PresenceTests` 51 (8 new: two visits on a day with none, a cancelled
    day, a leave date, hours before the session, «بعد از سانس آمد» not repeated, the member's
    counts, the kind as text over the endpoint; the totals of the old ones); Vitest (the inactive
    card under «شاگردان من», its page and search, «شاگردان من» active only and its search, none
    inactive, the profile's lines, amber, over, a deactivated member, a missing student; the day
    page's names; the month's rows in order, the nine boxes and their colours, the member's seven;
    the day boxes' colours and the pressed one); walked at 390 px and 1440 px, light and dark, over
    `dev:site` with a mocked API (made-up students and visits)
  - **Decided by the developer** (1405/08/29), to write into BUSINESS_RULES.md §15 first:
    1. **«شاگردان غیرفعال (n)» is a card of its own on the trainer's home, right under «شاگردان
       من»**, opening its own page with its own search. «شاگردان من» lists the active students
       only. Replaces 15.7l's closed part «غیرفعال (n)» on the page (§15 *«شاگردان من» in two
       parts*). *Claude's proposal, to show the developer:* the card is not shown while there is
       no inactive student, as «درخواست‌ها» is not
    2. **A student's name opens their profile**, a new page: name, phone (opens the dialler),
       «از …», the coaching period with its days left and its mark («رو به اتمام», «تمام شده»,
       not given), and «حضور» and «برنامهٔ ثابت». Only what the trainer sees today: nothing of the
       member's plan or debt. The name opens it in «شاگردان من», «شاگردان غیرفعال» and the day
       page; the rows keep their «حضور» and «برنامه» buttons
    3. **The student's month lists every day they came** (replacing 15.7d's list «خارج از سانس» at
       the foot of the page, which goes):
       - each session with its state, as now; «بعد از سانس آمد» stays on its session and is not
         repeated
       - a visit on a day they had a session, that counts for none of it (came at 10:00 for an
         18:00 session, or the session was cancelled): its own row, **«خارج از سانس»**
       - a visit on a day with no session of theirs: its own row, **«روز دیگر», in purple**
       - in date and time order with the sessions
  - **Proposed by Claude, to show the developer on screenshots:**
    - The month's boxes count «خارج از سانس» and «روز دیگر» too. Nine boxes, so three a row in
      place of 15.7m's four: «زودتر از موعد، به‌موقع، تأخیر», then «بعد از سانس، خارج از سانس،
      روز دیگر», then «غایب، مرخصی، لغو شد»
    - The member's «حضور من» does not change: neither row kind nor their boxes (§15: «خارج از
      سانس» is the trainer's alone)
    - The day page keeps «آمدند، بدون سانس»: a page of one day has no "other day"
  - **API** (`AttendanceReading`, `/coaching/students/{id}/attendance`): each `OutsideVisit`
    gets its kind, `SessionDay` («خارج از سانس») or `OtherDay` («روز دیگر»), decided on the
    server from the student's sessions that date (any state, cancelled and leave included); a
    visit already shown on a session as «بعد از سانس آمد» is left out of the list, so the screen
    only draws it (15.7o's lesson: the server decides). `AttendanceTotals` gains the two counts
    (0 for the member, who gets no outside visits). Regenerate the types (`npm run gen:api`)
  - **Screens**:
    - `TrainerArea.tsx`: the second card; `StudentsPage.tsx` active only, without `StudentParts`'
      closed part; a new `InactiveStudentsPage` (lazy, like the other pages, 15.7c) with the
      same rows and search (`studentSearch.ts`)
    - `paths.ts`: `/students/inactive` and `/students/:memberId/profile` (a static segment
      outranks `:memberId` in React Router; add both to the Caddy and Vite fallbacks if they
      need it); a new `StudentProfilePage` from `useStudents` (no new endpoint), a student no
      longer in the list sends the trainer back to «شاگردان من»
    - `Person` gets a link for the name where it is a student (both lists, `DayPage.tsx`'s two
      uses), keeping the phone's own dialler link
    - `AttendanceMonth.tsx`: one list of sessions and visits by date and time; a visit row with
      the day, «ورود … خروج …» and its badge; the `outside-heading` section removed; the boxes
      three a row. A purple token `--other-day` (light and dark, as `--early` in 15.7m) and a
      Badge variant `otherDay`; «خارج از سانس» in a neutral badge
  - **Tests**: integration (the kinds: a day with a session, a cancelled day, a day with none, a
    «بعد از سانس آمد» visit not repeated, from the link's start only, the totals; the member's
    read unchanged); Vitest (the card shown, counted and hidden; the inactive page and its
    search; «شاگردان من» active only; the profile's lines and links, a missing student; the
    names as links; the month's three row kinds in order, the nine boxes for the trainer and
    seven for the member); e2e still green (the coaching spec opens «شاگردان من»)
  - **Shown to the developer**, who cannot open these pages (they are no trainer): made-up data,
    then screenshots of the home with both cards, the inactive page, a profile, and a month with
    every row kind, at 390 px and 1440 px, light and dark; Playwright over `npm run dev:site` with
    a mocked API, or a scratch database with a seeded trainer, students and visits (dropped after)
- [x] **Released 1405/08/29 (2026-11-20), 13:51, as `20261120-1351-072ea6d`** (previous
      `20261120-0157-6c8876c`), by day, the developer's call: 15.7p alone, `main` fast-forwarded to
      `072ea6d`. Left out on purpose (the developer, again): 6.5.39, the free plan, on its own branch
  - Before: the full run at night on `task/15.7p-student-profile` before its commit, `npm run e2e`
    23 green at 04:22; no commit since, and `main` had not moved (`6557e30`), so the released tree
    is the tested one. Nothing outside the site app changed for the panel (two colour tokens and
    two Badge variants added), so the README screenshots stand
  - Migrations: none. The removed `SessionPresence.CameAfter` was never stored (worked out on each
    read), so no row to carry
  - Server: `./backup.sh run` → `gym-20261120-135101.dump` (3,507,616 bytes, sha256
    `4c43ec92…a46cd3ce`) and `files-20261120-135101.tar.gz` (111 bytes, no upload yet), both
    copied to `D:\gymbackups`, the hashes matching. `release.sh` through a new ssh-agent
  - After: api healthy on the new tag, no `ERR`/`FTL` in the API's log since the start, disk 16%,
    3.0 GiB memory available; from outside, the panel's `/health` (`Healthy`), the panel, the app,
    its new `/students/inactive` and `/students/{id}/profile`, the public page, `/shop/`,
    `/contact/` and `sitemap.xml` answer 200
  - A rollback to `20261120-0157-6c8876c` is harmless: no migration, and the old version reads
    the same rows
- [x] **15.7q, «آمدند، بدون سانس» without the inactive students** (asked by the developer
      1405/09/05, 2026-11-26, before the free plan's release; built the same day on
      `task/15.7q-outside-active-only`, from `main` `00d5343`, so it goes out with 6.5.39).
      BUSINESS_RULES.md §15 *The student's profile and every visit in the month*: a student whose
      coaching period was over and not renewed that day is left out of the day page's «آمدند،
      بدون سانس»; each day read as it was (proposed by Claude, accepted), a student with no period
      yet stays, their «حضور» page unchanged
  - **Domain**: `TrainerLink.IsInactiveOn(day)` (a period ended before the day and none holds
    it; no period, or a day before the first, is active)
  - **Application**: `GetTrainerDayHandler` reads the trainer's links with their periods and
    drops the inactive ones from the outside list. No migration, no change to the API's shape
    (no `gen:api`), no change to the site's screens
  - **Tests**: domain (inside, last day, the day after, renewed after a gap and before the end,
    no period, before the first period); integration (an inactive student's visit not listed, a
    visit on the period's last day still listed once it is over, a link with no period listed)
- [x] **Released 1405/09/05 (2026-11-26), 03:14, as `20261126-0314-64cecdd`** (previous
      `20261120-1351-072ea6d`): 6.5.39, the free plan (held out of the last three releases), with
      the night's additions (its orange door and star, the legend's item, the one-line legend, the
      narrower name search), and 15.7q above; `task/15.7q-outside-active-only` fast-forwarded into
      `main` (`64cecdd`)
  - Before: backend 4019 green on this branch (no backend change after it); Vitest 1563 (the
    15.4d returnTo test flaked once under full-suite load and passed alone, as before), lint,
    format and `tsc -b` clean; `npm run e2e` 23 green on `6952871`, the last commit after it only
    comments and `freePlanNewUntil` (2026-12-04); README screenshots taken again
  - Migrations: `AddFreePlans` (two columns and `ck_subscriptions_free`); every row satisfies it as
    it arrives (`is_free` false, `free_reason` null: the constraint's second branch)
  - Server: looked first (TAG `20261120-1351-072ea6d`, api and postgres healthy, disk 16%, 2.8 GiB
    memory available); `./backup.sh run` → `gym-20261126-030926.dump` (4,083,831 bytes, sha256
    `bf92ba11…1279e1bd`) and `files-20261126-030926.tar.gz` (111 bytes, `8319b3e8…eddfc4d3`),
    both copied to `D:\gymbackups`, the hashes matching; `release.sh` through the developer's
    ssh-agent socket
  - After: api healthy on the new tag, no `ERR`/`FTL` in the API's log since the start; from
    outside, the panel's `/health` (`Healthy`), the panel, the app, the public page and `/shop/`
    answer 200; read-only: `20261118221946_AddFreePlans` in the history, `ck_subscriptions_free`
    there, 719 plans (0 free), 473 members
  - A rollback to `20261120-1351-072ea6d` is harmless: `is_free` has a default and `free_reason`
    may be empty, so the old version reads and writes the same rows

- [x] **15.7r, the trainer's app for coaching, and the member welcomed when they ask** (asked by
      the developer 1405/09/25, 2026-12-16; built the same day on `task/15.7r-coaching-requests`,
      from `main` `cd2645a`). BUSINESS_RULES.md §15 (*A trainer picks no trainer*, the trainer's
      phone, *The member is welcomed*, the renewal's welcome, the period's SMS with the app's
      address, *A trainer's app is for coaching*), §10 *SMS settings*, `docs/sms-texts.md`
  - **A trainer picks no trainer**: `CoachingAccess.PickingMemberAsync` refuses a person who is a
    trainer now (`Coaching.TrainerCannotPick`, in place of `CannotPickYourself`), for the list and
    the request; the site hides «انتخاب مربی» on the home and in «سانس‌های من», and `/trainers`
    goes home. A stopped trainer picks like any member
  - **The period's SMS** (`CoachingPeriodEnding`) ends «...درخواست تمدید بده:» with
    `https://app.pasargadgymplus.ir` on its own line (`SmsText.SiteAppAddress`); still 3 parts
  - **Two new SMS kinds to the member**, `CoachingWelcome` and `RenewalWelcome`, each its own
    switch («ثبت انتخاب مربی», «ثبت درخواست تمدید») under «اپ باشگاه», off at first, with a «جدید»
    badge until `coachingWelcomeNewUntil` (set to the release night plus 8 days when releasing):
    queued after the request's commit (`CoachingWelcomeSms`), sent by a Hangfire job
    (`CoachingWelcomeSmsJob`, `SendCoachingWelcomeHandler`) at once, or 10:00 after 22:00; only
    while the request waits, the trainer active and the member active; one per kind, member,
    trainer and day (two partial unique indexes); listed under the member's name in «پیامک‌ها»
  - **In the app**: «مربی من» shows the trainer's phone with a call button (`MyTrainerResponse`
    gains `PhoneNumber`), and the waiting request and renewal welcome the member and say what
    comes next
  - **A trainer's home is for coaching**: for a trainer who is also a member, only the trainer's
    cards and a card «اشتراک و سوابق من» (`/membership`, `MembershipPage`, `MemberCards`) with the
    member's area, without «مربی من»; a plain member's home unchanged. `LinkCard` shared by both
  - **Migration** `AddCoachingWelcomeSms`: two boolean columns on `sms_settings` (false), the
    notifications' kind, event and trainer check constraints widened to the two kinds, two
    indexes. Additive: every server row passes as it is
  - **Tests**: domain (texts and their parts, `Notification.ForCoachingWelcome`); integration
    (`CoachingWelcomeSmsTests`, the trainer refused, the phones, the settings and samples);
    Vitest (the trainer's home and «اشتراک و سوابق من», `/trainers` and «سانس‌های من» for a
    trainer, the phone and the welcomes in «مربی من», the two SMS cards)
  - **Full run** (1405/09/25): backend 4096 green, Vitest 1597, lint, format and `tsc -b` clean;
    screens walked at 390 px on a scratch database with the Fake SMS. `npm run e2e` before the
    release
  - **Review** (1405/09/26, 2026-12-17, with the batch): `RequestTrainer_CoachingWelcomeOn_...`
    failed at night (the API runs on the real clock, so after 22:00 the SMS is due at 10:00): it
    now checks only the kind and the request. Tests added in `CoachingWelcomeSmsTests` (trainer
    stopped, member deactivated, a row left pending by a stopped job, every try failing, the
    renewal welcome's index). A trainer who is also a student stays as it is (decided by the
    developer, rare). The period-end SMS now carries the app's address: test-send one through
    Kavenegar after the release, in case a link is held back
  - **A rollback** to an older version is harmless only while the four new SMS switches
    («ثبت انتخاب مربی», «ثبت درخواست تمدید», «برنامه‌چینی شاگرد», «شاگرد برتر ماه») have sent
    nothing: a notification's kind is stored as text, and the older version cannot read the new
    kinds. The new tables and columns it simply ignores
- [x] **15.7s, «شاگردان قبلی»** (the developer, 1405/09/25; plan approved and built the same day,
      2026-12-16, on `task/15.7s-past-students` from 15.6d's `195d5fc`). BUSINESS_RULES.md §15
      *Past students*. In «شاگردان غیرفعال» (a student whose period is over: they decide whether to
      renew), a button per student moves them to a new group «شاگردان قبلی», for those the trainer
      feels will not renew
  - **The plan's four questions, answered as Claude proposed** («تو شروع کن»): the link stays (only
    the trainer's sorting; «پایان مربی‌گری» still ends it); «بازگرداندن» takes one back to «شاگردان
    غیرفعال»; their «درخواست تمدید» reaches «درخواست‌ها» as before and any «تمدید» brings them
    straight to «شاگردان من» (picking the same trainer again is refused as ever, another trainer
    accepting ends the link); the member is told nothing
  - **Domain**: `TrainerLink.MovedToPastOn` (the gym's day), `MoveToPast(today)` only while open and
    inactive (`IsInactiveOn`, else `Coaching.StudentNotInactive`; a second move keeps the first
    day), `BringBack()`, and `Renew` clears it
  - **API**: `POST` / `DELETE /api/site/coaching/students/{memberId}/past` (`MoveStudentToPast`,
    `BringStudentBack`, under the coaching lock), both answering `StudentsResponse`;
    `StudentResponse.MovedToPastOn`. Audit label «انتقال به شاگردان قبلی»
  - **Migration** `AddPastStudents`: the nullable column `trainer_links.moved_to_past_on` and the
    check `ck_trainer_links_moved_to_past_on_not_before_started_on`. Additive: every server row
    stays null and passes
  - **Screens** (`web/src/site/coaching/`): `studentPartOf` gives each student active, inactive or
    past (a running period is active whatever the mark says); the home's card «شاگردان قبلی (n)»
    under «شاگردان غیرفعال», not shown while empty; `PastStudentsPage` (`/students/past`) on
    `StudentListPage`; «به قبلی‌ها» / «بازگرداندن» under the name (not beside «حضور» and «برنامه»,
    so the row keeps its room at 390 px), no question first, a refusal shown under the name; the
    profile's «شاگرد قبلی» badge and its «بازگشت» to the student's own list
  - **Tests**: domain `TrainerLinkTests` 10 new (25 in all); integration `PastStudentsTests` 13;
    Vitest `PastStudents.test.tsx` 8. Filtered runs green: domain Coaching 158, integration 187
    (Coaching, Audit, Persistence, Architecture with the error catalog), Vitest 87 (site
    coaching) and 305 (the new file, audit, lib); lint, format and `tsc -b` clean. Screens walked at 390 px, light and
    dark, over `dev:site` with a mocked API. The full run, review and the whole `npm run e2e` with
    the batch after 15.7t
  - **Review** (1405/09/26, 2026-12-17, with the batch): no bug. Tests added: integration
    `PastStudentsTests` +2 (another trainer's student, a member) and «تمدید» checked on the list;
    Vitest's «بازگرداندن» now follows the list as it changes
- [x] **15.7t, «برترهای ماه»** (the developer, 1405/09/25; plan approved and built the same day,
      2026-12-16, on `task/15.7t-top-students` from 15.7s's `7d92188`). BUSINESS_RULES.md §15 *The
      month's top students*. A filter shows the trainer their 3 best students of the month; each of
      the three is told in the app they were 1st, 2nd or 3rd, with the percentage of sessions they
      came to on time; the first also by SMS
  - **The plan, taken as Claude proposed it** («اره شروع کن»): the share on time (early and on time
    over early, on time, late, «خارج از سانس» and absent; leave, cancelled, «روز دیگر» and other
    trainers' sessions in neither), at least 8 sessions, ties by sessions on time then fewer
    absences, then a shared place; the trainer's students at the month's end; the students told only
    of a month over, on its next month's first night; the trainer sees this month «تا امروز» and any
    month before; the card on the member's home until «دیدم», 30 days at most, no SMS. *While
    building:* no place with no session on time; a missed night made up within the first 7 days
  - **The first place's SMS, asked after the build** («به نفر اول فقط پیام بدیم», then «بریم» to
    Claude's proposal): kind `TopStudent`, «{نام کوچک} عزیز، تبریک! در {ماه} نفر اول شاگردان مربی
    {مربی} شدی؛ ۹۶٪ سانس‌ها رو به‌موقع اومدی.» + «باشگاه پاسارگاد», two parts; ties both get it;
    10:00 the morning of the announcement; its own switch «شاگرد برتر ماه» under «اپ باشگاه»,
    starting off, with a «جدید» badge; one per student, trainer and month (unique index); only an
    active member; «دیدم» does not stop it. `SmsText.ForTopStudent`, `Notification.ForTopStudent`
    (the month's first day in `report_date`), `JalaliCalendar.MonthName`, `SmsSettings.TopStudentEnabled`;
    `TopStudentSms` (queued by the run after its commit) and `SendTopStudentSmsHandler`, Hangfire's
    `TopStudentSmsJob`; the panel's card in «تنظیمات پیامک» (`topStudentNewUntil`, set at release)
  - **Domain**: `JalaliMonth` (Common: first and last day, previous, next, compare);
    `TopStudents` (`Count`, `Rank`, `Percent`, `MonthToAnnounce`, `MinSessions` 8,
    `AnnounceWithinDays` 7); entities `MonthlyTopStudent` (place, counts, `AnnouncedOn`, `SeenAt`)
    and `TopStudentsRun` (one per month); `Coaching.TopStudentsMonthInvalid`
  - **Application**: `TopStudentsReading` (the student's «حضور» marks for the trainer's sessions of
    the month, shared by the run and the page); `GetTopStudents` (kept rows for a month told, worked
    out otherwise); `AnnounceTopStudents`, a Hangfire job every night at 00:30 (`coaching-top-students`),
    under the coaching lock; `GetMyTopPlaces` / `SeeMyTopPlaces`
  - **API**: `GET /api/site/coaching/top-students?year&month` (trainer),
    `GET /api/site/coaching/my-top-places` and `POST .../my-top-places/seen` (member)
  - **Migration** `AddTopStudents`: the tables `monthly_top_students` (unique trainer, month and
    student; checks on month, place 1–3 and the counts) and `top_students_runs` (unique month);
    `sms_settings.top_student_enabled` (false); the notifications' kind checks widened to
    `TopStudent` and the index `ix_notifications_one_top_student_per_member_trainer_month`.
    Additive: no server row is touched
  - **Screens** (`web/src/site/coaching/`): «برترهای ماه» beside the search box of «شاگردان من»
    (`TopStudentsPanel`, the attendance's `MonthNavigator`); the member's `MyTopPlaceCard` under
    «خبر مربی»; `topPlaces.ts` for the labels and the card's sentence. No «جدید» badge (site)
  - **Tests**: domain `JalaliMonthTests` 12, `TopStudentsTests` 18, `MonthlyTopStudentTests` 6,
    and for the SMS `SmsTextTests` +4, `NotificationTests` +2, `JalaliCalendarTests` +5; integration
    `TopStudentsTests` 20, `TopStudentSmsTests` 12, `SmsSettingsEndpointTests` +3, `SmsSamplesTests`;
    Vitest `TopStudents.test.tsx` 10, `SmsSettingsPage.test.tsx` +1. Filtered runs green: domain 1643,
    integration 955 (Notifications, Coaching, Bookings, Audit, Persistence, Architecture) and 468
    before the SMS (with SiteAuth, Security), Vitest 291 (sms, audit, site coaching and home) and 608
    (site, audit, lib); lint, format and `tsc -b` clean. Screens walked at 390 px, light and dark, over `dev:site` with a mocked API.
    The full run, review and the whole `npm run e2e` with the batch, next
  - **Review** (1405/09/26, 2026-12-17, with the batch): a member the desk deactivated is no longer
    ranked (decided by the developer; `TopStudentsReading`, integration +1). The rest the review
    raised (the filter button, an SMS lost if its job is lost) left as it is by the developer: not
    serious
  - **The batch's full run after the review** (15.7r, 15.6d, 15.7s, 15.7t, 2026-12-17): backend
    4307 and Vitest 1634 green, lint, format and build clean, no warning; `npm run e2e` 24 green;
    README screenshots taken again. Committed, not merged: released on another night (the «جدید»
    dates, now 2026-12-25, set again to that night plus 8 days)
- [x] **Released 1405/09/27 (2026-12-18), 00:12, as `20261218-0012-3d4df8e`** (previous
      `20261214-0412-46ef00c`), late at night: 15.7r, 15.6d, 15.7s and 15.7t, merged into `main`
      with `--no-ff` as `b095529`. 15.6g (a pick holds its places) is built after this release
  - Before: on `a861f75` backend 4307 and Vitest 1634 green, lint, format and build clean;
    `npm run e2e` 24 green; README screenshots taken again (`a861f75`). On `main` the merged tree is
    the same as the tested one, plus the three «جدید» dates (`coachingWelcomeNewUntil`,
    `scheduleRequestNewUntil`, `topStudentNewUntil`) set to 2026-12-26 (`3d4df8e`: shown until
    1405/10/04); the SMS pages' Vitest (157) and format green on it
  - Migrations: `AddCoachingWelcomeSms`, `AddScheduleRequests`, `AddPastStudents`,
    `AddTopStudents`: new tables and columns only; the four new `sms_settings` switches start off;
    `ck_notifications_event_matches_kind`, `ck_notifications_kind` and the trainer check are the old
    clauses plus the new kinds, so every old row passes; `self_pick_per_week` and
    `moved_to_past_on` are empty on the old links
  - Server: `./backup.sh run` → `gym-20261218-001027.dump` (6,680,978 bytes) and
    `files-20261218-001027.tar.gz` (112 bytes, no uploaded file yet), the dump copied to
    `D:\gymbackups` with its size matching; `release.sh` typed by the developer in their own Git
    Bash, with an `ssh-agent` started in that window
  - After: from outside, the panel's `/health` (`Healthy`), the panel, the app, the public page,
    `/shop/` and `/api/site/shop/showcase` answer 200
  - A rollback to `20261214-0412-46ef00c` is harmless only while none of the four new SMS kinds
    (`CoachingWelcome`, `RenewalWelcome`, `ScheduleRequest`, `TopStudent`) has been stored: the old
    version reads a notification's kind as text and knows none of them. It never reads the new
    tables and columns
  - Afterwards (the developer): one period-end SMS test-sent through Kavenegar, now that it carries
    `app.pasargadgymplus.ir`
- [x] **15.7u, «بدون سانس» in «شاگردان من»** (asked by the developer and built 1405/10/06,
      2026-12-27, on `task/15.7u-no-program` from `main` `59178824`; not released). BUSINESS_RULES.md
      §15 *The coaching period*: the active students with no «برنامهٔ ثابت» are marked in the
      trainer's list
  - **API**: `scheduleEndsOn` on each student of `GET /api/site/coaching/students`, the last date of
    the link's latest program or null. No migration
  - **Screen**: the badge in `StudentList.tsx`, compared with today there, as the period's mark is;
    «پایان برنامه» reads the list again. Red, and in place of «دوره را مشخص کنید», which left the
    list (the developer, the same day; the home still names those students). No «جدید» badge (site)
  - **Tests**: integration `BookingTests` +3, Vitest `NoSessions.test.tsx` 6. The full run green:
    backend 4630, Vitest 1721; lint, format and `tsc -b` clean. Screen walked at 390 px, light and
    dark, over `dev:site` with a mocked API. `npm run e2e` comes before the release that takes it

### Release 3 — The monthly assessment (priority 2)

#### 15.8 File storage
- [ ] Photos and PDFs on a Docker volume, metadata in Postgres, downloads only through a checked
      endpoint; photos re-encoded and stripped of EXIF (an image library, asked for first)
- [ ] `backup.sh`, `pull-backup.ps1` and the restore take the files; the restore drill covers them;
      disk space on the server watched

#### 15.9 Assessment and the analysis (ارزیابی و آنالیز)
- [ ] Asked first: the list of numbers (§15), the other parts (circumferences, tests, goals);
      the numbers are typed (Anea's Excel export not bought, 1405/08/03)
- [ ] The analysis PDF and its numbers, the comparison with the month before, charts, the reminder
      when a month has passed; the member sees theirs

#### 15.10 Progress photos (عکس‌های پیشرفت)
- [ ] Front, side, back taken with the phone's camera; side-by-side comparison by date
- [ ] §15's rules: only the member and the current trainer, a later trainer with permission,
      deletion on the member's request (really removed)
- [ ] **Release 3**

### Release 4 — Programs, offline

#### 15.11 Programs (برنامه تمرینی و غذایی)
- [ ] Asked first: what a workout program holds (days, exercises, sets, reps, rest, notes, a
      picture or video per exercise?) and what a diet program holds; what "marking done" means
- [ ] The trainer's exercises and templates; a program per student, made from a template and
      changed; earlier programs kept; the member sees theirs and today's part on the home page
- [ ] Offline: the program last opened stays usable without internet, and marks made offline are
      sent with the time they were made once the phone is online
- [ ] **Release 4**

### Release 5 — Nutrition (priority 3)

#### 15.12 The daily check-in (گزارش غذایی)
- [ ] Asked first: §15's open fields, and a field for medical conditions on the member's file
- [ ] The member's short daily check-in and the trainer's weekly summary; reminders, if any, by SMS
- [ ] **Release 5**

Later, not in this phase: buying a plan on the site (online payment; **Phase 17** since
1405/10/03); push notifications (on
Android they pass through Google's servers, unreliable from Iran); help from an AI model to draft
programs (trainer-feature discussion, 1405/07/17).

---

## Phase 16 — The online shop and site users (فروشگاه آنلاین و کاربران سایت)
Asked by the developer on 1405/08/19 (2026-11-10): an online shop on the gym's site for buyers
anywhere in Iran, run by a shop admin with a panel of their own, separate from the gym's money and
the counter's stock; and a «کاربران سایت» page for people who signed up on the site and never came.
The decision is ADR 0011 (proposed) and the rules are BUSINESS_RULES.md §16, where each line says
whether it is decided, proposed or open, as in Phase 15.

How it is built:
- On its own branch per task, plan first, one task per session, as Phase 15. Every task ends with
  green tests, a `code-reviewer` pass and a short LEARNING.md entry.
- The production server holds real data: every migration only adds, and no existing member, plan,
  visit or payment changes. Releases late at night with `./backup.sh run` first.
- **The eNamad is not left for the end** (the developer, 1405/08/20): it may take time, so it runs
  beside the work. The eNamad is given only to a site whose shop is up, with products, prices,
  details and photos, and Zarinpal gives no gateway without it. So the order is the showcase first,
  the application next, and the rest while it is reviewed:
  1. **For the application**: 16.2 (the shop admin), 16.3 (products and photos), 16.4 (the
     showcase), 16.9 (the eNamad pages, brought forward from the end)
  2. **The showcase release** (in 16.9): the shop admin enters real products, the site shows
     them on the server with buying closed, and the Owner applies for the eNamad
  3. **While the eNamad is reviewed**: 16.5 (cart and order), 16.6 (payment against Zarinpal's
     test environment), 16.7 (handling and delivery), 16.8 (messages)
  4. **The shop opens** (16.10): the eNamad arrives, the real merchant account is plugged in
- The task numbers stay as they were; the sections below are in the order above.
- *Open:* how the phase is released (16.1 alone first, Claude proposes, since it is useful on its
  own; then the showcase release; then the shop once payment works).

### 16.0 The decision (docs only)
- [x] ADR 0011, BUSINESS_RULES.md §16 and this phase written, branch `task/16-shop-plan`
      (1405/08/19)
- [x] The developer read them and confirmed; ADR 0011 accepted (1405/08/19)
- [x] CLAUDE.md's "The panel, for 1 Owner and a few Staff" and §1's roles changed: the panel also
      has shop admins, who see only the shop

### 16.1 Site users and the phone search (کاربران سایت، جست‌وجو با ۴ رقم آخر)
Built 1405/08/19 on branch `task/16.1-site-users`, not released.
- [x] Asked first: §16's proposed lines under *Site users*. The developer chose, 1405/08/19: the
      Owner and Staff see the page; its search takes a name, the last 4 digits or a whole number;
      «ثبت به‌عنوان عضو» keeps what they entered on the site; a cancelled plan or visit never turns
      a member back into a site user
- [x] A site user: signed up on the site, never a plan, a visit or a cafe order (§16; the cafe
      decided by the developer after the review). Only the origin is
      stored (`members.registered_at_desk`); "never a plan, a visit or a cafe order" is worked out when asked
      (`SiteUserRule`), so no sale or check-in has to change a flag. Left out of the member list
      (with every filter), the check-in box and the cafe (all `ListMembersHandler`) and the
      broadcast groups; the dashboard, the reports, the birthday SMS and the desk panel read plans
      and visits, which a site user has none of. The first plan or visit makes them a member with
      nothing copied
- [x] The migration carries the server's rows forward: every member starts as registered at the
      desk, then those made by the site's sign-up (no staff user, a site account) are marked; a
      test runs its SQL on rows of each kind. *Before the release:* count them on the server with a
      read-only query, and how many of them have a cafe order
- [x] The «کاربران سایت» page (`GET /api/site-users`, in «پذیرش» after «اعضا»): read-only, name,
      phone, birth date and sign-up time, its own search, newest first and paged
- [x] The new-member form (the page and the member list's «ثبت این شخص»): a whole phone that
      belongs to a site user shows «این شماره در سایت ثبت‌نام کرده است» with their name and birth
      date, and «ثبت به‌عنوان عضو» (`POST /api/site-users/{id}/register`) brings them in and opens
      their profile; saving the form with that number anyway is `Members.PhoneBelongsToSiteUser`
- [x] **Phone search by the last 4 digits only**: exactly 4 digits match the end of the number as
      typed, a whole number finds exactly that member, anything else nothing (`MemberSearch`,
      shared by the member list, the check-in box and «کاربران سایت»). §2's line replaced by §16's
- [x] Tests: integration (`SiteUserTests`: missing from the list with any search or filter and from
      the broadcast, on its page, its search's cases including «0567», the form's look and
      «ثبت به‌عنوان عضو», a member by a plan, by a cardio-only visit and for good after a
      cancellation, the migration's SQL; `MemberQueryTests`' phone cases rewritten); frontend
      (the page, the form's notice); the screens walked with Playwright on a throwaway stack

### 16.2 The shop admin and their panel (مدیر فروشگاه)
Built 1405/08/20 on branch `task/16.2-shop-admin`, not released.
- [x] Asked first. The developer chose, 1405/08/20: the Owner **sees** the shop's pages but does
      not change them; any number of shop admins; the contact ways belong to the shop (one set);
      eight ways: mobile, landline, WhatsApp, Telegram, Rubika, Eitaa, Bale, Instagram
- [x] The `Shop` role and three policies that name their roles: `ShopAdmin` (Shop: every change),
      `ShopOrOwner` (reading the shop) and `OwnerStaffOrShop` («me» only, so the panel can choose
      the shop admin's menu). The fallback policy now names Owner and Staff, so an endpoint that
      ever forgot its policy still refuses a shop admin
- [x] «کارمندان»: the new-account form has «نقش» (کارمند پذیرش / مدیر فروشگاه, `StaffRole` in
      `CreateStaffCommand`, a staff member when left out); the list marks «مدیر فروشگاه»;
      deactivate, reset and unlock work for both. The `Shop` role is created with the first such
      account, so the server needs no step
- [x] The contact ways: `shop_settings`, one row seeded by the migration (a check constraint keeps
      a second out, each way's shape checked by the database too), `GET /api/shop/contacts`
      (`ShopOrOwner`) and `PUT /api/shop/contacts` (`ShopAdmin`, `version` + `xmin`); the
      migration only adds a table
- [x] The panel: a shop admin's menu holds «فروشگاه آنلاین» › «راه‌های تماس» and the account's
      items; every gym page sends them to the shop (`GymArea`, read from the access token's roles
      first, so no gym screen flashes); the Owner's menu gains the same item, a read-only list.
      The shop's home is the contact ways until 16.3 brings the products
- [x] Tests: integration (`ShopAdminTests`: every gym endpoint refuses a shop-admin token, «me»,
      the account made with each role, deactivation, Staff refused, the Owner reads but cannot
      save, the save cleaned, each field's refusal, a stale version, the database's checks and
      single row; `AuthorizationPolicyTests`' new cases); domain (`ShopSettingsTests`); frontend
      (the page for each role, the redirect and menu, the staff form's role)
- [x] **One role per account** (the developer, 1405/08/21, asked during 16.2): migration
      `OneRolePerUser`, a unique index `ux_user_roles_user_id`; test in `ShopAdminTests`.
      *Before the release:* a read-only query on the server shows no account with two roles

### 16.3 Categories, products and photos (دسته‌بندی، کالا و گالری)
Wanted in the release of the night of 1405/08/21 with the rest of `main` (the developer), if ready.
- [x] Asked first (1405/08/21, §16 *Products*): SkiaSharp re-encodes the photos (ImageSharp first, dropped: 3.2 needs a license key); a variant is a
      plain label with its own price and stock; categories one level; a product's name,
      description, up to 8 photos (the first the main one), shown or hidden. Every new screen right
      on a phone as well as the computer, like the public site (the developer)
- [x] **16.3a, the backend** (built 1405/08/21 on `task/16.3-shop-products`, from 16.2's branch with
      `main` merged in): `ShopCategory`, `ShopProduct` (the aggregate) with `ShopVariant` and
      `ShopPhoto`; migration `AddShopCatalog` (four tables; checks on price, stock and positions;
      three **deferred** unique constraints written by hand, positions and labels per product, so a
      reorder or a label swap passes in one save; `AppDbContext` turns a unique violation at the
      commit into `UniqueConstraintException`); `/api/shop/categories`, `/api/shop/products`,
      `/products/{id}/photos` (multipart, one file, 10 MB), `/photos/order`, and the public
      `/api/shop/photos/{id}/{large|small}` (cached a year). `IFileStore` (`DiskFileStore`,
      `Files:Root`) and `IImageProcessor` (`SkiaImageProcessor`: JPEG, PNG, WebP only; 50 MP at
      most; turned upright from EXIF, then EXIF gone; WebP 1600 and 480 px). Files written before
      the row, removed after it. The `files` volume in `docker-compose.prod.yml`, its folder made in
      the image for the API's user; `backup.sh` archives it with every dump (`files-*.tar.gz`, 14
      kept) and `restore-files`; `pull-backup.ps1` pulls both (7 archives kept); DEPLOYMENT.md.
      Tests: `ShopProductTests`, `ShopCategoryTests` (domain), `ShopCatalogTests` (integration: each
      role, a sideways phone JPEG stored upright without its EXIF, a big PNG shrunk, a non-photo, a
      ninth photo, the public photo, removing and reordering, the database's checks)
- [x] **16.3b, the screens** (built 1405/08/21): «کالاها» (the shop's home now: cards with the main
      photo whole, price or range, stock, «پنهان»; category chips), the product's page (photos first:
      add from camera or gallery, several at once, «اصلی» / «جلوتر» / «حذف»; then the details and
      the variants in one form, each variant a small box with `MoneyField`), «دسته‌بندی‌ها»; the
      Owner reads all three. Walked with Playwright on a throwaway stack at 390 px and 1440 px, no
      sideways scroll; fixed after seeing it: the `·` separator looked like a Persian zero (now
      «،»), the photo buttons in one row of three, three cards a row at most. Vitest
      `ShopCatalog.test.tsx`; e2e `shopAdmin.spec.ts` adds a category, a product and a photo through
      the production images (the files volume's permissions)
- [x] `npm run e2e` 20 green (1405/08/21), after three fixes to the tests themselves, none to the
      app: the login limit (10 a minute) raised for the e2e stack only (`compose.e2e.yml`; 16.2's
      spec signs in four times and the suite went past it); `siteBookings` closed the trainer's
      phone before 15.7i's leave steps used it; six specs read the sign-in code from the database
      before the code screen showed, so a slow request gave an old code. On the server the `files`
      volume is created by the release itself; the new `backup.sh` arrives with it
- [x] **The «جدید» badge** (built 1405/08/22, before the release of 16.1 to 16.3, on
      `task/new-badge`; asked by the developer 1405/08/21): `components/NewBadge.tsx` shows «جدید»
      until a given day, the first day it is gone, compared with the gym's today, so it vanishes by
      itself a week after the release with no click. A menu item takes `newUntil` (`navigation.ts`);
      «کاربران سایت», «کالاها», «دسته‌بندی‌ها» and «راه‌های تماس» carry it until 1405/08/30
      (`2026-11-21`). Hidden from screen readers, so the links keep their names. Panel only; the
      site app has none yet. Walked at 390 px and 1440 px with a mocked API
- [x] **The coaching and shop release, released 1405/08/22 (2026-11-13), 02:45, as `20261113-0245-523f053`** (previous
      `20261105-0239-0ed5c54`): the coaching work after Release 2 (15.4d, 15.7c, d, e, f, g, h, i,
      j and «شاگردان من» on a page of its own), 16.0 to 16.3 (site users, the shop admin and their
      panel, categories, products and photos) and the «جدید» badge. The monthly assessment
      (15.8/15.9) is not built and stays off the server
  - Before: on `main` (`523f053`), `dotnet build` 0 warnings, `dotnet test` 3747 green (1411
    domain, 2336 integration), 1484 Vitest, lint, `format:check`; `npm run e2e` 20 green after one
    test fix (`34e0fb7`: «بازگشت» from a student's schedule now leads to «شاگردان من»);
    `npm run screenshots` committed (`523f053`)
  - Server before (read-only): api and postgres healthy, disk 13%, 2.9 GiB memory available; no
    account with two roles (so `OneRolePerUser`'s unique index could be built); 6 site users by
    16.1's rule. Eight migrations (`AddCoachingNews` to `AddShopCatalog`). `./backup.sh run` →
    `gym-20261113-024500.dump` (2,798,585 bytes, sha256 `a37e9039…16095699`), copied to
    `D:\gymbackups`, the hashes matching
  - After: the new tag running, api healthy, no error in the API's log; 73 migrations applied (the
    repository's 73); the same 6 site users by the stored `registered_at_desk`; the new `files`
    volume created and writable by the API; from outside, the panel's `/health`, the app and the
    public page answer 200. Rows: 403 members, 535 subscriptions, 1099 payments, 3230 attendances
  - A rollback to `20261105-0239-0ed5c54` is **not** harmless: `members.registered_at_desk` is
    NOT NULL without a default, so the old version could not add a member. Before a rollback:
    `ALTER TABLE members ALTER COLUMN registered_at_desk SET DEFAULT true;` (the other migrations
    only add tables, nullable columns and indexes, which the old version ignores)
  - The gym PC's backup kit (`D:\gym-backup-kit`) still holds the old `pull-backup.ps1`, which
    does not pull the files archives: refresh it on the next visit
- [x] **The showcase release, released 1405/08/28 (2026-11-19), 13:07, as
      `20261119-1307-cd3178e`** (previous `20261113-0245-523f053`), by day at the developer's
      choice: 16.4 (the showcase on the main domain, its section first on the public page), 16.9's
      five pages (about, contact, terms, returns, privacy, every foot listing them, the «خرید آنلاین
      به‌زودی» line), 15.7k (editing the coaching period, asking before «تمدید») and the payables
      alert as an icon on a phone. Left out on purpose (developer): 6.5.39, the free plan for a
      guest, on its own branch. The monthly assessment (15.8/15.9) stays off the server
  - Before: on `main` (`cd3178e`), `dotnet build` 0 warnings, `dotnet test` 3798 green after one
    test fix (`cd3178e`: the showcase test searched the whole answer for the stock's digits and
    failed when an id's hex held them), 1502 Vitest, lint, `format:check`, `npm run build`;
    `npm run e2e` 23 green; `npm run screenshots` committed (`b3baddf`)
  - Server before (read-only): api and postgres healthy, disk 15%, 2.8 GiB memory available. No
    migration in this release. `./backup.sh run` → `gym-20261119-130441.dump` (3,412,332 bytes,
    sha256 `fe3fe9b3…327afb`) and `files-20261119-130441.tar.gz` (111 bytes: no photo yet), both
    copied to `D:\gymbackups`, the hashes matching
  - The copy stalled once (the connection reset at 255 KB); the archive was sent again by hand
    with `scp` (hashes matching), then the bundle and scripts, then `./server.sh release`
  - After: the new tag running, api healthy, no `ERR`/`FTL` in the API's log; from outside, the
    panel's `/health`, the panel, the app, the public page, `/shop/`, the five pages and
    `sitemap.xml` answer 200, `/contact` and `/shop` redirect to their folders, the app's `/shop/`
    to the main domain, and the main domain's other API paths (`/api/auth/login`,
    `/api/site/auth/me`, an encoded `%2F`) answer 404; every page walked at 390 px with no
    horizontal scroll and no script error. Rows: 432 members, 605 subscriptions, 1283 payments,
    4080 attendances, 0 shop products
  - A rollback to `20261113-0245-523f053` is harmless: no migration
  - Next: the shop admin enters the real products, then the gym manager applies for the eNamad

### 16.4 The shop on the site (ویترین)
Built 1405/08/24 (2026-11-15) on branch `task/16.4-shop-showcase` (from `main`), not released.
- [x] Asked first (1405/08/24). The developer: **on the main domain**, "exactly where the shop is
      now" (the public page's «فروشگاه» section), not in the site app as ADR 0011 first proposed;
      and the section **above «امکانات»**. Claude's reason for the main domain, found the same
      day: Zarinpal's guide (Shaparak's rule) wants a payment's first page and its return on the
      domain the gateway is registered for, and nothing found says a sub-domain counts; the app's
      host is also closed to search engines. The rest accepted as proposed: a product out of stock
      is shown with «ناموجود» and the number in stock is never sent; the contact ways at the foot
      of the shop's page and of each product's; the section shows the newest six and «همهٔ
      کالاها», with the old shelves when the API does not answer (§16 *The showcase*)
- [x] **The backend**: `GET /api/site/shop/showcase` (the shown products newest first, the
      categories that hold one, the contact ways), `GET /api/site/shop/products/{id}` (a hidden
      one is a 404, as an unknown one) and `GET /api/site/shop/photos/{id}/{size}` (the photos of
      16.3 at an address the public host reaches). Anonymous and read-only, in
      `SiteShopEndpoints`, with a rate limit of their own (`site-shop`, 600 a minute per address,
      `RateLimiting:SiteShop`). Responses of their own (`ShowcaseResponses.cs`): no stock number,
      no version, no "hidden". No table and no migration
- [x] **The shop's pages** on `pasargadgymplus.ir/shop/`: the showcase (cards two a row on a
      phone, four on a computer; category chips that are links) and a product's page (the photos
      whole, the variants as small boxes with price and موجود / ناموجود, the description, the
      contact ways). A second page of the site build (`web/site/shop/index.html`,
      `web/src/site/shop/`), with no session and no token, wearing the public page's dark stone
      (`shop.css` overrides the colour tokens only)
- [x] **The public page**: «فروشگاه» moved above «امکانات» and numbered ۰۲, then (1405/08/27) first of all, right after
      the opening, numbered ۰۱, and kept on the page (the developer); `site.js` puts the
      newest six products in place of the six shelves and shows «همهٔ کالاها»; without an answer
      the shelves stay. The menu follows the page's order; `sitemap.xml` names `/shop/`
- [x] **Caddy**: the public host proxies `/api/site/shop/*` only (under the app's host name, since
      the API's `AllowedHosts` holds two hosts), answers the rest of `/api` with 404, serves
      `/assets/*` and every address under `/shop/` from the site build, and the app's host sends
      `/shop` to the public one. `docker-compose.prod.yml` unchanged: no new setting on the server
- [x] Tests: integration (`ShopShowcaseTests`: newest first without signing in, hidden and
      unknown products, a category with nothing shown, out of stock, no stock number or version in
      the JSON, the contact ways, the photo, a staff token changes nothing, the rate limit for
      photos too; `PublicHostShopTests`: the Caddyfile proxies the shop's path only, the page
      fallback, the app host's redirect, the shop is not closed to search engines); Vitest
      (`Showcase.test.tsx`, 11); e2e `shopAdmin.spec.ts` gains the showcase on the public host
      through the production images (the section, `/shop/`, a chip, a product's page and its
      photo from the files volume, a product's address opened afresh, the API paths that are not
      there, no sideways scroll at 390 px)
- [x] **After the `code-reviewer`** (1405/08/24): (1) a path with an encoded slash
      (`/api/site/shop/a%2fb%2fc/../../../auth/login`) passed Caddy's shop rule and reached the
      staff login on the API, on every host (already so on `main` between the panel's and the
      app's hosts): `EncodedSlashMiddleware` refuses `%2F` and `%5C` in the path with 400
      `General.InvalidPath`; (2) a product address cut short asked the API and showed «برای ادامه
      وارد شوید»: not an id is «این کالا پیدا نشد» without a request; (3) a hidden product's photos
      were still served on the main domain: the site's photo address serves shown products only
      (`GetShowcasePhotoHandler`), the panel's still serves all; the photo has its own response
      record; the photo buttons' labels in Persian digits. Tests: `EncodedSlashMiddlewareTests`,
      two in `ShopShowcaseTests` (a hidden product's photo, any token answers as none), a Vitest
      case, and in the e2e raw requests through Caddy, the photo's year-long caching on the public
      host, and the public page keeping its shelves when the API does not answer
- [x] *Settled by the developer (1405/08/27):* the section stays on the public page, first of all,
      and leads to the shop's own page
- [ ] *For the release:* nothing to check on the server first (no migration, no new setting); the
      shop admin's real products appear on the public page as soon as it is out, so the showcase
      release of 16.9 decides when

### 16.9 The eNamad pages and the showcase release (صفحه‌های اینماد و انتشار ویترین)
Brought forward from the end (the developer, 1405/08/20), so the eNamad is applied for early.
- [ ] Outside the code, for the Owner, from now on (the eNamad's terms as found 1405/08/20 on
      Zarinpal's blog and others, to be checked on the eNamad's own site): the applicant owns the
      domain (`pasargadgymplus.ir`'s holder at IRNIC is the same person, and the code comes to the
      domain's registered email); a phone and an address in that person's name; their identity
      papers; a Sheba in the same name for the gateway. (Selling food supplements: the Owner looked
      into it, 1405/08/20, "they can be sold, there is no problem", §16 *Products*)
      The applicant is the gym's manager (مدیر مجموعه), who already holds the domain (the
      developer, 1405/08/28, §16). The account on enamad.ir (through «دولت من») and the identity
      steps can start before the release; the domain is entered once the real products are in
- [x] About us, contact, terms and returns on the site, with the Owner's texts. The returns page
      follows the E-Commerce Law (article 37: at least 7 working days to withdraw, return postage on
      the buyer; exceptions checked), §16
  - [x] **Contact** (`/contact/`), started 1405/08/27 (2026-11-18) on branch
        `task/16.9-enamad-pages` (from 16.4's branch, to be released with it): the applicant's
        address, postal code, landline, mobile and email (§16 *Pages the eNamad needs*); the new
        address on the public page too; the foot of every page of the main domain
  - [x] **Privacy** (`/privacy/`), added by the developer 1405/08/27; Claude's text, the Owner
        approves it. Both pages built 1405/08/27 (static files in `web/public-site`, the foot
        on the public page and the shop, `sitemap.xml`, the fingerprints in `web/Dockerfile`, a
        Vitest case and an e2e through the production images); the Owner approved the privacy
        text the same day
  - [x] **About us** (`/about/`), **terms** (`/terms/`), **returns** (`/returns/`), built
        1405/08/27 from the rules decided that day (§16: returns, delivery, the courier in
        Kermanshah); Claude's drafts, approved by the Owner 1405/08/28. Every foot lists all five
        pages
- [x] Asked first: how the showcase says buying is not open yet. Settled 1405/08/27: one line
      under the shop's title and on each product's page (§16), built. Whether that is enough for the
      eNamad's review is seen when the Owner applies
- [ ] **The showcase release**: 16.2 to 16.4 and these pages on the server, the shop admin's real
      products in, buying closed; then the Owner applies for the eNamad

### 16.5 Cart, address and order (سبد خرید و سفارش)
- [ ] Asked first: what an address holds. (Settled 1405/08/27: the courier stays; an address in
      Kermanshah goes by courier, any other by Tipax, chosen by the address's city, the buyer paying
      either at the door, §16)
- [ ] A signed-in customer's cart (product variants), delivery address, and the order, unpaid until
      16.6; the Tipax fee is paid by the buyer on delivery (پس‌کرایه, decided 1405/08/19), and the
      checkout says so before payment

### 16.6 Online payment (پرداخت آنلاین)
- [ ] Asked first: when stock is taken, two payments for the last item
- The core below is built in 17.2 for the plans (ADR 0012); this task puts the shop's orders on it
- [ ] `IPaymentGateway` in Application, **Zarinpal** (decided 1405/08/19) in Infrastructure against
      its test environment;
      the server verifies every payment; each attempt its own row, the gateway's reference unique;
      verifying twice records once; payments the gateway took but the system never confirmed are
      found and settled
- [ ] The real merchant account once the eNamad is there (server settings, proposed and confirmed
      first)

### 16.7 Handling and delivery (رسیدگی و ارسال)
- [ ] Asked first: the order's steps, which steps send an SMS, how a refund goes back (§16 proposes
      Zarinpal's refund, else a bank transfer with its tracking number)
- [ ] The shop admin's orders: new, being prepared, sent (with the Tipax tracking code), delivered,
      cancelled; «my orders» for the customer; SMS through Kavenegar with texts in `SmsText`;
      a return is refunded after the goods reach the shop, as an entry with its reason, never a
      deletion (§16: Iran's law and common practice, documented)
- [ ] Asked first as well: who sees the online sales in the panel and what it shows (§16)
- [ ] **The online sales in the panel** (the developer, 1405/08/19): a read-only page of their own;
      no figure of the dashboard, the reports, the till or net profit changes (a test proves the
      dashboard's numbers are the same with and without shop orders)

### 16.8 Messages with customers (پیام با مشتری)
- [ ] Asked first: an SMS for a new message or not
- [ ] Messages under an order, on the customer's side and the shop admin's; the admin's contact ways
      shown to the customer

### 16.10 The shop opens (باز شدن فروشگاه)
- [ ] The eNamad arrived; the real merchant account (16.6's last line) plugged in
- [ ] **The shop comes back to the site**, hidden since 17.1 (1405/10/03): `git revert` of the commit
      `feat(site): hide the shop until there is one (17.1)` brings back the section, the links,
      `/shop/`, its API path, its tests and the goods' part of the terms, returns, about and privacy
      pages. Expect conflicts where later work touched the same lines (the Caddyfile, those four
      pages): keep both the plans and the shop. This file is not in that commit, so the ticks stay.
      Supplements are settled first (§17 *What the eNamad sees*)
- [ ] A product's page does not try again after a dropped request (`retry: false` in
      `useShowcaseProduct`, `web/src/site/shop/api.ts`), found 1405/10/04 with the same fault of the
      trainer's page (14.1). Harms nobody while the shop is hidden. Fix: no retry only for a 4xx, as
      `useTrainerCard` does since then, with its two tests
- [ ] **The shop opens**: a test purchase on the server, then buying is opened and the public page
      links the shop

---

## Phase 17 — Buying a plan online (خرید آنلاین پلن)
Asked by the developer on 1405/10/03 (2026-12-24): a member chooses their own plan and buys it
online, from the site and above all from the app. The decision is ADR 0012 (accepted) and the rules
are BUSINESS_RULES.md §17, where each line says whether it is decided, proposed or open.

How it is built:
- On its own branch per task from `main`, plan first, one task per session. Every task ends with
  green tests, a `code-reviewer` pass and a short LEARNING.md entry.
- The production server holds real data: every migration only adds, and no existing plan or payment
  changes. Releases late at night with `./backup.sh run` first.
- **The eNamad runs beside the work** (the developer, 1405/10/03), so what its review looks at comes
  first: 17.1 is released on its own and the application goes in with it. 17.2 to 17.4 are built
  against Zarinpal's test environment meanwhile, with buying closed on the server.
- 15.6g waited behind this phase until 1405/10/04, when the developer had it built beside 17.4.

### 17.0 The decision (docs only)
- [x] ADR 0012, BUSINESS_RULES.md §17 and this phase written, branch `docs/17-online-plans`
      (1405/10/03)
- [x] The developer confirmed them; ADR 0012 accepted (1405/10/03)

### 17.1 The prices on the main domain (قیمت‌ها روی سایت)
- [x] The shop hidden from the main domain, section, links and pages, easy to bring back (the
      developer, 1405/10/03, §17 *What the eNamad sees*): a commit of its own, `feat(site): hide the
      shop until there is one (17.1)`. The shop admin's panel is as it was
- [x] A read-only, anonymous, rate-limited price endpoint (`GET /api/site/prices`, the session price
      alone), and its one path on the public host (Caddyfile, `PublicHostShopTests`)
- [x] «قیمت‌ها» on the public page and `/plans/`: the price of a session, §3's table (a test holds
      the two pages to `Subscription.DurationTable`), examples, how buying works; right at phone
      width; without numbers when the API does not answer. Built 1405/10/03 on
      `task/17.1-prices-page`
- [x] The page says buying online opens soon and is at the desk until then; «خرید پلن» itself comes
      with 17.5, when there is a buying page to lead to
- [x] The terms, returns and about pages get the plans' part; `/plans/` in every menu and foot and in
      `sitemap.xml`; «بازگشت کالا» renamed «لغو و برگشت پول»
- [x] A price changed in the panel is the page's at once: never the browser's copy, and asked again
      when the reader comes back to an open page (the developer, 1405/10/03)
- [x] The Owner approves the texts (1405/10/03, on a local preview)

What is left of 17.1, for a session of its own (the developer, 1405/10/03). The code is finished,
reviewed and tested (4322 backend, 1634 frontend, 26 end-to-end). Merged into `main` on 1405/10/03
in the next session, not pushed, not released:
- [x] The Owner says within how many days a cancelled plan's money goes back: 7 working days at the
      latest (1405/10/03), on the returns page
- [x] The card a link to the site shows in Telegram and WhatsApp (asked 1405/10/03 on Claude's
      proposal): the logo and the gym's name, `img/preview.png`, on all seven pages. Its address has
      no fingerprint, and those apps keep a card for days: a changed picture gets a new name
- [x] `docs/17-online-plans` and `task/17.1-prices-page` merged into `main`, which has gone on since
      with the trainers' cards and profiles (14.1, unreleased)
      - 1405/10/03: `main` merged into `task/17.1-prices-page` first, both sides of `site.css` and
        LEARNING.md kept, `schema.d.ts` generated again from the merged API. The page looked at again
        at 390 and 1440 px: prices first (۰۱), trainers ۰۵, nothing wider than the screen.
        On the merged code: 4353 backend, 1648 frontend and the end-to-end suite, all green
- [x] The way the eNamad proves the domain: an empty file, `web/public-site/44048360.txt`, at the root
      of the site. The developer made it by hand on the server on 1405/10/03, after the release, so it
      is kept here for the next one. It stays until the gateway is there (the developer, 17.5)
- [x] **Released 1405/10/03 (2026-12-24), 19:49, as `20261224-1947-ca917168`** (previous
      `20261218-0012-3d4df8e`), in the evening at the developer's choice, so the eNamad could be
      applied for: 17.1, 14.1 (cards, profiles, the trainers on the home), 15.5c and 6.5.42. **The
      wallet (Phase 18) is not in it**, nor in any release until the developer says so: all of its
      work stays on `task/18-wallet`. 17.2 is not in it either: it goes with the buying page
      - The trainers' hours and «شاگرد فعال» read again from the server that evening (14.1): the same
        as on the page
      - Before: backend 4374 on `12789cb5`; on `ca917168` (the «جدید» date of «مربیان», shown until
        2027-01-01) Vitest 1659 and the format green; `npm run e2e` 26 green, 2 skipped (the hidden
        shop's showcase)
      - Migration `AddTrainerCards`, empty columns only: a rollback is harmless
      - Server: `./backup.sh run` → `gym-20261224-194522.dump` (7,460,435 bytes), copied to
        `D:\gymbackups`, sha256 the same; every service healthy, no error in the API's log
      - Seen on the live site: `/plans/` with the panel's price, `/shop/` sent to the page, no word of
        the shop's goods left, nothing else of the API reachable from the main domain
- [x] The gym's manager applies for the eNamad: registered 1405/10/03 with the gym's licence («تأسیس و
      فعالیت باشگاه ورزشی», valid until 1406/06/17)
- [ ] The eNamad's answer, waited for since 1405/10/03

### 17.2 The payment core (هستهٔ درگاه)
Built 1405/10/03 on `task/17.2-payment-core`. Buying is closed by its setting, and no page leads to
it yet.
- [x] Asked first: a verified payment whose plan can no longer be sold (§17 *The payment*): checked
      again before verifying; not verified if it can no longer be sold; always written once verified
- [x] `IPaymentGateway` in Application, Zarinpal in Infrastructure with `HttpClient`, sandbox and
      real chosen by settings; a fake one for tests, as the SMS sender has
- [x] `online_payments`: one row per attempt, the authority and the resulting payment unique, the
      amount fixed at the start; `PaymentMethod.Online`, `ReceivedByUserId` nullable with its check
      constraint. The bank's reference is *not* unique (ADR 0012, *Settled while building*)
- [x] Start, return and verify; the plan and its payment in one transaction; verifying twice, and
      two returns at once, record once
- [x] The job that settles attempts that never came back: every 2 minutes in their first hour, every
      15 minutes after it, at most 45 seconds a run so a hanging gateway cannot hold up the other jobs
- [x] Reviewed (`code-reviewer`, 1405/10/03): no way to two plans for one payment; three narrow ways to
      money without a plan closed, by saving the gym's yes before the verify (`accepted_at`)
- [x] «درگاه» where a payment's method is read, and the messages of the five new errors in Persian
- [x] The developer decided: no second purchase while an accepted one is still being verified (§17 *The
      payment*, 1405/10/03; built in 17.3)
- [ ] The developer asks Zarinpal's support (before 17.5): does money that was not verified go back
      to the card by itself, and when; how many minutes after paying is a verify still accepted.
      The job looks every 2 minutes, so any window of 5 minutes or more is enough
- For 17.5's release notes: once a member has paid online, an image older than 17.2 cannot read the
  payments (it expects a receiver and does not know `Online`), so there is no `rollback` past it
- [ ] The shop's 16.6 uses this core

### 17.3 Buying in the app (خرید در اپ)
Built 1405/10/03 on `task/17.3-buy-in-app`, which starts from `task/17.2-payment-core`: the two merge
and release together. No migration of its own (17.2 has one). Buying stays closed on the server.
- [x] The buying page (sessions 5 to 30, days and price as they are picked, «خرید پلن جدید»), the pay page
      on the main domain, the result page; the texts for a site user, a plan already waiting, a
      cancelled or failed payment
- [x] A gap of 17.2 closed: the server did not refuse a site user (§17 *What is sold, to whom*)
- [x] Coming back to the buying page after signing in (`returnTo.ts`); `/app/buy` on the main domain
      leads there, with no link to it before 17.5
- [x] The two paths in the `Caddyfile`, and a page of the gym's own when the API does not answer the
      return; the settings in `docker-compose.prod.yml` and `deploy/env.example`, closed when left out
- [x] A pretend bank's page for the developer's machine and the e2e stack, mapped nowhere in
      Production. The e2e stack therefore runs as `EndToEnd`, not Production: the lock against selling
      for no money is untouched
- [x] Zarinpal's sandbox asked by hand (1405/10/03): `PAID`, verify (100) and `VERIFIED` as its guide says;
      **a cancelled payment stays `IN_BANK`**, so the result page takes «not paid» from the return's `Status`,
      for its words only
- [x] Walked at 390 px, light and dark
- [x] After the review: a result page that asks again when the first answer does not come, the home's word
      for money being verified, the gym's own page for an error of the API's on the return, and no
      paying of a price the button did not show
- [ ] On a real phone with the installed app and with Samsung Internet: out to the bank and back into
      the app (the developer)
- [x] e2e with the pretend bank: buy, cancel, return twice; and the real pay page up to Zarinpal's
      door, with the referrer it wants
- [x] Starting a purchase first asks the bank about the member's earlier open ones, so paying twice in
      the first minutes does not give two plans (asked of the developer, yes on 1405/10/04)
- Checked 1405/10/04 on the final code: 4554 backend tests (1682 domain, 2872 integration), 1693 frontend
  tests, 33 end-to-end tests (2 of the hidden shop skipped)
- What 17.2 left for this task, all done:
  - The app calls `POST /api/site/me/purchases` and gets an `authority`. The pay page on the main
    domain sends the member to `https://payment.zarinpal.com/pg/StartPay/{authority}`, or to
    `sandbox.zarinpal.com` when the authority starts with `S`
  - The bank returns to `OnlinePayments:ReturnUrl`, a page on the main domain that Caddy sends on to
    `GET /api/site/payments/return`; that settles the payment and redirects to
    `OnlinePayments:ResultUrl`/{purchase id} in the app, which reads
    `GET /api/site/me/purchases/{id}` and asks again while it is `Open`
  - Not done in 17.2: those two paths in the `Caddyfile` (and `PublicHostShopTests`), the `OnlinePayments`
    settings in the production compose file and `deploy/env.example`
  - The e2e stack runs as Production, where the fake gateway may not sell: it needs a way of its
    own, decided in this task's plan

### 17.4 Online plans in the panel (خرید آنلاین در پنل)
Built 1405/10/04 on `task/17.4-online-in-panel`, which starts from `task/17.3-buy-in-app`: the three
merge and release together. One migration (`AddOnlineRefunds`): empty columns only, every row carried on.
- [x] Asked first: when the refund's tracking number is written, and by whom. After the cancel, by the
      Owner alone, once (§17)
- [x] «درگاه» in the split by method, «دریافتی», today's summary and the daily report, shown only when
      there is any; in the history's «روش پرداخت» filter; on no list the desk chooses from; «ثبت توسط»
      «خرید آنلاین» on the payment and the sale. A gap closed: until here «دریافتی», the summary and the
      SMS did not count an online payment, though the revenue did
- [x] How much of «دریافتی با بدهی قبلی» came by «درگاه», so the drawer check is not off by it
- [x] Cancelling an online plan: the form says who sends the money; «پول برگشتی خرید آنلاین» in «نیاز به
      اقدام», with its tracking number; the member reads it in the app
- [x] A gap of 17.2 closed: the audit screen shows and filters a purchase by its member
- [x] The «جدید» badge on what is new (`onlinePlansNewUntil`): set again on the night buying opens (17.5)
- [x] After the review: the oldest cancel first and the purchase's own payment never taken for its refund,
      each held by a test, and the bank's number of the purchase on the list
- [x] Walked at 390 px, light and dark; e2e with the pretend bank: bought, cancelled, sent back, read in the app

### 17.5 Buying opens (باز شدن خرید)
- [x] Outside the code: the eNamad arrived on 1405/10/06 (2026-12-27), valid until 1407/10/06, the
      ordinary one with one star
- [x] Its mark at the foot of the first page, letter for letter, its picture let in by the public host's
      Content-Security-Policy (`EnamadMarkTests`); and the disconnected landline off every page, the
      mobile in its place (§16). Looked at at 390 and 1280 px with their sample picture, and without it
- [x] **Released 1405/10/07 (2026-12-28), 13:26, as `20261228-1326-b3922b53`** (previous
      `20261224-1947-ca917168`), so the gateway could be applied for: only the mark, the landline and the
      proof file, on top of what was live (tag `server-2026-12-28`), no migration. **Nothing else of `main`
      is in it.** Checked on the live site: the eNamad's own picture shows, the old number is on no page
- [ ] Outside the code: the Zarinpal gateway for `pasargadgymplus.ir`, in the manager's name
- [ ] The merchant code in the server's settings (proposed and confirmed first), one real purchase
      and its refund, then buying is opened
- **What could be made ready before the gateway is in `main`** (merged on the developer's word on 1405/10/06,
  2026-12-27, with the wallet, §18). **Nothing is released from `main` until the gateway is connected**: with
  buying closed, «خرید پلن» leads to a page that says so. If a release has to go out before that, the public
  pages say «به‌زودی» again first (`web/public-site`: the page itself, `plans/` and `terms/`). On the night
  buying opens: the dates at the foot of the three pages («آخرین به‌روزرسانی») and `onlinePlansNewUntil` set
- [x] «خرید پلن» on the public page and `/plans/`, to `/app/buy`; the line «خرید آنلاین به‌زودی» goes
      - The button takes the place of «ورود به اپ» in both; the terms page too said
        «به‌زودی». Two tests hold it, and the end-to-end purchase starts from the button
- [ ] `onlinePlansNewUntil` (17.4) set to one week after that night
- [ ] The privacy page says what buying online keeps (the bank's reference, the card's number with its
      middle hidden) and that the payment is Zarinpal's; the Owner approves the text
      - Written, waiting for the Owner. It also says what Zarinpal is given (the amount and
        what is bought, no name and no phone: `ZarinpalGateway`), and «شمارهٔ کارت … نمی‌رسد» became
        «شمارهٔ کامل کارت» there and in the terms, since the card's number with its middle hidden does come
- [ ] Once the gateway is there, the eNamad's proof file `web/public-site/44048360.txt` may go (the
      developer, 1405/10/03)

### 17.6 Several plans in the line (چند پلن در صف)
Asked by the developer on 1405/10/06, after trying the app: one waiting plan was too strict, and
«تمدید» did not read as buying. Built the same day on `task/17.3-buy-another-plan`, no migration.
- [x] «خرید پلن جدید» in place of «تمدید»
- [x] Up to three plans waiting instead of one; a payment is not accepted once another plan was recorded
      after it started, so paying twice by mistake still gives one plan
- [x] The question before buying with a plan in the line; every waiting plan on the home, and why there is
      no button when the line is full
- [x] When the running plan's sessions run out early, every plan waiting behind it moves earlier, not
      only the first (found by the review; before, a member could stand between two paid plans with
      nothing to come in with)
- [x] The full test run and e2e, before it was merged: backend 4637, frontend 1728, e2e 41

### 17.7 Paying a debt in the app (پرداخت بدهی در اپ)
Accepted on 1405/10/06 for a turn of its own; asked for the same day («همه را تمام کن») and built on
`task/17.7-pay-debt-in-app`. One migration (`AddDebtPaymentsOnline`): every row is carried on, a refund
already owed moves to its new table, and `Down` brings it back. Rules: §17 *Paying a debt*.
- [x] «پرداخت بدهی» under «بدهی من»: the member ticks the items and pays each in full, from the gateway,
      or from the wallet when there is one (§18)
- [x] Plans, single visits, هوازی and the cafe; فروشگاه, آنالیز and متفرقه stay at the desk
- [x] An item paid or cancelled at the desk meanwhile: the payment is not accepted, and nothing is taken
      twice; in the seconds after the gym's yes, that part goes on the member's wallet
- [x] The result page in a debt's own words; «پرداخت در اپ» on its payments in the panel
- [x] A هوازی or a cafe order paid at the gateway and cancelled: the forms say not to hand the money over,
      and it waits in «پول برگشتی پرداخت آنلاین» for the Owner, as a plan's does
- [x] After the review: a هوازی paid online in two goes (corrected to more while the first payment was being
      verified) could not be voided; each payment now has a refund of its own. The migration's carrying of
      older rows, there and back, has a test
- [x] Walked at 390 px, light and dark; e2e with the pretend bank: one item from the wallet, one at the bank
      (cancelled, paid, returned from twice), and an order cancelled in the panel and sent back to the card

### 17.8 Discount codes (کد تخفیف)
Asked by the developer on 1405/10/06 (2026-12-27); planned since 1405/07/15 under "Future — Discount
codes", whose questions are answered in §3 *Discount codes*. Merged into `main` on 2026-12-27, not
released.
- [x] The Owner's page «کدهای تخفیف»: make one, stop it, start it again, how often it was used
- [x] The code on a plan sold at the desk: sold, renewed, or sold at the locker
- [x] The code in the app, on the buying page
- [x] The full price, the discount and what is paid kept apart on every sale, and shown in the profile and
      the history
- [x] A member's second use refused by the database too
- [x] With the wallet (§18), on its own branch `task/18.9-code-with-wallet` (18.8 with `main` merged in): a plan
      bought from it in the app takes a code, kept while the member goes to charge what is missing; what the
      wallet pays by itself at the desk is the price with the code

### 17.9 Announcements in the app (اعلان‌ها)
Asked by the developer on 1405/10/06 (2026-12-27): a discount code reaches nobody by itself, and an SMS is
not the only way. The plan was accepted the same day («طبق برنامه بساز»); the rules are §19. Built on
`task/17.9-announcements`, not released. One migration, two new tables and nothing else.
- [x] The Owner's page «اعلان‌ها»: write one, for every active member, for those whose plan is over or for
      one member; its last day; a discount code if wanted; how many have seen it; «برداشتن»
- [x] A new announcement large on the member's home until its «دیدم», then kept on the page «اعلان‌ها»
      behind the bell (the developer, after trying the first version, a bell with a number)
- [x] With a code: the letters, «کپی», and «خرید با این کد», which opens the buying page with the code
      typed; while the member cannot buy there, the words to tell it to the desk instead
- [x] Seen once per member, enforced by the database; the rows of who saw what hidden in «گزارش تغییرات»
      with the sign-ins; one member's own announcement, and what they saw, under their name there
- [x] The full test run and e2e, before it was merged: backend 5148 and the four tests of the review's
      fixes, frontend 1955, e2e 48 (the shop's two are skipped while it is hidden)
- [x] The developer's word on the group «پلن تمام‌شده‌ها»: the last 90 days, a number the Owner can change on
      each one (accepted with the plan of 17.10)
- [ ] Their word on the other lines of §19 *Details* marked pending review
- [ ] `announcementsNewUntil` set to one week after the night it is released

### 17.10 A discount code by SMS (ارسال پیامک از کد تخفیف)
Asked by the developer on 1405/10/06 (2026-12-27), after 17.9; the plan accepted the same day with 18.11's.
Built on `task/17.10-code-sms`, not released. One migration, which only adds columns to `sms_broadcasts`.
- [x] «ارسال پیامک» on «کدهای تخفیف», and a tick on a new announcement, on the broadcast's engine (§10 *The
      broadcast*): its hours, its confirmation with the count and the cost, stop and continue
- [x] Two groups the broadcast did not have: those whose plan is over (§19 has the rule), and one member;
      both also on the broadcast's own card
- [x] A ready text with the code, what it takes off and its last day, which the Owner can edit
- [x] Whoever has used the code left out; a code that stops working in the middle stops the broadcast
- [x] Reviewed, and the full test run and e2e with 18.11 in it, before it was merged: backend 5247 (1880 domain,
      3367 integration), frontend 2003, e2e 53 (the shop's two are skipped while it is hidden)
- [ ] The Owner's word on the ready text of a code and on the lines of §10 and §19 marked pending review
- [ ] `codeSmsNewUntil` set to one week after the night it is released

Later, not in this phase: the shop's own payment (16.6).

---

## Phase 18 — The wallet (کیف پول)
Asked by the developer on 1405/10/03 (2026-12-24): members keep money with the gym, charge it on the
site if they want, and pay from it. The decision is ADR 0013 (accepted) and the rules are
BUSINESS_RULES.md §18, where each line says whether it is decided, accepted or open.

How it is built:
- **On one branch of its own, `task/18-wallet`, in its own folder**, merged only at the end and only
  if it does not disturb the main program (the developer, 1405/10/03). `main` is merged into it
  before every task, so the two do not drift apart.
- **Nothing is merged or released before the developer has tested all of it themselves and given the
  final word** (said again on 1405/10/03). The word may be no, so nothing on `main` may depend on it.
- Plan first, one task per session. Every task ends with green tests, a `code-reviewer` pass and a
  short LEARNING.md entry.
- The production server holds real data: the migration only adds, and no existing payment changes.
- **18.1 and 17.2 change the same files** (the payment, its methods, the financial report). They are
  not built at the same time, and the second starts by merging the first.
- 18.1 to 18.4 need nothing from Phase 17. 18.5's buying needs 17.3, and 18.6 needs 17.2.

### 18.0 The decision (docs only)
- [x] ADR 0013, BUSINESS_RULES.md §18 and this phase written, branch `task/18-wallet` (1405/10/03)
- [x] The developer confirmed them; ADR 0013 accepted, §0 and §5 point to it (1405/10/03). When
      each switch is turned on was left to Claude (§18 *Switching it on*)

### 18.1 The wallet in the payments (پایهٔ کیف پول)
- [x] Domain: `PaymentMethod.Wallet`, a payment on no item that charges a wallet and its refund, the
      items a wallet may pay for (`WalletRules`); unit tests
- [x] The migration `AddMemberWallet`: `wallet_member_id`, its foreign key and index, and the check
      constraint of ADR 0013; a test runs it over a table that already holds payments
- [x] The balance, calculated in one place (`WalletLedger`), as `PaymentLedger` does net paid
- [x] The five places that take every payment to be on an item learn the row that is not (ADR 0013
      names them), each with a test
- [x] The Persian names of the new kinds, because the panel's and the app's histories are typed by
      the API: «شارژ کیف پول», «پس دادن موجودی کیف پول», and «کیف پول» as a method
- [x] No endpoint and no screen yet: nothing can write a wallet row. `ValidMethod` refuses the method
      `Wallet`, and the forms' list of methods does not offer it

### 18.2 The figures (گزارش‌ها)
Built 1405/10/03 (2026-12-24), the API's side; the cards and tiles are 18.4's.
- [x] Asked first, decided by the developer (1405/10/03): a charge counts in neither «پرداخت بدهی
      قبلی» nor «دریافتی با بدهی قبلی», since it is no sale; and «از کیف پول» stands under the totals
      of «پرداخت‌ها» too, so the rows add up
- [x] `main` merged in first (the trainers' cards, 14.1)
- [x] The financial report sets the rows paid from a wallet apart as it reads them, so revenue, by
      source, by method, by staff, the days and the net profit cannot count them; the daily report and
      today's summary follow, since they ask the same handler
- [x] `fromWallet` in the financial report's sources, the sales' totals and the payments' totals
      (§18 says what each one counts)
- [x] «موجودی کیف پول اعضا»: `GET /api/reports/wallets`, Owner only (`WalletLedger.GetTotalHeldAsync`)
- [x] «شارژ کیف پول» as a bar of the dashboard's «درآمد به تفکیک منبع», drawn only when it is not zero
- [x] **The proof**: the reports' and the totals' own tests pass with their expected figures
      untouched; `WalletFiguresTests` spends a charge on a plan, the cafe and هوازی and finds the
      money once

### 18.3 At the desk, the API (کیف پول پای پذیرش)
Built 1405/10/03 (2026-12-24), the API's side; the screens are 18.4's, but for the card of the SMS on
«تنظیمات پیامک».
- [x] Asked first, accepted by the developer (1405/10/03): the Owner sets the limits (§18 *The
      limits*), and a charge at the desk sends an SMS, with a switch
- [x] The switch and the three limits: `WalletSettings`, one row like `PriceList`, seeded off and
      empty (`AddWalletSettings`, a new table only); `GET /api/wallet-settings` (`StaffOrOwner`, with
      the largest plan's price), `PUT` (`OwnerOnly`). The second switch, charging online, is 18.6's
- [x] `POST /api/members/{id}/wallet/charges` (`StaffOrOwner`), `.../withdrawals` (`OwnerOnly`),
      `GET .../wallet` and `GET .../wallet/movements`, each movement with what was left after it
- [x] Paying from it on a plan, هوازی, the cafe (the till too) and «تسویه یکجا»: `WalletSpending`,
      asked by all five handlers; refused for فروشگاه, آنالیز and متفرقه, a guest and a walk-in
- [x] `walletMemberId` is a required argument of the payment's factories, so the compiler listed
      every caller, the three refunders included
- [x] The wallet is the item's own member's, worked out in the handler and never asked of the request.
      `WalletRules.CanPayFor` has its first caller
- [x] The cafe till takes the member's lock when it is paid from a wallet; six ways of spending one
      balance at once, tested, and seen to fail without the lock
- [x] Cancelling a plan, an order and a هوازی, and cancel check-in, return the money to the wallet,
      each with a test; also to one that is full or switched off
- [x] Found by the review, older than the wallet: a payment that waited for the lock could land on a
      هوازی or a sale voided meanwhile, or whose amount was corrected, and wallet money on a voided
      one could never come back. `RegisterServiceChargePaymentHandler` reads both again under the
      lock. `main` had it for cash and card: fixed there on its own as 6.5.42, released 1405/10/03
- [x] The Persian messages of the new errors and the audit log's names (`errors.ts`,
      `auditFields.json`), and the API types
- [x] The SMS for a charge at the desk, its switch off at first: `WalletCharge` (§18 *The SMS for a
      charge*), queued by `ChargeWalletHandler` after its commit as the receipt is, one per charge
      (`notifications.payment_id`, `AddWalletChargeSms`: a column, a switch and the checks, no row
      touched); its card «شارژ کیف پول» with its sample on «تنظیمات پیامک»; the text in
      `docs/sms-texts.md`

### 18.4 The panel (پنل)
Built 1405/10/04 (2026-12-25) on `task/18.4-wallet-panel`, on top of `task/18-wallet`.
- [x] First `main` merged in, with 15.5c, 17.2 to 17.4 and 15.6g: a member's payments keep their
      wallet's rows, and «هزینه‌های من» leaves the charges out, or one would count twice, when charged
      and when spent
- [x] A charge sent twice is entered once: the form sends the same key with every try;
      `payments.wallet_request_id`, unique (`AddWalletRequestId`: a column, its index and a check, no
      row touched), answers the second with `Wallet.AlreadyEntered`. The same key protects giving back
- [x] Found by the review: the outage that loses an answer also takes the form away, and the key with
      it. A try without an answer is now kept for the tab (`useWalletRequest`), the form's own checks
      give way to the server's after one, and a changed amount gets an answer of its own
      (`Wallet.AlreadyEnteredDifferently`)
- [x] The balance beside the debt on the profile (card «کیف پول») and in the locker box; charging;
      «کیف پول» among the methods of every form that may use it, with a question of its own; giving
      back (Owner, on the profile); the card «کیف پول» on «تنظیمات»
- [x] The dashboard's and the histories' figures: «از کیف پول» on «دریافتی بوفه» and «دریافتی هوازی»
      and in both kinds of totals, each only when it is not zero, and the card «موجودی کیف پول اعضا»
- [x] «شارژ کیف پول» in the history's «بابت» and «کیف پول» in its «روش پرداخت», once the wallet is on
      or was ever used (`isUsed` in `GET /api/wallet-settings`); §18 *In the panel* says what shows when
- [x] The «جدید» badge, on the card of its SMS too; demo data: the wallet switched on two thirds of the
      way through, charges, payments from it and one balance given back
- [x] e2e: `wallet.spec.ts`, on the computer and on a phone
- [x] The same key for a cafe order (decided by the developer, 1405/10/04): an order sent twice after a
      lost answer was written twice, and paid from a wallet nothing in the drawer showed it.
      `cafe_orders.request_id`, unique (`AddCafeOrderRequestId`: a column and its index, no row touched),
      `CafeOrders.AlreadyEntered` and `CafeOrders.AlreadyEnteredDifferently`; at the till and in the
      locker's box, for every buyer and every way of paying. The key is not required, so a till left
      open over a release goes on selling

### 18.5 «کیف پول من» in the app
Built 1405/10/04 (2026-12-25) on `task/18.5-wallet-app`, on top of `task/18.4-wallet-panel`, with
`main` merged in first (14.1's cards of the trainers). §18 *In the app* has its rules.
- [x] The balance and its movements, right at phone width: the card on the member's home, the page
      `/wallet`, `GET /api/site/me/wallet` and `GET /api/site/me/wallet/movements`
- [x] Buying a plan from it, with the gateway open or closed: `POST /api/site/me/purchases/from-wallet`,
      a question before it, the plan at once. The offer says what the wallet holds and whether the
      gateway is open
- [x] The same purchase sent twice is one plan, known by the price and the first day the member read, so
      no key and no column was needed; a purchase whose answer was lost is kept for the tab and sent
      again as it was
- [x] Asking the bank about a member's earlier payments moved out of 17.3's handler into
      `EarlierPurchases`, for the two ways of buying
- [x] A payment from a wallet for a plan may have no receiver (`AllowWalletPlanWithoutReceiver`: one
      check constraint relaxed, no row touched); the panel's «خرید در اپ»
- [x] Found by the review: a repeat was answered only after the bank had been asked, so a member who had
      also paid there read about that plan and not about their own; a repeat after the gym's cancel bought
      the plan again (`isRepeat` says it is one); a site user was shown a wallet they do not have
- [x] e2e: `walletInApp.spec.ts`, on a phone

### 18.6 Charging online (شارژ آنلاین)
Built 1405/10/05 (2026-12-26) on `task/18.6-wallet-online-charge`, on top of `task/18.5-wallet-app`, with
its switch off. It was to wait for Zarinpal's answer about charging a wallet; the developer dropped that on
1405/10/06: it waits for nobody's leave (§18 *Before charging online opens*).
- [x] A charge as something an online payment can pay for, on 17.2's core: an `online_payments` row with
      no plan (`ck_online_payments_plan_or_charge`), started by `POST /api/site/me/wallet/charges`; its
      payment carries the online payment's id as its request id, so 18.4's unique index lets it in once
- [x] The second switch, `IsOnlineEnabled`, on the wallet's card of «تنظیمات»
- [x] «شارژ آنلاین» on «کیف پول من», the result page in the wallet's words, and on «خرید پلن» the button
      that charges what the plan is missing and leads back to it
- [x] Giving back a wallet ever charged online: bank transfer and its tracking number, or the desk's own
      mistake, ticked
- [x] `/pay/return`'s page for an outage no longer promises a plan: «نتیجه در اپ دیده می‌شود»
- [x] Found by the review: a second charge was let through while the first was paid and still being
      verified; the buying page could show the balance from before the charge, with a button to charge the
      same again; the audit log called every charge «خرید آنلاین»; a test of the report that any figure
      would have passed
- [x] *Proposed, and closed* on 1405/10/06: for «اصلاح شارژ اشتباه» the Owner would pick the mistaken charge
      itself instead of a tick. The developer kept the tick
- [x] e2e with the fake gateway, on a phone (`walletOnline.spec.ts`): charge, cancel, return twice, charge
      what is missing and buy; the give-back in the panel
- [ ] The wallet's part in the terms and returns pages: drafted (docs/wallet-site-texts.md), to be
      approved by the Owner and put on the site when charging online opens

### 18.7 Merging (ادغام)
- [x] Done again on the day of the merge, 1405/10/06 (2026-12-27), with 17.6, 17.8, 18.8, 18.9 and 18.10 in it:
      5091 backend tests (1824 domain, 3267 integration), 1934 frontend and 47 end-to-end (the hidden shop's 2 skipped). Three months of
      `main`'s own data, migrated in the server's order: the same schema as a fresh database, 787 answers of the
      API the same but for the wallet's new fields, all zero, and 28 pages of the panel at 1280 and 390 px the
      same but for what is listed below. The version before the wallet, run on the migrated database, gives
      the same answers, sells, takes and refunds
- [x] `main` merged in, every test and e2e green, and (checked first on 1405/10/06, 2026-12-27, on 76b26635, which
      holds all of `main` up to 59178824; to be done again if `main` has gone on by the day of the merge.
      4930 backend tests, 1775 domain and 3155 integration, 1853 frontend and 45 end-to-end, the hidden
      showcase's 2 skipped):
  - [x] with the switches off, nothing on any screen has changed, but for the wallet's own settings and
        the card of its SMS on the Owner's settings pages. 146 screens and forms of both versions, side by
        side on the same demo gym (Owner at 1280 and 390 px, Staff, the app), their text and their pixels.
        Three more things differ, all meant: «جدید» beside «تنظیمات» in the Owner's menu; the audit
        screen's «خرید آنلاین» is «پرداخت آنلاین», since a charge is one too; and `/pay/return`'s page for
        an outage says «نتیجه» where it said «پلن» (18.6)
  - [x] a copy of real-sized data gives the same figures before and after the migration: three years,
        55,000 payments, refunds, settlements and online purchases among them. All 864,982 rows of the 59
        tables are the same after it, and 1,528 answers of the API (the reports by year, month and day,
        the histories and their totals, 65 members) are the same but for the wallet's new fields, all zero
  - [x] no wallet row can be written while the switch is off, so `./server.sh rollback` stays safe
        until the Owner turns it on: every way tried, at the desk, in the app and in the database. The
        older version was then run on the migrated database: the same 1,528 answers, and it sells, takes
        and gives back money; migrating on after it works too
  - [x] the server runs the migrations in another order than the tests do: three of the wallet's are dated
        before 17.2's, which `main` will have run by then. Both orders give the same database (91
        migrations, 754 constraints)
- [x] The developer tried it themselves and gave the word to merge all of it (1405/10/06, 2026-12-27)
- [x] The lines written before it, that there is no wallet, brought up to date: §0's payment methods, and
      §5 and §7
- [ ] Released with both switches off; the wallet is turned on first, charging online later

18.5's buying and 18.6 may be left for a second round: the rest is a working wallet without them.

### 18.8 What it pays by itself (کم شدن خودکار)
Asked by the developer on 1405/10/06 (2026-12-27), who answered the three questions the same day (§18 *By
itself*). Built on `task/18.8-wallet-by-itself`, on top of 18.6 with `main` merged in (17.6). The
technical half of 18.7 is to be run again with it.
- [x] What the desk sells a member (plan, renewal, single visit, هوازی, cafe order) comes off their wallet
      in the same transaction, as far as it goes; «این بار از کیف پول کم نشود» leaves it alone
- [x] A charge, at the desk or at the gateway, pays the member's open debts at once
      (`Payment.PayDebt`, `AutomaticWallet`), and its SMS, the desk's notice and the app's result page say so
- [x] The migration `AllowSettledDebtWithoutReceiver`: a debt paid by an online charge has no staff
      receiver. It relaxes a check, so no existing row can fail it
- [x] The panel: the note with the tick on every sale's form, the till's amount, the charge form's note; the
      app: the charge's form, what is missing for a plan with the debt on top, the result page
- [x] The text of the SMS when a debt was paid, approved by the developer (1405/10/06, 2026-12-27;
      docs/sms-texts.md)

### 18.9 A discount code on a plan bought from it (کد تخفیف با کیف پول)
Built with 17.8 on 1405/10/06 (2026-12-27), on `task/18.9-code-with-wallet`.
- [x] A plan bought in the app from the wallet takes a code, kept while the member goes to charge what is
      missing; at the desk the wallet pays the price with the code. No migration

### 18.10 The wallet in the members' list (کیف پول در فهرست اعضا)
Asked by the developer on 1405/10/06 (2026-12-27). Built on `task/18.10-wallet-in-members`, on top of 18.8.
- [x] `GET /api/members`: `walletBalance` on every row and `walletOnly=true`, worked out in the list's own
      query from `WalletLedger`'s sum, before the count and the paging. No migration
- [x] The page: the «کیف پول» column in a violet of its own and the filter with «جدید», both only while the
      wallet is in use; on a phone the filters go to a second line when they do not fit

### 18.11 What is cancelled goes to the wallet first (پول لغو اول به کیف پول)
Decided by the developer on 1405/10/06 (2026-12-27) and built that day on `task/18.11-cancel-to-wallet`.
Rules: §18 *What is cancelled goes to the wallet first*; the three open points were answered with the task's
plan.
- [x] One place, `CancelledMoney`, in place of the three refunders: a member's money goes on their wallet
      whatever way it was paid; a guest's, a walk-in's and that of فروشگاه, آنالیز and متفرقه go back as before
- [x] One row and not two: a refund with the method «کیف پول» that remembers how the money had come
      (`arrived_by`), so «دریافتی», its methods and the staff's rows stay as they were
- [x] A wallet that received money paid online counts as charged online: back by bank transfer only
- [x] «این پول دریافت نشده بود» (`undoes_payment_id`): the Owner undoes one payment, or the whole «تسویه یکجا» it
      came with, from its row in both lists of payments and from the form of a cancel. Staff read to tell the
      مدیر instead
- [x] The forms ask first where the money would go (`GET /api/payments/cancel-preview`) and the notices say
      where it went; «پول برگشتی پرداخت آنلاین», `online_refunds` and the notes of 17.4 and 17.7 are gone
- [x] The migration carries every row forward: what waited to be sent goes on its member's wallet, and what
      had been sent leaves it again by bank transfer, with its number; `Down` turns them back
- [x] The figures: the money moves from the item's source to «شارژ کیف پول», «رفته به کیف پول» in the totals of
      «پرداخت‌ها», each case of §18's table held by a test
- [x] Reviewed (`code-reviewer`): an undo takes back only the amount the Owner read (`Payments.HandoverChanged`),
      and says what an earlier cancel of the same settlement already put on the wallet
- [ ] The returns page's new text (docs/wallet-site-texts.md), to be approved by the Owner. It belongs to the
      night of the release, not to the opening of the online charge
- [ ] `neverReceivedNewUntil` set to one week after the night it is released
- [ ] **On the release night**: from the first cancel of something paid the wallet is in use, with its switch
      off too, and `./server.sh rollback` past this release is no longer possible. So the wallet is best
      switched on the same night

---

## Future — QR / Scanner (not in MVP)
**Parked by the developer** on 1405/07/21 (2026-10-13): not wanted for a long while. Not a next task.
- [ ] QR token design
- [ ] Generate and revoke QR credential
- [ ] QR identification endpoint
- [ ] Scanner integration
- [ ] Fast check-in and check-out
- [ ] Security and rate limiting
- [ ] Keep the phone and name fallback

---

## Future — Group visits (not in MVP)
**Dropped by the developer** on 1405/07/21 (2026-10-13). Kept for the history of the idea; the guest
visit (6.5.11) is what the desk uses for a visitor without a plan.
One person arrives with ten friends and does not want to hand over ten phone numbers. Recorded here
rather than in 6.5.3 because the current model blocks it twice over: a subscription belongs to exactly
one member, and a member holds one open visit at a time
(`ux_attendances_one_open_per_member`). So one buyer cannot hold ten visits, and ten members would
need ten unique Iranian mobile numbers (BUSINESS_RULES.md §2). Postponed by the Owner on 2026-09-25 —
until then each visitor buys their own single visit under their own name.

- [ ] A group ticket: one sale of quantity N to the buyer, and N visits carrying only a sequence
      number ("مهمان ۲ از علی رضایی") and a locker
- [ ] A visit with no subscription of its own — `Attendance.SubscriptionId` is required today
- [ ] The one-open-visit-per-member index becomes conditional on guest visits
- [ ] Check the whole group out in one action. With no names, the locker number is the desk's only
      handle, so a friend who leaves without checking out has to be findable by locker


---

## Future — Absence SMS (پیامک غیبت)
**Done in task 10.12** (1405/07/27): every question below is answered there and in BUSINESS_RULES.md
§10 *The absence SMS*. Kept for the history of the idea.
Planned by the developer on 1405/07/15 (2026-10-07): a member who has not come for N days gets a
friendly SMS («جای شما در باشگاه خالی است»), with no offer in it. A fifth SMS kind on Phase 10's
design: the settings page row (on/off, days, send time), a unique index so it is sent once,
and the daily run; the last visit is already in `attendances`. The migration only adds new columns,
off and empty, so it is safe on the server's real data. Nothing is decided yet; BUSINESS_RULES.md §10
gets the rule once these are answered:

- [x] Who gets it: only a member with an active plan who stops coming, or also one whose plan has
      ended (to bring them back)? Frozen plans and deactivated members presumably not (§10)
- [x] How often: once per absence, so nothing more until they come again?
- [x] A member who bought a plan and never came at all: counted from the plan's start?
- [x] The wording, added to `docs/sms-texts.md` and `SmsText`

## Future — Free entry on the birthday (ورود رایگان روز تولد)
**Done in task 10.8** (1405/07/27): every question below is answered there and in BUSINESS_RULES.md
§7 *Birthday visit*. Kept for the history of the idea.
Planned by the developer on 1405/07/15 (2026-10-07). Two separate parts. The gym's rule: a member
gets a free visit on their birthday; the desk already knows whose birthday it is (BUSINESS_RULES.md
§6 *The desk panel*), so the desk can offer it at check-in, and no discount code is needed. And the
SMS telling them, which may count as advertising.

- [x] Every SMS now goes out as free text from the gym's line (`sms/send`, 1405/07/16). Ask
      Kavenegar's support whether «امروز ورودت رایگان است» counts as advertising there, and whether
      members who blocked advertising SMS then do not get it
- [x] Who: only a member with an active plan, or any member?
- [x] Does the visit use a session of their plan, or none?
- [x] How it shows in the money: a single visit at zero with the reason «تولد», never a record
      deleted, so the financial report can count them
- [x] Only on the day itself, or within some days of it?

## Future — Discount codes (کد تخفیف)
**Moved to 17.8 on 1405/10/06**; kept here for the questions, answered in §3 *Discount codes*.
Planned by the developer on 1405/07/15 (2026-10-07), for later. Its own phase, because it touches
every sale and the financial report. Sending a code by SMS is advertising, from the gym's line like
every SMS since 1405/07/16 (see the birthday entry above).

- [x] What it applies to: plans, single visits, the cafe?
- [x] A percentage or a fixed amount?
- [x] Single use or many; one member's or anyone's; an expiry date
- [x] Who makes them (presumably the Owner only), and the audit log
- [x] How a sale with a discount is recorded: the full price and a discount line, or the final price
      only; the financial report's figures follow from that
- [x] A code used twice refused by the database too (a unique index), not only by the code

## Future — Member accounts on the public site (حساب اعضا)
Phase 14's task 14.6 (1405/07/26). **Decided on 1405/08/03 and moved to Phase 15**; kept here for
the history of the idea; buying a plan online became Phase 17 on 1405/10/03.
Asked by the developer on 2026-10-15, for later, to be reviewed in detail first. Members sign up
and sign in on the public site; they never enter the admin panel. This changes a founding rule of
the project ("no self-registration, no member logins"), so it needs an ADR and the Owner's decision
before any code, and its rules written in docs/BUSINESS_RULES.md.

- [ ] Sign-up and sign-in with the phone number and a one-time code by SMS (OTP); after the first
      sign-in the member gives first name, last name and birth date, which the panel can use
- [ ] A phone already in the panel links to that member, never a duplicate; whether a sign-up is a
      request the desk confirms, and whether a member's own entry may change what the desk entered
- [ ] Abuse and SMS cost: a limit per phone and per IP, codes that expire, a few wrong tries only;
      every code is a paid SMS
- [ ] What a signed-in member sees (subscription, sessions left, trainer?); a sign-in with nothing
      behind it is not worth building
- [ ] Perhaps selling plans online: payment gateway, refunds, and how it meets the desk's sales
      (**Phase 17** since 1405/10/03)
- [ ] Picking a trainer (see 14.1, trainers)
- [ ] The public site is static and calls no API today; these pages would, so the API gets public
      endpoints with their own authentication, separate from the staff's
