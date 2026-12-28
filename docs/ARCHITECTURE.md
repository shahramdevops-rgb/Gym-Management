# Architecture

## Style
Modular monolith using Clean Architecture, organized by feature inside each layer.

```
Api  →  Application  →  Domain
          ↑
    Infrastructure (implements Application interfaces)
```

## Solution layout

```
GymManagement/
├── src/
│   ├── Gym.Domain/            Entities, value objects, domain errors. No dependencies.
│   │   ├── Common/            Entity base, Result, Error
│   │   └── <Feature>/         e.g. Members/, Subscriptions/, Attendance/
│   ├── Gym.Application/       Use cases. References Domain only.
│   │   ├── Common/            IAppDbContext, ICurrentUser, ISmsSender
│   │   └── <Feature>/<UseCase>/   Command, Validator, Handler, Response
│   ├── Gym.Infrastructure/    EF Core, Identity, SMS, Hangfire.
│   │   ├── Persistence/       AppDbContext, Configurations/, Migrations/, Interceptors/
│   │   ├── Identity/
│   │   ├── Sms/
│   │   └── Jobs/
│   └── Gym.Api/               Program.cs, Endpoints/, auth setup
│       ├── Common/            ResultExtensions (error mapping), ProblemDetails contract
│       └── Filters/           ValidationFilter<T>
├── web/                       React frontend
├── tests/
│   ├── Gym.Domain.Tests/
│   └── Gym.Api.IntegrationTests/
├── docs/
├── docker-compose.yml
├── global.json
├── Directory.Build.props
└── Directory.Packages.props
```

Each layer exposes one DI extension: `AddApplication()`, `AddInfrastructure(configuration)`.

## Approved packages

Versions are pinned centrally in `Directory.Packages.props`. Ask before adding anything else.

| Purpose | Package |
|---|---|
| Runtime | .NET 10 SDK (pinned in global.json) |
| Database | Npgsql.EntityFrameworkCore.PostgreSQL, Microsoft.EntityFrameworkCore.Design |
| Database (Application layer) | Microsoft.EntityFrameworkCore — abstractions only, because `IAppDbContext` is declared in terms of `DbSet<T>`; no provider ever reaches Application |
| Naming | EFCore.NamingConventions (snake_case) |
| Identity | Microsoft.AspNetCore.Identity.EntityFrameworkCore |
| JWT | Microsoft.AspNetCore.Authentication.JwtBearer |
| Validation | FluentValidation, FluentValidation.DependencyInjectionExtensions |
| Logging | Serilog.AspNetCore, Serilog.Sinks.Seq |
| API docs | Microsoft.AspNetCore.OpenApi, Scalar.AspNetCore |
| Health checks | Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore |
| Phones | libphonenumber-csharp |
| Jobs | Hangfire.AspNetCore, Hangfire.PostgreSql |
| Images | SkiaSharp + SkiaSharp.NativeAssets.Linux.NoDependencies (re-encodes uploaded photos, 16.3; Infrastructure only; MIT. ImageSharp 3.2 needs a license key, 3.1 has an advisory) |
| Tests | xunit.v3, Shouldly, NSubstitute, Microsoft.AspNetCore.Mvc.Testing, Testcontainers.PostgreSql, Respawn, Microsoft.Extensions.TimeProvider.Testing |

Frontend: Vite, React, TypeScript, React Router, TanStack Query, React Hook Form, Zod, shadcn/ui, Tailwind CSS, openapi-typescript + openapi-fetch, Recharts, Vitest + Testing Library, date-fns-jalali (Jalali date math), react-multi-date-picker (Persian calendar picker, for the date filters), Vazirmatn font (self-hosted). Playwright for end-to-end tests (Phase 11).

Frontend supporting packages (dependencies of the tools above, approved in task 0.7): `@radix-ui/react-direction` (Radix `DirectionProvider`), `@radix-ui/react-slot`, `@radix-ui/react-dialog` (the modal dialog, added in task 6.5.2 so a form can open over a table row instead of inside it), `class-variance-authority`, `clsx`, `tailwind-merge` and `lucide-react` (shadcn/ui), `@tailwindcss/vite`, `react-date-object` (the calendar and locale `react-multi-date-picker` is configured with), `jsdom` and `@testing-library/jest-dom` (Vitest), ESLint with `typescript-eslint`, `eslint-plugin-react-hooks`, `eslint-plugin-react-refresh`, `eslint-config-prettier` and `globals`, Prettier, `@types/node` (types for `vite.config.ts`), `react-is` (a required peer dependency of Recharts, approved in task 9.3).

Infrastructure: Docker Compose, GitHub Actions, Caddy.

- Development: `docker-compose.yml` runs postgres:18 and datalust/seq.
- Production: `docker-compose.prod.yml` runs the API, postgres:18 and Caddy on one Iranian VPS.
  No Seq — 2 GB of RAM has no room for it, so Serilog writes to the console and Docker's
  `json-file` driver rotates it. Shape and reasoning: `docs/adr/0003-deployment-topology.md`.

Built-in features used instead of packages: rate limiting, `TimeProvider`, ProblemDetails, `IExceptionHandler`, `Guid.CreateVersion7()`.

## Patterns

### Use case
```csharp
// Application/Members/CreateMember/CreateMemberHandler.cs
public sealed class CreateMemberHandler(IAppDbContext db, IPhoneNormalizer phones, TimeProvider time)
{
    public async Task<Result<MemberResponse>> Handle(CreateMemberCommand command, CancellationToken ct)
    {
        // 1. normalize input  2. check rules  3. call domain  4. save  5. map to response
    }
}
```

### Endpoint
```csharp
// Api/Endpoints/MembersEndpoints.cs
var group = app.MapGroup("/api/members").WithTags("Members");

group.MapPost("/", async (CreateMemberCommand command, CreateMemberHandler handler, CancellationToken ct) =>
        (await handler.Handle(command, ct)).ToHttpResult())
    .AddEndpointFilter<ValidationFilter<CreateMemberCommand>>()
    .RequireAuthorization(Policies.StaffOrOwner);
```

Two sign-ins, never mixed (ADR 0010): staff policies (`OwnerOnly`, `StaffOrOwner`, `ShopAdmin`, `ShopOrOwner`, `OwnerStaffOrShop`, `PasswordChangeAllowed`, the fallback) name `AuthSchemes.Staff`; the site's (`SiteAccount`) names `AuthSchemes.Site`. A new policy names its scheme too. A site endpoint reads its account from the `site_account` claim, never `sub`; `SchemeSeparationTests` calls every endpoint with the other kind of token.

### Errors
`Error(Code, Description, ErrorType)`. Codes look like `Members.PhoneAlreadyExists`.

| ErrorType | HTTP |
|---|---|
| Validation | 400 |
| Unauthorized | 401 |
| Forbidden | 403 |
| NotFound | 404 |
| Conflict | 409 |
| BusinessRule | 422 |

Every failure is an RFC 9457 ProblemDetails. `Gym.Api/Common/ResultExtensions.ToHttpResult()` is the only
place that chooses a status code, and `ProblemDetailsFields` names the extension fields the frontend reads:

```jsonc
// 409 — a Result failure
{ "title": "Conflict with the current state.", "status": 409,
  "detail": "Another member already uses that phone number.",   // English, for developers
  "code": "Members.PhoneAlreadyExists",                          // the contract lib/errors.ts maps
  "correlationId": "cb34971d8df84af3ac6f02b6bec50926" }          // same value as X-Correlation-Id

// 400 — ValidationFilter<T>. `errors` is keyed by JSON property name; each entry carries a code,
// not just a sentence, so the frontend can show a Persian message per field.
{ "title": "Validation failed.", "status": 400, "code": "General.ValidationFailed",
  "errors": { "phoneNumber": [ { "code": "Members.PhoneTooShort",
                                 "description": "Phone number is too short." } ] } }
```

Validators are FluentValidation `AbstractValidator<T>` classes in Application, registered by an assembly scan in
`AddApplication()`; every rule sets `.WithErrorCode("Feature.Reason")`. `ValidationFilter<T>` itself lives in
Gym.Api, because `IEndpointFilter` is an ASP.NET Core type and Application must stay host-free.

Unhandled exceptions → 500 ProblemDetails (`GlobalExceptionHandler`) with the correlation id and no internal
details — no message, no type name, no stack trace. The exception itself is logged at Error by the exception handler
middleware: since .NET 10 that is off for an exception an `IExceptionHandler` handled, so `Program.cs` sets
`SuppressDiagnosticsCallback = _ => false`. The request log (`UseSerilogRequestLogging`) sits *outside* the exception
handler, so its line has the status the client got: 500 for a fault, 499 for a request the browser cancelled, which
is not an error (task 11.3). The board's successful refreshes and `/health` are logged at Debug (`GetLevel`).
`DbUpdateConcurrencyException` and Postgres unique violations (SQLSTATE 23505) are translated to 409 where they are expected.

### Persistence
- One `IEntityTypeConfiguration<T>` per entity in `Persistence/Configurations/`.
- Primary keys: `Guid` generated with `Guid.CreateVersion7()`.
- Base entity fields `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy` are set by an interceptor, not by handlers.
- Money: `HasPrecision(18, 2)` (large enough for Rial and Toman amounts).
- Read queries use `AsNoTracking()` and project straight to response records.
- Every column a query looks rows up by has an index, a foreign key included: Postgres does not index foreign keys by
  itself. A missing one is invisible with a few hundred rows; `payments.cafe_order_id` cost 18 seconds with three
  years of data (task 11.3, `docs/performance-review.md`). Check new queries against `docs/performance-volume.sql`.
- Lists are paged (`page`, `pageSize`, max 100), ordered by a column plus `Id` as a tie-breaker so no row repeats or disappears between pages.
- "Today" comes from `IGymCalendar.Today()` (`Gym:TimeZone`, validated at startup). Domain methods take that
  `DateOnly` as a parameter and never read a clock. A rule that needs the weekday and the time together (the last
  entry, 6.5.40) takes `IGymCalendar.Now()`, the gym's wall clock from one reading, so the two cannot straddle
  midnight; tests pin it by registering a `GymCalendar` over a `FakeTimeProvider` in a test host.
- Use cases that change one member's subscriptions run inside a transaction and call
  `db.LockMemberAsync(memberId)` (`SELECT … FOR UPDATE` on the member row) before reading them, so concurrent
  requests for the same member take turns instead of racing. The exclusion constraint
  `ex_subscriptions_no_overlap` (btree_gist, written by hand in the `AddSubscriptions` migration) is the safety net.
  A guest's visit has no member row, so what changes its cafe orders or closes it locks the visit instead,
  `db.LockAttendanceAsync(attendanceId)` (roadmap 6.5.11).
- "Contains" searches (`LIKE '%…%'`) use a GIN trigram index (`HasMethod("gin").HasOperators("gin_trgm_ops")`). The `pg_trgm` extension ships with Postgres and is enabled in `AppDbContext` with `HasPostgresExtension`. User input is escaped (`%`, `_`, `\`) before it goes into a pattern.

### Testing
- Integration tests share one Postgres container per test run; Respawn resets data between tests.
- The test fixture applies migrations with `Database.MigrateAsync()`.
- Helper to create an authenticated client per role.

The harness lives in `tests/Gym.Api.IntegrationTests/Infrastructure/`:

| Type | Job |
|---|---|
| `GymApiFactory` | `WebApplicationFactory<Program>` running the real app in environment `Testing` |
| `DatabaseFixture` | starts the `postgres:18` container, migrates, owns the Respawner, hands out clients and scopes |
| `DatabaseCollectionDefinition` | the xUnit collection all database-backed classes join |
| `DatabaseTestBase` | resets the database before each test |

A database test is `[Collection(DatabaseCollectionDefinition.Name)]` plus `: DatabaseTestBase(fixture)`.
A **collection** fixture, not an assembly fixture, so the tests that need no database (result mapping, the
validation filter, the middleware) never wait for Docker; the container starts with the first database test
and is removed when the collection finishes. Tests inside the collection run serially, which is required
rather than incidental: they share one database, and a reset would delete a parallel test's rows.

`QueryCountTests` (task 11.3) guards against N+1 queries: it calls every read endpoint with 1 row and with 25 rows
behind it and fails if one sends more SQL commands for 25. Its `QueryCounter` is a `DbCommandInterceptor` added to a
separate host (`DatabaseFixture.CreateHost`); it counts only requests that carry its header, so Hangfire's own
queries are left out. A new read endpoint belongs in its list.

End-to-end tests (Playwright, `web/e2e/`, `npm run e2e`) run the production images on `https://localhost` under
their own compose project, `gym-e2e`, with an empty database migrated by the same bundle a release uses, in the
Chrome installed on the machine. They create their data through the API and test one flow in the browser. Run
locally before a release; not in CI, because building the images takes minutes. Ports 80 and 443 must be free.

`npm run screenshots` (`playwright.screenshots.config.ts`, `web/e2e/screenshots/`) uses the same stack, but fills it
with `admin seed-demo` (`src/Gym.Api/Admin/Demo/`, ADR 0009) and saves the README's pictures to `docs/screenshots/`.
The seeder calls the real handlers on a `DemoClock` it moves day by day, as a `DemoActor` it switches between the
Owner and two staff accounts, with the fake SMS sender; `Program.cs` swaps those three services in for that command
only. A business rule that refuses something the seeder does shows up in `DemoSeederTests`, which runs the whole
ninety days.

## Frontend (Persian, RTL)

```
web/src/
├── app/            Router, providers (QueryClient, DirectionProvider), layout shell
├── features/       One folder per feature: members/, subscriptions/, attendance/...
│   └── members/    api.ts (queries/mutations), components/, pages/, schemas.ts (Zod)
├── components/     Shared building blocks: PageHeader, States (LoadingState, EmptyState), StatTile, FormField, SaveRow, Pager, NewBadge («جدید» for a week after a release; a menu item's `newUntil`)
├── components/ui/  shadcn/ui components (adjusted for RTL), Table among them
├── lib/
│   ├── api/        Generated types (do not edit) and the openapi-fetch client
│   ├── format.ts   Persian digits, money, Jalali dates both ways (Intl out, date-fns-jalali in)
│   ├── normalize.ts  Persian/Arabic characters and digits
│   └── errors.ts   API error code → Persian message
├── site/           The site app for members and trainers (roadmap 15.3): its own pages, session and client
└── main.tsx
web/site/           The site app's page (index.html), entry (main.ts) and public files
```

- **Two apps in one `web/` (ADR 0010, roadmap 15.3).** The panel is `index.html` + `src/main.tsx` (`vite.config.ts`);
  the members' and trainers' site app is `site/index.html` + `src/site/` (`vite.site.config.ts`, root `site/`, built
  into `dist-site/`, `npm run dev:site` on :5174). They share `lib/` and `components/` only. The site never imports
  `app/`, `features/` or the panel's client and `authFetch`, and the panel never imports `site/`:
  `src/site/boundary.test.ts` checks both. Anything both need goes in `lib/` (`jwt.ts`, `memberFields.ts`,
  `api/emptyFailureAsProblem.ts`, `staleChunkReload.ts`). The site has its own session (`site/auth/session.ts`), fetch
  (`site/api/siteAuthFetch.ts`, refresh `/api/site/auth/refresh`, Web Lock `gym-site-refresh`) and client
  (`siteApi`); a site token is never sent to a staff endpoint. Its tests run with the panel's (`npm test`), through
  `src/site/test/renderSite.tsx`. Its first download is kept small: the sign-in screens use
  `components/InputField.tsx` (the plain `FormField`, without the date pickers) and React Hook Form's own rules rather
  than Zod, and every page but the sign-in screen and the home is a lazy route (`lazyPage` in `site/routes.tsx`, 15.7c),
  so the calendar package comes only with a page that has a date field. Since 15.7c it is 552 kB (React, the router and
  the base packages about 370 of it); Vite's 500 kB warning is per file, so check the scripts `index.html` loads, not
  the warning. A new page is a lazy route too. It follows the phone's light or dark setting and has no theme switch.
  Tailwind looks for classes from `web/` (`@import "tailwindcss" source("..")`), since the site's Vite root is `site/`.
  On the server it is its own Caddy host (`SITE_DOMAIN`, 15.3b) serving `dist-site/` and only `/api/site/*`. It installs
  as «My Gym» (`site/public/manifest.webmanifest`) and has a hand-written service worker: `site/sw.js` is a
  template that `vite.site.config.ts` fills with the build's hashed file names (the list is the version), registered
  in builds only (`src/site/serviceWorker.ts`); it never handles `/api`. The panel still has none (13.4).
- **The prices on the public page come from the API, the days do not (roadmap 17.1, ADR 0012).** `site.js` fills every
  `[data-price-of]` from `GET /api/site/prices` (`SitePricesEndpoints`), one of the few API paths the public
  host proxies while the shop is hidden (the others: the trainers below, and `/pay/return`, 17.3). The sessions and days are static HTML; `SitePricesPageTests` holds them to `Subscription.DurationTable`.
- **The trainers on the public page come from «مربیان» too (roadmap 14.1).** `site.js` (`panelTrainers`, `trainerCard`)
  builds the cards from `GET /api/site/trainers` (`SiteTrainersEndpoints`, `GetPublicTrainersHandler`, a response of its
  own so nothing of the panel's leaks into it) in place of the two static ones, which stay when there is no answer. The
  photos are the app's own address, `/api/site/coaching/trainers/photos/*`. Caddy sends `/app/trainers/{id}` on to that
  trainer's page in the app. The number of active students has one definition, `ActiveStudentCounts`, for the card, the
  panel's list and this page.
- **Buying online has one core, `OnlinePaymentSettler` (roadmap 17.2, ADR 0012).** The member's return
  (`ReturnFromGatewayHandler`) and the jobs (`Jobs/OnlinePaymentsJob` over `SettleOnlinePaymentsHandler`: new ones
  every 2 minutes, those older than an hour every 15) only name a payment; the settler asks the gateway, checks the
  member again and saves the gym's yes (`accepted_at`), verifies, and records the plan, its `Payment` and the
  attempt's status in one transaction. Every write is under the member's lock on the row as it is then
  (`LockAndReadAsync` clears the change tracker first: EF Core would hand back the copy it read before the lock).
  Nothing the browser sends is believed, and no lock is held during an HTTP call. `OnlinePayments:Provider` chooses the `IPaymentGateway` in
  `Infrastructure/OnlinePayments/OnlinePaymentRegistration`: `Fake` (the default; a singleton a test tells what
  happened at the bank, `Tell(authority, state)`) or `Zarinpal` (`Zarinpal:MerchantId`, a UUID and a secret;
  `Zarinpal:Sandbox`). `OnlinePayments:Enabled` opens buying; in Production the app does not start with it on and the
  fake gateway or the sandbox. A gateway that is unreachable or unreadable is an answer (`Unknown`, `NotVerified`),
  never an exception, so an outage leaves a payment open for the job's next run.
- **An `OnlinePayment` says what it is for (`Purpose`: `Plan`, `WalletCharge`, `Debt`; roadmap 17.7).** The settler switches
  on it in two places only, `MayBePaidAsync` and `RecordAsync`; asking, accepting and verifying are the same for all.
  A debt keeps its ticked items in `online_payment_items`, each with the amount the member read.
- **Paying a debt in the app (roadmap 17.7)** has one check, `DebtPaymentRules`, asked as it starts (at the gateway or
  from the wallet) and again before the bank's money is accepted: every item still owed exactly as it was read. Each item
  gets a `Payment` of its own whose `SettlementId` is the online payment's id; what is no longer owed after the gym's yes
  becomes a charge of the wallet.
- **Where the money of a cancelled thing goes is `CancelledMoney`** (roadmap 18.11), one place for a plan, a هوازی, a sale
  and a cafe order: on the member's wallet, or back the way it came. The handler cancels, holds the member's lock, calls
  `ReturnAsync` (`ReturnOrUndoAsync` where the Owner may say the money never came) and saves. `PreviewCancelHandler` answers the same question before the cancel, so no form works it out.
- **`Handovers` finds everything that was handed over with one payment** (its settlement, or the payment alone) and undoes
  it: for «این پول دریافت نشده بود», from the list of payments and from a cancel alike.
- **Charging a wallet online is the same core (roadmap 18.6, ADR 0013):** an `OnlinePayment` with the purpose
  `WalletCharge` and no `SessionCount`, opened by the same `OnlinePaymentOpener` as a plan. The
  settler always accepts one and writes a `Payment` on the wallet whose `WalletRequestId` is the online payment's id, so
  the wallet's own unique index is the last guard against writing it twice. Its result redirect carries `?charge=1` (a debt's `?debt=1`),
  words for the page like `?cancelled=1`; the gym's record says what it really is. `WalletSettings.OnlineRangeFor` is
  the one place that says what may be charged now, for the app's form and for the buying page.
- **The way to the bank and back crosses three addresses (roadmap 17.3, ADR 0012).** `POST /api/site/me/purchases`
  answers with a `payUrl`, which the gateway makes and the app only follows. With Zarinpal it is
  `OnlinePayments:PayUrl#authority`: `web/public-site/pay/` on the main domain, whose `pay.js` goes on to Zarinpal, so the
  browser arrives with that domain as its referrer. The bank returns to `/pay/return` there, which Caddy rewrites to
  `GET /api/site/payments/return`; that settles the payment and redirects to `OnlinePayments:ResultUrl/{id}` in the app
  (`src/site/purchases/PurchasePage`), which asks again while it is `Open`. `Status=NOK` becomes `?cancelled=1`: words
  for the page, never a decision. With the API down, Caddy's `handle_errors` answers with the pay page itself.
  `GET …/purchases/offer` tells the buying page the price, §3's table, the first day and the error code buying would
  meet (`PlanPurchaseRules`, the same check). `StartPlanPurchaseHandler` first settles the member's earlier open
  purchases through the same settler (`EarlierPaymentRecorded` when one was paid), and answers with the amount and
  the first day, which the page compares with what it showed.
- **The pretend bank (`FakeBankEndpoints`, `/api/site/fake-bank/{authority}`)** is where the fake gateway's `payUrl` leads:
  «پرداخت» and «انصراف», back through `ReturnUrl` as Zarinpal does. Mapped only outside Production and only with the
  `Fake` provider. In Development buying is open with it (`appsettings.Development.json`); the e2e stack runs as
  `ASPNETCORE_ENVIRONMENT=EndToEnd` for it (`web/e2e/compose.e2e.yml`), since Production refuses to start that way. The
  payments live in memory: after an API restart they are unknown.
- **The shop's showcase is a second page of the site build (roadmap 16.4, ADR 0011).** Hidden from the public host since
  1405/10/03 (17.1): Caddy sends `/shop/` to the page and closes its API path; what follows is how it works when shown. `site/shop/index.html` +
  `src/site/shop/` are a second input of `vite.site.config.ts` (a multi-page build: `dist-site/index.html` and
  `dist-site/shop/index.html` share `dist-site/assets/`). It is served on the gym's **public** host under `/shop/`,
  not on the app's: Caddy answers every address under `/shop/` with that page (its router's base is `/shop`), serves
  `/assets/*` from `dist-site` there too, and sends `/shop` on the app's host to the public one. In development it is
  `http://localhost:5174/shop/` (the `gym-shop-page-fallback` plugin does Caddy's part). It has no session, no
  service worker and no token: its client (`src/site/shop/api.ts`) is a plain `openapi-fetch` client, and the only
  API path the public host proxies is `/api/site/shop/*` (`SiteShopEndpoints`: anonymous, read-only, the
  `site-shop` rate limit). Caddy sends those requests on under the app's host name (`header_up Host`), because the
  API's `AllowedHosts` holds the panel's and the app's hosts only. It always wears the public page's dark stone: its
  `<html>` carries `dark shop` and `src/site/shop/shop.css` only overrides the colour tokens, so the shared
  components need no restyling. The public page's «فروشگاه» section (`public-site/site.js`, `shop()`) asks the same
  endpoint and falls back to its static shelves. A client made with `createClient` keeps the `fetch` it saw when the
  file loaded; pass `fetch: (request) => fetch(request)` or a test's `mockApi` never sees its calls.

- One visual language (roadmap 13.2): a page starts with `PageHeader` (its one `h2`, a line under it, its buttons);
  a list is the shared `Table` (`components/ui/table.tsx`, never a hand-styled `<table>`); a list loading is
  `LoadingState`, an empty one `EmptyState`, a failure an `Alert variant="destructive"`. Colours are tokens in
  `index.css` with a dark value each (`--sidebar`, `shadow-card`, `shadow-raised`, `shadow-overlay` among them); a
  screen never writes a raw colour. The brand is a deep blue, kept apart from the green and red of the states.
- A page's colour comes from the frame (roadmap 13.2e): each menu group in `app/navigation.ts` has a `tone` (پذیرش sky,
  فروش بوفه orange, مالی violet, مدیریت teal, حساب و سیستم none), and `AppShell` finds the page's group with
  `sectionFor(pathname)` (longest whole-segment prefix), sets `--tone` on `<main>` and hands the menu item's icon to
  `PageHeader` through `PageSectionContext`. A page never names its colour. Every `Card` draws its top strip in that
  tone (`tone-strip`, a background, so no `overflow-hidden` cuts a dropdown); `accent={false}` for a card with
  colours of its own (the dashboard's). A page's tone is decoration only: never green, red or amber; the active menu
  item takes its group's tone (13.2h). Tone helpers live in `lib/tone.ts`; a new menu item goes in `navigation.ts` only.
  `tone-soft`/`tone-ink` fall back to grey without a `--tone`, so shared pieces (`EmptyState`'s icon, `StatTile`,
  a page's totals as tiles inside a `<dl>`) use them anywhere. The frame (13.2h): the menu sits on the page's own colour with no frame, glow or line,
  holding the logo, the clock and the menu; the header sits over the content column only. One edge for boxes, like a
  locker door's: `tone-edge` on `border border-s-[3px]` (a faint frame, a thick start edge in the tone), or on
  `border-s-[3px]` alone for a frameless box on the page's colour (`Card edge`, the desk panel). `PageHero` is a
  page's banner in that look. Outside the frame (13.2g): the sign-in page reuses the frame's logo square and
  `shadow-raised`; the app-level guards show `PageLoading` while they wait and `PageMessage` (an icon and a line)
  when they refuse. A 502, 503 or 504 with no known code reads «سرور در حال راه‌اندازی دوباره است…» through
  `errorMessage` (`serverRestartingMessage`), not the general error.
- An edit form saves one way (roadmap 13.2c): its buttons sit in `SaveRow` (`components/SaveRow.tsx`), which shows
  the outcome of the last press beside them — `StaleAlert` when someone else saved first, a server error, «تغییری
  نداده‌اید» or «تغییرها ثبت شد» — one at a time. «ذخیره» is never disabled; `useUnchanged` (`lib/forms.ts`) compares
  the request the values would make with the one they opened with, so a save with nothing changed sends nothing.
  Any edit clears the message (`onChange` on the `<form>`). A form shared by adding and editing takes `editing`;
  adding keeps its own messages. In tests, `test/saveRow.ts` finds the row (`saveRowOf`).
- Direction: `<html lang="fa" dir="rtl">` plus Radix `DirectionProvider dir="rtl"`. After adding a shadcn component, replace any physical left/right classes with logical ones and check icons that should mirror (arrows, chevrons).
- Dates: API sends and receives ISO dates (`2026-09-17`) and UTC timestamps. Display with `Intl.DateTimeFormat('fa-IR', ...)`, which uses the Persian calendar. Jalali ranges such as "this month" are computed in the frontend and sent as Gregorian dates.
- A date is **chosen** in three dropdowns (day, month, year) in `components/FormField.tsx`: `BirthDateField` for a birth date, `JalaliDateField` for a date entered on a form (cheque, instalment, expense); both are thin wrappers over one `DropdownDateField` that differ only in the years offered and the clear button. Each box is the file's own `Picker` (a select-only combobox), not a native `<select>`, so its list opens short and scrolls. The field holds the ISO value and shows Jalali; `jalaliToIso`/`jalaliPartsOf` in `format.ts` do the conversion with `date-fns-jalali`, and every `Date` they build is at **noon**, because Iran changed its clocks at midnight through the years birth dates fall in. In tests, `test/jalaliDate.ts` chooses a date (`chooseDate`) and reads one back (`dateShown`).
- **A filter's date is the exception** (history, expenses, cafe orders, the dashboard's range): `JalaliCalendarField` in the same file, a `react-multi-date-picker` calendar under this app's own input, so the field keeps its label and `aria-describedby` wiring and takes a typed date too (`toIsoDate`, `withDateSlashes`, `toJalaliInput` in `format.ts`).
- Numbers and money: `Intl.NumberFormat('fa-IR')`. Inputs convert Persian and Arabic digits to English digits before validation.
- Text: normalize Arabic ي and ك to Persian ی and ک on input and before search.
- Server state lives in TanStack Query. No global state library.
- The access token is kept in memory only. The refresh token is an HttpOnly cookie handled by the browser.
- Auth lives in `features/auth/`: `session.ts` holds the access token in a module (read with `useSessionState`),
  `lib/api/authFetch.ts` adds the bearer token to every `api` call and, on a 401, runs one shared refresh and retries
  once. `restoreSession()` in `main.tsx` turns the refresh cookie back into a session after a reload.
- Pages are loaded when first opened (`lazyPage` in `app/router.tsx`); only the login page and the locker board come
  with the app. A release replaces the hashed files, so a tab opened earlier can ask for one that is gone:
  `lib/staleChunkReload.ts` reloads the page once on Vite's `vite:preloadError`. A new page goes through `lazyPage`.
  Opened straight from the address bar, a lazy page shows the `hydrateFallbackElement` («در حال بارگذاری…») until its
  file arrives. The jsdom tests are written for pages that render at once, so `test/renderApp.tsx` loads every lazy
  route before the tests and renders the same elements synchronously; the real lazy loading is covered by `npm run e2e`.
- Route guards: `RequireAuth` (signed in; users with a temporary password are sent to change-password) and
  `RequireRole` (for Owner-only pages). The navigation in `AppShell` lists only items the user's roles allow. The API
  enforces all of this again; the guards only avoid showing screens that would fail.
- Forms: React Hook Form with Zod schemas through `lib/forms.ts` (`zodResolver`, `applyServerErrors`). Server field
  errors land under their field; a code can be routed to a field (`Auth.CurrentPasswordIncorrect` → current password).
- Every API error code has a Persian message in `lib/errors.ts`. `ErrorCatalogTests` (.NET) collects every code the API
  defines by reflection and fails when one is missing there.
- List state lives in the URL (`/?q=علی&page=2`, `/members?status=inactive`), read with `useSearchParams`, so reload,
  back and a shared link return to the same results. Typing updates the URL with `replace`; paging and filters push.
- Search boxes debounce the call (`lib/useDebouncedCallback.ts`) in the change handler, not a value in an effect.
- Query keys start with the feature (`["members", "list", filter]`, `["members", "detail", id]`). A mutation writes
  the server's answer into the detail entry and invalidates the lists.
- A form fed by the server is keyed by the entity's `version`, so fresh data rebuilds it with the new values.
- Money goes to the API as a decimal string (`"price": "1500000.50"`), never a JS number: the allowed range has more
  digits than a float holds exactly, and ASP.NET reads a JSON string into `decimal` directly. Number inputs stay text
  in the form, are validated after digit normalization, and are converted only when sent (`features/plans/schemas.ts`).
- Phone numbers and other LTR runs inside RTL text are wrapped in `dir="ltr"`, or their digit groups display reversed.
- Charts (Recharts, task 9.3) are SVG, and SVG reads `text-anchor` against the text's direction: inside the RTL page
  every tick and label slides over the bars. A Recharts chart sits in a `dir="ltr"` box and is turned to read right to
  left by its axes (`reversed`, `orientation="right"`); each label goes through `svgText` (a leading RIGHT-TO-LEFT
  MARK) so «۶ میلیون» keeps its word order. A plain list of named bars is HTML (`BarListChart`), not Recharts: no
  axis, no hover, and the browser lays out RTL text by itself. Chart colours are the `--chart-*` tokens in
  `index.css`, checked together for colour-blind readers in both themes. jsdom has no `ResizeObserver`, which
  `responsive` charts need; `test/setup.ts` supplies an empty one.

## Gotchas
- `postgres:18` image: mount the volume at `/var/lib/postgresql`, not `/var/lib/postgresql/data`.
- Npgsql `timestamptz`: use `DateTimeOffset` with offset zero (or `DateTime` with `Kind = Utc`). Non-UTC values throw.
- `xmin` concurrency: a `uint Version` property configured with `.IsRowVersion()`.
- A lock for something with no row yet (the first code for a phone): `IAppDbContext.LockPhoneAsync`, a transaction-scoped Postgres advisory lock (`pg_advisory_xact_lock`). Call it inside a transaction; outside one it is released at once.
- One lock for a whole small area: `IAppDbContext.LockCoachingAsync` (15.4), the same kind of advisory lock for every change to trainer requests and links, the Owner's «توقف» included. Take it first in the transaction and read after it.
- Do not use `MapIdentityApi()`: it adds a register endpoint and uses its own token format.
- Migrations are never applied automatically at app startup in production. Use an EF migration bundle during deployment.
- A consequence of that, and the one that actually bites: after pulling changes, run
  `dotnet ef database update` before running the app. Nothing applies migrations for you, and the app starts
  perfectly happily against an old schema — the first symptom is an unexplained 500 on whatever screen writes
  to the changed table (a dropped column that is still `NOT NULL`, a new column that does not exist yet), which
  looks like a code bug and is not. `/health` now reports this as `Unhealthy` and names the missing migrations
  (`PendingMigrationsHealthCheck`), so the Persian status page answers the question before anyone has to guess.
- The production runtime image must carry both ICU and tzdata. `InvariantGlobalization=false` (Directory.Build.props)
  needs ICU to format Persian dates and digits, and `Gym:TimeZone = Asia/Tehran` needs tzdata to resolve at all.
  The Debian-based `mcr.microsoft.com/dotnet/aspnet` image carries both; an Alpine variant needs `icu-libs` and
  `tzdata` installed explicitly. The startup validation of `Gym:TimeZone` is the check — an image missing either
  fails to start rather than serving wrong dates quietly.
- `react-multi-date-picker` ships CommonJS only and puts its component on `exports.default`. Vite
  pre-bundles it and gives a **default import the whole module object**, so rendering it directly
  fails in the browser with "Element type is invalid … got: object" — while Vitest's own interop
  hands back the component and every jsdom test passes. `FormField.tsx` imports `Calendar` and
  `DateObject` by name, never the default export. Its calendar and locale modules need no
  unwrapping: they are plain `module.exports` objects. The wider lesson: a green Vitest run does not
  prove a CJS dependency renders in a browser.
- Testcontainers needs Docker running, locally and in CI.
- Production images: both Dockerfiles use the **repository root** as their build context (`docker-compose.prod.yml` sets it),
  because the solution shares `Directory.*.props` and `global.json` and Caddy's image needs `deploy/Caddyfile`. Building from
  inside `src/Gym.Api` or `web/` fails on a missing file. `global.json` pins SDK 10.0.401 with `latestPatch`, so a
  `sdk:10.0` tag older than that patch would refuse to build; pin the tag if it ever does.
- In the production stack `/health` is the gate for start-up order: the API is healthy only when the database answers
  and no migration is pending, and Caddy starts only after the API is healthy. Migrate first, then start the API.
- `/hangfire`, `/openapi` and `/scalar` exist only in Development. In production Caddy sends those paths to the SPA, so
  they answer 200 with the app's `index.html`, not with the tool. That is expected, not a leak.
- The API logs a Data Protection warning in the container (keys stored in an ephemeral directory). Nothing here uses
  protected payloads that must survive a restart (tokens are JWTs and hashed refresh tokens), so it is harmless today.
  Revisit it if a feature ever depends on `IDataProtector`.
- Postgres's JIT compiler is off for the app's connections (`-c jit=off` in `BuildConnectionString`). It compiles a
  query when the planner's cost estimate is high, and the debt queries' correlated sub-selects are estimated high:
  410 ms of compiling for a query that ran in 60 ms (task 11.3). In `psql` JIT is still on, so a plan read there
  can show a `JIT:` section the app never pays for.
- Hangfire's default is 20 workers and each holds a Postgres connection. `WorkerCount = 2` in `HangfireSetup` keeps the
  production database's `max_connections=50` for the API's own pool.
- The .NET 10 SDK no longer runs Microsoft.Testing.Platform tests through VSTest. xunit.v3 hosts its own runner, so test projects set `OutputType=Exe` and `TestingPlatformDotnetTestSupport=true`, `global.json` carries `"test": { "runner": "Microsoft.Testing.Platform" }`, and neither `Microsoft.NET.Test.Sdk` nor `xunit.runner.visualstudio` is referenced. Without the `global.json` opt-in, `dotnet test` fails with "Testing with VSTest target is no longer supported".
- Font files and scripts are self-hosted in the build, never loaded from a public CDN.
- `UseSnakeCaseNamingConvention()` also rewrites EF's own `__EFMigrationsHistory` columns to `migration_id` and `product_version`. The table name keeps its original casing, so querying it by hand needs `SELECT migration_id ... FROM "__EFMigrationsHistory"`.
- A backfill that hands out one fresh id per group needs the groups in a `WITH g AS MATERIALIZED (...)` CTE. With `gen_random_uuid()` in a plain `UPDATE ... FROM (subquery)`, Postgres may rescan the subquery for every row it joins and call the function each time, so every row gets its own id (task 6.5.26). After any backfill, count the result on a local copy of real-looking data before it goes near the server.
- While a `dotnet run` of the API is up, it locks `src/Gym.Api/bin/Debug`, and a Debug build (or `dotnet ef`) fails to copy the DLLs. Rather than stopping someone's running API, build and test with `-c Release` (`dotnet ef ... --configuration Release`).
- The `dotnet ef` tool is a global tool with its own version; it must be at least as new as the EF Core packages, otherwise design-time commands fail. `dotnet tool update --global dotnet-ef`.
- `dotnet ef` reads `src/Gym.Api/Properties/launchSettings.json`. Without an `ASPNETCORE_ENVIRONMENT=Development` profile there, design-time commands run as Production and never load `appsettings.Development.json` or user-secrets.
- Local ports are 5134 (http) and 5135 (https). The https port used to be 7134, until `dotnet run` failed with
  `SocketException (10013)`: Hyper-V, WSL and Docker Desktop (the `winnat` service) reserve TCP ranges that change
  on reboot, and 7071–7170 had swallowed it. `netsh interface ipv4 show excludedportrange protocol=tcp` lists the
  reserved ranges; `net stop winnat` then `net start winnat` (as Administrator) releases them.
- Serilog sinks in `appsettings*.json` are keyed objects (`"WriteTo": { "Console": {...} }`), not JSON arrays. Configuration files merge by key and arrays merge by index, so an array would make `appsettings.Development.json` able to add a sink only by counting entries in the base file.
- Serilog sinks default to the machine's culture. This project runs with `InvariantGlobalization=false` so the app can format Persian dates, so every sink passes `formatProvider` explicitly (`System.Globalization.CultureInfo::InvariantCulture` in configuration) — otherwise a machine set to `fa-IR` writes log timestamps in Persian digits and no log query matches them.
- `HttpResponseFeature.OnStarting` is a no-op on a plain `DefaultHttpContext`, so a middleware test that asserts on a deferred response header passes whether or not the middleware did anything. Tests use `RecordingResponseFeature` and fire the callbacks explicitly.
- A switch expression over an enum still needs a default arm: C# allows any underlying value, so covering every
  declared member silences CS8509 but raises CS8524. `ResultExtensions` throws in the default arm and a test walks
  `Enum.GetValues<ErrorType>()`, because with warnings-as-errors the alternative is an unbuildable file.
- CA1716 rejects type names that are keywords in another .NET language (`Error` is one in VB). Disabled in
  `.editorconfig` with a rationale: this is a C# application, not a published library.
- `AddProblemDetails()` already adds a `traceId` extension holding the whole W3C traceparent. The API adds
  `correlationId` as well, holding just the trace id — the same string `X-Correlation-Id` returns, which is what a
  user can actually read off a screen and quote.
- `dotnet test` needs Docker running from task 0.6 on, locally and in CI. The container is Testcontainers'
  own throwaway `postgres:18` on a random port, never the `gym-postgres` container from docker-compose.yml,
  so a test run cannot touch development data. Testcontainers also starts a `ryuk` reaper container that
  removes the rest if the test process is killed; it exits on its own shortly after the run.
- `WebApplicationFactory` cannot override configuration that `Program.cs` reads **before** `builder.Build()`.
  With minimal hosting, `AddInfrastructure(builder.Configuration)` has already run by the time the factory's
  `ConfigureAppConfiguration` delta is applied, so the app starts with no connection string at all. Pass such
  values as environment variables (`ConnectionStrings__Postgres`) before the factory is constructed — which is
  also how production supplies them.
- A **deferred** constraint is checked at `COMMIT`, and its error comes from the commit as a bare
  `PostgresException`, not wrapped in `DbUpdateException`. Deferred by default, the subscription exclusion
  constraint also made parallel inserts deadlock at commit (40P01), each waiting for the other's row. It is
  `DEFERRABLE INITIALLY IMMEDIATE`; a transaction that must pass through a moment of overlap runs
  `SET CONSTRAINTS ex_subscriptions_no_overlap DEFERRED` and handles the error at `CommitAsync`.
- `ON DELETE RESTRICT` reports SQLSTATE 23001 (`restrict_violation`), not 23503 (`foreign_key_violation`).
- `Respawner.CreateAsync` throws "No tables found" against a schema whose only table is the ignored
  `__EFMigrationsHistory`. The fixture builds it lazily for that reason. Since task 1.1 there are always
  tables, so this only matters if the model is ever emptied again.
- Respawn also empties the Identity `roles` table. Tests that need the Owner and Staff roles get them by
  running `IdentitySeeder.SeedOwnerAsync`, not by assuming they survive from the migration.
- Respawn empties migration-seeded (`HasData`) tables too. `DatabaseFixture.ResetAsync` puts the expense
  categories and the 72 lockers back after every reset from `ExpenseCategorySeed` and `LockerSeed`, the lists
  the migrations were generated from. A new `HasData` table needs a line in `RestoreSeedDataAsync`, or every
  test sees it empty.
- Check-in needs a locker since 6.5.5. A test that is not about lockers uses `TestLockers.CheckInAsync`, which
  takes the lowest free locker from `GET /api/lockers` the way the desk would; a test about lockers names one
  (`lockerNumber: 12`). `TestLockers.TakeOutOfServiceAllButAsync` gets to "every locker full" without 72 check-ins.
- A rowversion test that needs a stale read makes one on purpose (load in one `AppDbContext`, change the row
  through the API, save the stale copy and expect `DbUpdateConcurrencyException`). Two parallel requests
  cannot prove it: both "succeed" whether the token works or not.
- `HasData` on an entity with private setters takes anonymous objects whose property names match the entity's,
  and every required column (the base `CreatedAt` included) needs a value. Leave the `xmin` version out.
- Respawn deletes rows, not tables, so `__EFMigrationsHistory` must be in `TablesToIgnore` — otherwise the
  next run finds a fully migrated database that believes it has never been migrated.
- Partial unique indexes: `HasIndex(...).IsUnique().HasFilter("checked_out_at IS NULL")`. The filter uses snake_case column names.
- The shadcn CLI reads the `@/` alias from the **root** `web/tsconfig.json`, not `tsconfig.app.json`. Without `paths` there, `npx shadcn add` writes into a literal `web/@/` folder and installs an unrelated npm package named `cn`. It also imports Slot from the all-in-one `radix-ui` package; this project uses `@radix-ui/react-slot`, so fix that import after adding a component.
- `/health` is mapped at the API root, not under `/api`, and is not in the OpenAPI document. The Vite proxy has a separate rule for it and the frontend reads it with plain `fetch`. An unhealthy server answers 503 with the body `Unhealthy`, which is a report, not a failed request.
- Write invisible and look-alike characters (ZWNJ, Arabic ي/ك) as `\u` escapes in source. ESLint rejects literal ones (`no-irregular-whitespace`), and a ZWJ inside a regex character class trips `no-misleading-character-class` even when escaped, so use an alternation there.
- `IdentityDbContext.OnModelCreating` names the Identity tables `AspNetUsers`, `AspNetRoles` and so on.
  `AppDbContext` calls `base.OnModelCreating` first and applies our configurations after it, otherwise
  `ToTable("users")` is silently overwritten. Identity's own index names (`UserNameIndex`, `RoleNameIndex`,
  `EmailIndex`) are explicit, so the snake_case convention leaves them as they are.
- Identity reports failures as an `IdentityResult`, not an exception. Always check `Succeeded`.
  `UserManager.CreateAsync` and `AddToRoleAsync` each save separately, so wrap them in a transaction when
  both must happen together.
- The Owner seeder runs in `Program.cs` after `builder.Build()`, which `WebApplicationFactory` reaches before
  the test fixture migrates. That is why the seeder checks `Seed:*` configuration before any database
  call, and why the Testing environment has no `Seed` section.
- Every endpoint needs an authenticated user unless it says `.AllowAnonymous()`: `AddJwtAuthentication` sets a
  fallback authorization policy, so an endpoint that forgets its policy fails closed (401), not open. `/health`,
  login and the dev-only OpenAPI/Scalar routes are anonymous on purpose.
- JWT validation uses `ClockSkew = TimeSpan.Zero`. The default five minutes would make a 15-minute token live 20.
  `MapInboundClaims = false` keeps the claim names `sub` and `role` instead of long XML-namespace URIs.
- `Jwt:SigningKey` is a secret of at least 32 bytes. Locally: `dotnet user-secrets set "Jwt:SigningKey" "<random>"
  --project src/Gym.Api`. In production: `Jwt__SigningKey`. The API refuses to start without it.
- The login rate limit partitions by `RemoteIpAddress`, and so does the audit log's IP. Behind Caddy that is Caddy's
  address for every request, so `ForwardedHeadersConfiguration` rewrites it from `X-Forwarded-For`, but only for a
  request that comes from `ForwardedHeaders:TrustedNetwork` (the Compose subnet, pinned in `docker-compose.prod.yml`).
  Unset, as in development and the tests, the middleware is not added at all. A sender outside the network cannot
  choose its own address: its header is ignored (`ForwardedHeadersTests`). Keep the subnet in the compose file and
  the setting in step. Behind Docker Desktop the client shows up as the network gateway (`172.28.0.1`); on a Linux
  server it is the real address.
- A **migration bundle boots the application host**, like `dotnet ef` does, to find the `DbContext`. So the `migrate`
  service needs the API's whole configuration (database password, `Jwt__SigningKey`), not just a connection string,
  and fails on the same missing setting the API would. `docker-compose.prod.yml` shares one `x-api-environment` block
  between the two. The bundle is about 140 MB. (It printed a harmless "Cannot load library libgssapi_krb5.so.2" until
  task 11.3 turned GSS encryption off in `BuildConnectionString`.)
- A rollback (`deploy/server.sh rollback`) changes the running code, never the database. A release whose migration is
  not compatible with the previous code cannot be rolled back by the script; that case is a restore from backup.
  Prefer migrations that add before they remove, so one release of overlap is safe.
- `deploy/backup.sh` sets `-E` (`set -Eeuo pipefail`), not just `-e`. Bash does **not** inherit an `ERR` trap into
  functions without it, and the failing command inside `restore` is `db()`, a function — so without `-E` the trap that
  tells the operator where the `pre-restore-*` dump is never fires. `restore` uses two traps, one per phase: while the
  database is being replaced the answer is "restore the safety dump", and after the data is in it is "the app did not
  come back up, run `up -d`". Proven by breaking `efbundle` mid-restore.
- A `ls glob | ...` pipeline under `pipefail` fails when the glob matches nothing, because the literal pattern reaches
  `ls`. `rotate()` wraps it in `{ ... || true; }`.
- `/opt/gym/.env` must be **owned by the user the deploy ssh's in as**, mode 600. Docker Compose reads it as that user
  and `server.sh` rewrites its `TAG` line with `sed -i`, so a root-owned file fails half-way through a release. GNU
  `sed -i` does preserve the mode when the user owns the file. `check_env_file` tests that group and other have no
  permissions (600 and 400 both pass) and that the file is readable and writable, and prints the `chown` to run.
- `server.sh` records `.previous_tag` only **after** the migration succeeds. Writing it earlier meant a release that
  died on its migration left `.previous_tag` naming the version still running, so a later rollback was a no-op.
- The Compose subnet is `${GYM_SUBNET}` and feeds both the network and `ForwardedHeaders__TrustedNetwork`, so the two
  cannot drift and a server whose Docker already uses that range is a one-line change in `.env`.
- The rehearsal of `deploy/` on a development machine needs stand-ins for `ssh`, `scp` and `stat -c %a` (NTFS cannot
  hold mode 600). The scripts themselves are unchanged by that, but the real ssh transfer is only proven on a server.
- Backups: `deploy/backup.sh run` dumps with `pg_dump -Fc` through `docker compose exec` inside the Postgres container,
  where local connections need no password, so no secret is on a command line. A dump is written as
  `.gym-*.dump.partial` and renamed only after `pg_restore --list` can read it, so a half-written or unreadable file is
  never mistaken for a backup and the pull script never matches it. Rotation removes only `gym-*.dump`; the
  `pre-restore-*.dump` safety copies and `backup.log` are left alone.
- `backup.sh restore` drops and recreates the database, so the window between `DROP` and the end of `pg_restore` is the
  dangerous one: if it fails, the database is partial and the `pre-restore-*.dump` it took first holds what was there.
  It refuses to run without `--yes`, and it runs the migration bundle afterwards because a dump from before a release
  lacks that release's migrations (`/health` would otherwise stay unhealthy and Caddy would not start).
- `pull-backup.ps1` compares the downloaded size with the server's before it renames the file, treats a newest backup
  older than 36 hours as a failure (the nightly job has stopped), and returns exit code 2 when only the flash drive is
  missing. It must run under Windows PowerShell 5.1, the version on the gym's computer: no `&&`, no `?:`.
- `cygpath`, `stat -c` and `chmod` behave differently under Git Bash on NTFS. The bash scripts are for the Linux
  server; a rehearsal on Windows runs them through Git Bash with the same caveats noted above for `server.sh`.
- **Caddy and Kestrel read an encoded slash differently.** Caddy matches a path decoded and cleaned of `..`, and
  forwards it as sent; Kestrel keeps `%2F` encoded and then removes `..` segments. So
  `/api/site/shop/a%2fb%2fc/../../../auth/login` is the shop's path to Caddy and the staff login to the API, and a
  host's `handle /api/site/shop/*` would not keep it to the shop. `EncodedSlashMiddleware` (right after the
  correlation id) answers 400 `General.InvalidPath` to any path whose raw target holds `%2F` or `%5C`; the query
  string is not looked at. Browsers and Playwright's `request` clean the path before sending, so the e2e proves it
  with a raw `node:https` request (`rawStatus` in `shopAdmin.spec.ts`).
- The integration test host raises both rate limits (`RateLimiting__Login__PermitLimit` and
  `RateLimiting__Session__PermitLimit`, the second for refresh and logout), because every test client shares one
  address. A test that needs different settings uses `DatabaseFixture.CreateClient(settings)`,
  which builds a separate host with its own singletons.
- The panel's Content-Security-Policy lives in `deploy/Caddyfile`, so only production sends it: an inline
  `<script>` or `onclick=` in `web/index.html` works in development and the tests, and is blocked on the server.
  Scripts are files (`web/public/theme-init.js`); `ContentSecurityPolicyTests` reads both files and fails on
  either. `style-src` keeps `'unsafe-inline'` because Radix's dialog injects a `<style>` tag to lock scrolling.
  A new third-party origin (a CDN, a font host, an analytics script) needs its own entry in the policy, and is a
  question for the developer first.
- Identity's `UserManager` methods take no `CancellationToken`. Check the token once before starting the work.
- The refresh token cookie is `Secure`, `HttpOnly`, `SameSite=Strict`, `Path=/api/auth`, written only through
  `Gym.Api/Common/RefreshTokenCookie`. Clearing a cookie needs the same name and path it was set with. In development
  the Vite proxy makes the API same-origin, so the browser sends the cookie; `http://localhost` counts as secure.
- The trusted-device cookie (`gym_device`, `Gym.Api/Common/TrustedDeviceCookie`) has the same attributes and path,
  and is written only by a successful login. Unlike the refresh cookie, a failed login never clears it. Lockout has
  two counters (ADR 0004): `users.access_failed_count`/`lockout_end` for untrusted devices and
  `trusted_devices.failed_attempts`/`locked_until` per trusted device; both are incremented with one SQL `UPDATE`
  (`UserAuthenticator`), and `Identity/Lockouts.ClearAsync` is the one place that clears both.
- The integration test client does not keep cookies (`HandleCookies = false`): a cookie jar drops `Secure` cookies
  over the test server's plain HTTP. Tests read `Set-Cookie` and send `Cookie` themselves (`Auth/RefreshCookies.cs`,
  `Auth/DeviceCookies.cs`).
- `dotnet Gym.Api.dll admin …` (`Gym.Api/Admin/AdminConsole`) builds the host but never starts it: no Kestrel, no
  Hangfire server, no seeding. `WebApplication.CreateBuilder(args)` ignores the bare words, so they reach only the
  console. Account commands have no HTTP endpoint on purpose; `deploy/server.sh` wraps them.
- `IAppDbContext` exposes `ChangeTracker` for one reason: after a `DbUpdateConcurrencyException` the tracked entities
  hold values that never reached the database, and `ChangeTracker.Clear()` lets the handler load fresh rows in the
  same request (`RefreshHandler`).
- Expired and revoked `refresh_tokens` rows are never deleted by the app yet. A cleanup job belongs with Hangfire.
- Authorization policies live in `Gym.Api/Authorization/Policies.cs`: `OwnerOnly`, `StaffOrOwner`,
  `PasswordChangeAllowed`, and for the online shop (ADR 0011) `ShopAdmin` (the shop admin: every change to the shop),
  `ShopOrOwner` (reading the shop) and `OwnerStaffOrShop` (`/api/auth/me` only). Each names its roles; the fallback
  names Owner and Staff, so an endpoint that forgot its policy still refuses a shop admin, and `ShopAdminTests` calls
  every gym endpoint with a shop-admin token. Every policy except `PasswordChangeAllowed` includes
  `PasswordChangedRequirement` (the forced password change gate), and so does the fallback. `EndpointAuthorizationTests` fails if an endpoint declares neither a
  policy nor `AllowAnonymous()`.
- Authorization failures are ProblemDetails too (`ProblemDetailsAuthorizationResultHandler`): 401 `Auth.Unauthenticated`,
  403 `Auth.PasswordChangeRequired` when the gate failed, 403 `Auth.Forbidden` otherwise.
- `ICurrentUser` (Application) is implemented in Gym.Api from the `sub` claim through `IHttpContextAccessor`. It is a
  singleton so the singleton audit interceptor can use it; the accessor resolves the current request on every call.
  Code that builds the lower layers without the Api host (tests) must register its own `ICurrentUser`.
  `ICurrentUser.IsOwner` is for a rule that reads differently per role inside an endpoint both roles call (Staff
  see only the last few days of payments, `PaymentHistoryWindow`); a whole endpoint is still guarded by a policy.
- A list that says who recorded each row gets the names from `IUserNames` (Application; Infrastructure reads
  `users.full_name`), one call per page, never one per row. Application still never sees the Identity `User`
  (ADR 0002).
- An enum in an `[AsParameters]` query record (`ListPaymentsQuery.Method`) binds from its name (`?method=Cash`), and
  the OpenAPI document points it at the same string-enum schema the responses use, so the generated types are the
  usual string unions. A number binds too (`?method=7`), so the validator adds `IsInEnum()`. The document keeps the
  first schema it meets: map the endpoint after one that *answers* with the enum, or the generated type is a number
  (`GET /api/sms/broadcasts/audience`).
- `AuditableEntityInterceptorTests` drive the interceptor without a database. To test a *modified* entity, start from
  `AddAndSaveAsync`, which accepts the changes; otherwise the entity is still `Added` and gets insert stamps again.
- A use case that saves through both `UserManager` and `IAppDbContext` wraps them in `IAppDbContext.BeginTransactionAsync`;
  both use the same scoped context. Anything that must survive a rollback, like a failed password attempt, happens before
  the transaction starts.
- Paged lists return `PagedResponse<T>` (`Items`, `Page`, `PageSize`, `TotalCount`) and validate their query with
  `PagingRules.ValidPage()` / `ValidPageSize()`. Query-string records bind with `[AsParameters]`, and
  `ValidationFilter<T>` validates them like a body.
- Endpoints that share a policy put it on the `MapGroup` (`StaffEndpoints`), so a new endpoint in the group cannot be
  added without it.
- User names and passwords have one rule each (`UserNamePolicy` in Application, `PasswordPolicy` in Domain), used by
  both the FluentValidation rules (`PasswordRules.ValidNewPassword`) and Identity (`PasswordPolicyValidator`), so the
  form and the database agree. A refusal from Identity keeps the policy's own error code (`PolicyError`). The web app
  mirrors every rule but the blocklist in `web/src/features/auth/password.ts`; change both together.
- The password blocklist is `src/Gym.Domain/Auth/CommonPasswords.txt`, an embedded resource generated from SecLists
  (its header says how). Regenerate it rather than editing it by hand, and never read it into a review: it is data.
- Two `SaveChangesInterceptor`s run in order: `AuditableEntityInterceptor` stamps the audit fields, then
  `AuditLogInterceptor` adds an `AuditLog` row per changed entity in the same save. Sensitive and noisy properties are
  excluded by name in `AuditLogInterceptor.ExcludedProperties`; a new secret column must use one of those names or be
  added there.
- `audit_logs` is append-only through a trigger created with `migrationBuilder.Sql` in the `AddAuditLog` migration. EF
  has no model API for triggers, so it is not in the snapshot: a later migration will not see it, and dropping or
  renaming the table must handle the trigger by hand.
- Application reads the log through `IAppDbContext.AuditLogs`, an untracked `IQueryable<AuditLog>` (task 11.1), never a
  `DbSet`: nothing outside the interceptor can add to it. The audit screen's Persian names for every entity and field
  are in `web/src/features/audit/auditFields.json`; `AuditFieldLabelsTests` compares that file with the EF Core model,
  so a new entity or property needs a label there (or `"format": "hidden"`).
- Respawn empties tables with `TRUNCATE`, which row-level triggers ignore, so the append-only trigger does not break the
  test reset. `AuditLogTests.Reset_BetweenTests_EmptiesTheAuditLogDespiteTheTrigger` guards that.
- The audit log records keys generated in C#. An entity with a database-generated key makes `AuditLogInterceptor` throw
  instead of recording a placeholder id; give such an entity a client-generated key.
- `openapi-fetch` is created with `baseUrl: window.location.origin`, not `"/"`: outside a browser (Vitest) the `Request`
  constructor rejects relative URLs.
- Frontend tests stub `fetch` with `test/mockApi.ts`, a router keyed by `"METHOD /path"`. Everything above fetch
  (openapi-fetch, `authFetch`, TanStack Query, React Router) runs for real. `renderApp(url, { session })` starts signed in
  or out; `test/setup.ts` resets the session store after each test because it lives outside React.
- `[AsParameters]` query records name their OpenAPI parameters after the C# record (`Page`, `PageSize`); the frontend
  uses those names so the generated types check them.
- shadcn's `CardTitle` is a `div`. A card title that is the page's title gets `role="heading"` and an `aria-level`.
- Editing tools and shells can turn a `\u064A` escape into the real character. To keep a `\u` escape in a source file,
  write it with a script that builds the backslash explicitly (Python `chr(92)`), then check the bytes.
- Git Bash on Windows can mangle Persian command-line arguments on their way to `curl` (they arrive as `?`). Send
  Persian request bodies from a UTF-8 file with `--data-binary @file`.
- Failed-login counting is one atomic SQL UPDATE (`UserAuthenticator.RecordFailedAttemptAsync`), not Identity's
  `AccessFailedAsync`, which reads, adds in C# and saves with a concurrency check: parallel wrong passwords all counted
  once and the rest answered 500. The update leaves `ConcurrencyStamp` alone, and as a bulk update it bypasses the
  change tracker and the audit interceptor. Code that already holds the tracked `User` sees stale counter values.
- Identity `UpdateAsync` returns `ConcurrencyFailure` instead of throwing. Staff actions map it to 409
  `Staff.ChangedConcurrently`; anything else from Identity is unexpected and throws.
- `RefreshHandler` retries a family revocation after `DbUpdateConcurrencyException` (clearing the tracker each time), so a
  reuse racing with a rotation still revokes the family and never answers 500.
- `authFetch` refreshes only on a 401 whose code is `Auth.Unauthenticated` (the token was rejected). Other 401s come from
  handlers with a valid token; `Auth.UserInactive` signs the tab out. Refresh runs under the Web Lock `gym-refresh`, so
  tabs sharing the cookie refresh one at a time, and a refresh that returns another user's token signs the tab out.
- `clearCacheWhenUserChanges` (in `app/queryClient.ts`) empties the TanStack Query cache on every sign-out and whenever
  the token's `sub` changes, not only on the logout button.
- Persian text rules (§13) live once on the backend, in `Gym.Domain/Common/Text/PersianText` (`Normalize`,
  `NormalizeDigits`); the frontend's `lib/normalize.ts` mirrors them for input. Special characters in C# are written as
  numeric code points (`(char)0x064A`), not `\u` escapes: the editing tools turn an escape into the invisible or
  look-alike character itself. Tests build such inputs from code points too.
- Phone numbers go through `IPhoneNormalizer` (Infrastructure: `LibPhoneNumberNormalizer`, region `Gym:PhoneDefaultRegion`
  = `IR`) before saving or searching, and are stored as E.164. A check constraint rejects anything else, so the unique
  index compares like with like.
- `AppDbContext.SaveChangesAsync` turns a Postgres unique violation (23505) into Application's `UniqueConstraintException`
  (a `DbUpdateException` naming the index). Handlers check for duplicates first for a friendly answer, then catch this
  for the race only the index can decide. Index names a handler reacts to are constants (`MemberConstraints`) shared
  with the configuration.
- Editable entities return their `Version` (`xmin`) and take it back on update. The handler refuses a mismatch
  (someone saved while the form was open), and `xmin` on save covers the moment between read and write.

- `UseSnakeCaseNamingConvention()` overwrites an index name given as the second argument of `HasIndex(…, "name")`
  (it produced `ix_members_phone_number1`). A second index on the same column needs `.HasDatabaseName(...)` too.
- Postgres `timestamptz` keeps microseconds; .NET ticks are 100 ns. A response built from the in-memory entity right
  after a save can carry a digit the stored value lost, so tests compare timestamps with a 1 µs tolerance.
- Tools can silently turn a `\u064A`-style escape into the character it names, in a heredoc or a script as well as
  in an editor. A script that must write the escape builds the backslash with `String.fromCharCode(92)`, and the
  result is checked by code point, since grep and the screen cannot tell ي from ی.
- React 19 builds `FormData` from a submitted form. In tests, `fireEvent.submit` must target the `<form>`
  (`getByRole("search")`), not an input inside it, or jsdom throws an unhandled error.
- SMS (Phase 10): `Sms:Provider` chooses the `ISmsSender` and the `ISmsAccount` (delivery and credit), all in
  `Infrastructure/Sms/SmsRegistration.AddSms`. `Fake` (the default when the setting is missing) only logs; an unknown
  name, or `Kavenegar` with no `Sms:Kavenegar:ApiKey` or no `Sms:Kavenegar:Sender` (the dedicated line's number,
  digits only), stops the app at startup. Kavenegar is called with `sms/send` (the whole text from the line):
  the templates of `verify/lookup` were refused, 1405/07/16. Outside Production the Kavenegar
  sender is wrapped in `AllowListSmsSender`, so only `Sms:AllowedReceptors` are really sent (none when empty);
  questions (`ISmsAccount`) are never held back. Kavenegar puts the API key in the request address, and
  IHttpClientFactory's own loggers write that address at Information, so the typed client calls `RemoveAllLoggers()`;
  `SmsSenderTests` fails if it is dropped. Tests reach Kavenegar only through `StubKavenegar`, an `HttpMessageHandler`
  set as the client's primary handler: no package, no network. "Did the request leave?" is
  `HttpRequestException.HttpRequestError`: name resolution, connection and TLS errors are a retry, anything after
  (`ResponseEnded`, a timeout's `TaskCanceledException`, a body that is not Kavenegar's JSON) is `Unknown`.
  The integration test host sets `Sms__Provider=Fake` itself, so a developer's own settings can never make a test run
  reach the provider. A message is a `notifications` row written
  as `Pending` **before** it is sent: its unique indexes stop a second run, or a second server, from writing (and so
  paying for) the same event twice. The text is written once, by `SmsText` in the Domain (the wording of
  `docs/sms-texts.md`, a long name or payee cut short by `SmsText.Fit`), and kept on the row, so a resend and the
  history use exactly what was written. The Owner's choices (each kind's switch, number and send time, the Owner's
  number) are the one
  `sms_settings` row (task 10.2), read through `SmsSettingsRow`; `SmsSettings.For(kind)` hands a kind's columns
  back as one `SmsKindSettings`. A `FluentValidation` validator found by the assembly scan must be buildable by DI:
  a child validator that takes the kind in its constructor broke startup, so the per-kind checks are `Custom` rules.
  The daily runs (task 10.3) are `SendDailySmsHandler`, one kind per call, run by `Jobs/DailySmsJob` as Hangfire
  recurring jobs `sms-<Kind>`. They are not scheduled at startup: `ISmsRunSchedule` (`HangfireSmsRunSchedule`)
  moves or removes them each time the settings page is saved, and Hangfire keeps them in its own tables.
  `[DisableConcurrentExecution]` locks on the method, so two kinds never run at once, and a `Pending` row found at
  the start of a run can only be left over from a stopped one. The integration test host replaces the schedule with
  `RecordingSmsRunSchedule`: its real Hangfire server would otherwise fire a test's run at its real time, in the middle
  of a later test. The receipt (task 10.9) is not a run: `SubscriptionReceipts` is called by the two payment
  handlers after their commit and hands the subscription to `ISubscriptionReceiptScheduler`
  (`HangfireSubscriptionReceiptScheduler`: `Enqueue`, or `Schedule` for 10:00), and `Jobs/SubscriptionReceiptJob`
  runs `SendSubscriptionReceiptHandler`, one receipt at a time. A failure to enqueue is logged, never a failed
  payment. The welcome (task 10.10) works the same way: `Welcomes` is called after the commit of a plan sale
  (`SubscriptionSeller.SellMembershipAsync` for assign and renew, `CheckInHandler` for a plan sold with a
  check-in), `IWelcomeScheduler` (`HangfireWelcomeScheduler`) hands the plan to `Jobs/WelcomeJob`, and
  `SendWelcomeHandler` sends it, one welcome at a time. The welcome back (task 10.20) too: `WelcomeBacks` is
  called after the commit of both check-ins (`CheckInHandler`, `CardioOnlyCheckInHandler`), `IWelcomeBackScheduler`
  (`HangfireWelcomeBackScheduler`, always `Schedule`, half an hour later) hands the check-in to `Jobs/WelcomeBackJob`, and
  `SendWelcomeBackHandler` checks it all again and sends it. All four senders record an outcome through `SmsRequest`.
  The test host swaps in the recording schedulers (`RecordingSmsJobSchedulers.cs`), and `admin seed-demo` its own
  `DemoSmsJobs`, which the seeder empties on its own clock. `Sms:MaxAttempts` and `Sms:RetryDelays` become the domain's `SmsRetrySchedule` (a singleton);
  the waits are `Task.Delay(delay, TimeProvider)`, so a test with `FakeTimeProvider` decides when they end. An
  options list must have no default in code: the configuration binder adds to a list rather than replacing it.
  Jalali dates on the server come from .NET's own `PersianCalendar`, behind `Domain/Common/JalaliCalendar`.
- The integration tests' clients never follow a redirect (`DatabaseFixture.ClientOptions`): the one from the bank
  leads to the app's address, and the test server would answer it as if it were the API.
- The test host runs a real Hangfire server, so the jobs `RecurringJobScheduler` adds at startup do run during a test. `online-payments-settle` skips a
  payment's first 2 minutes, so tests keep `started_at` at now and call the handler themselves on a
  `FakeTimeProvider` some minutes ahead (`SettleOnlinePaymentsTests`).
- Perl with `-CSD` decodes the files it edits but not its own script: Persian typed inside a `-e` program is written
  back double-encoded (`Ø¨Ø§...`). Put Persian replacement text in a file and splice it in, or use the Edit tool.
