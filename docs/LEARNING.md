# Learning Journal

Claude appends new concepts here after each task. Add your own notes and questions too.

Format:

## <task id> — <task name>
- **Concept:** one-sentence explanation
- **My notes:**

---

## 0.1 — Repository and solution skeleton

- **The dependency rule:** Clean Architecture is enforced by which project may reference which, so `Gym.Domain` has zero references and every arrow points inward — this is why an entity can never call EF Core.
- **`Directory.Build.props`:** MSBuild walks up from each `.csproj` and imports the nearest one, so `Nullable`, `ImplicitUsings` and `TreatWarningsAsErrors` are declared once and cannot drift per project.
- **Layered props files:** MSBuild imports only the *nearest* `Directory.Build.props`, so `tests/Directory.Build.props` must import the root one explicitly with `GetPathOfFileAbove` before adding its test-only settings.
- **Central Package Management:** `Directory.Packages.props` holds every version and `.csproj` files reference packages by name only, so two projects can never disagree on a version.
- **`global.json`:** pins the SDK band (`10.0.401` + `rollForward: latestPatch`) so this machine and CI compile with the same compiler instead of silently diverging.
- **Warnings as errors:** cheap on day one and expensive later, because a codebase with 200 tolerated warnings is one where nobody reads warnings at all.
- **Analyzer rules vs project conventions:** CA1707 forbids underscores in member names, which contradicts the mandated `Method_Scenario_ExpectedResult` test naming; the fix is to scope the rule off for `tests/**` in `.editorconfig`, not to rename the tests or silence the rule globally.
- **Architecture tests:** `Assembly.GetReferencedAssemblies()` turns the dependency rule into an executable assertion, so a forbidden reference fails the test run instead of surviving code review.
- **Trade-off behind those tests:** they read *compiled* references, so they are weak while assemblies are near-empty and get stronger as code lands; the airtight alternative (parsing `.csproj` files) is more brittle, and a dedicated library such as NetArchTest is not on the approved list.
- **Microsoft Testing Platform:** the .NET 10 SDK dropped the VSTest bridge, so xunit.v3 test projects are executables hosting their own runner and `global.json` opts `dotnet test` in with `"test": { "runner": "Microsoft.Testing.Platform" }`.
- **`.gitattributes` and `.editorconfig` must agree:** git on Windows converts to CRLF by default, which would silently contradict `end_of_line = lf`; `* text=auto eol=lf` settles it for both the repo and the working tree.
- **My notes:**

---

## 0.2 — Local infrastructure

- **Environment as code:** `docker-compose.yml` turns "install Postgres and Seq" into a file under version control, so a new machine, a teammate and CI all get byte-identical infrastructure instead of following a wiki page that drifted.
- **Running is not ready:** Postgres accepts TCP connections seconds before it will accept queries, so `healthcheck` exists to distinguish *started* from *usable*. Task 0.6 depends on this: Testcontainers waits for a readiness signal rather than sleeping a guessed number of seconds.
- **A health check can only use tools the image actually ships.** The Seq image has neither `curl` nor `wget`, and its bundled `seqcli` is broken, so the probe is a hand-written HTTP request through one of bash's `/dev/tcp` sockets. The trade-off against the simpler "is the port open" check: an open port only proves something bound it, while a `200 OK` on `/health` proves Seq is actually serving.
- **Named volumes outlive containers:** the container is disposable and the volume is not, which is what makes `docker compose down` safe and `down -v` the deliberate destructive one.
- **The `postgres:18` mount point:** this image keeps `PGDATA` in a versioned subdirectory, so the volume mounts at `/var/lib/postgresql`. Mounting `/var/lib/postgresql/data` — correct for older tags, and what most tutorials still show — leaves the real data directory inside the container's writable layer, so the data silently disappears on every recreate.
- **Splitting a connection string:** everything non-secret is committed in `appsettings.Development.json` and only the password lives in user-secrets, under a separate `Postgres:Password` key. A configuration *value* cannot have child keys, which is why the password gets its own key instead of being layered onto the connection string; `AddInfrastructure()` recombines them with `NpgsqlConnectionStringBuilder` in task 0.3.
- **User-secrets are a `UserSecretsId` plus a file outside the repository** (`%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json`). They are a development convenience and nothing more — production reads environment variables, because a developer's home directory is not a secret store.
- **Fail loudly on missing configuration:** compose's `${VAR:?message}` stops with that message instead of starting a database with an empty password. The trade-off is one extra setup step (`cp .env.example .env`) against never having a working credential committed by default — and defaults have a way of surviving into staging.
- **Guard tests for configuration:** the same value written in two files will eventually disagree, so `DevelopmentSettingsTests` reads the repository's own files and fails if `.env.example` and the connection string drift apart, or if a password ever appears in a committed file. It is a cheap executable version of a code-review rule nobody remembers to apply.
- **`dotnet test` forwards unknown arguments to the test application.** Under Microsoft Testing Platform there is no VSTest wrapper to absorb MSBuild-style flags, so `dotnet test --nologo` hands `--nologo` to the test app, which rejects it and reports "Zero tests ran" with exit code 5 — a build-succeeded, no-tests-found result that looks exactly like a discovery failure. Plain `dotnet test` works. The lesson generalises: when a runner reports zero tests but the test executable run directly passes, suspect the arguments before suspecting the packages.
- **My notes:**

---

## 0.3 — Persistence foundation

- **`IAppDbContext` is the seam, not a repository:** Application declares the contract and Infrastructure implements it, so the dependency arrow still points inward even though EF Core is doing the work. The trade-off for dropping `IRepository<T>`: Application references the EF Core *abstractions* (`DbSet<T>`, `SaveChangesAsync`) and gains full LINQ, but never references a provider — a wrapper around something that is already a repository and a unit of work would only have to re-expose LINQ to stay useful, and would cost a layer of indirection for nothing.
- **Why version 7 GUIDs:** a v4 GUID is random, so every insert lands at a random point in the primary key's B-tree and fragments it. `Guid.CreateVersion7()` puts a millisecond timestamp in the high bits, so ids sort by creation time and inserts append to the end of the index — the write pattern of an `int` identity, but generated in C# before the row is saved, which matters for assigning ids to related objects in one unit of work.
- **A `SaveChangesInterceptor` turns a convention into a guarantee:** forty use cases each remembering to set `UpdatedAt` is forty chances to forget. One interceptor underneath `SaveChanges` is zero. The general lesson: when a rule must hold for *every* write, put it below the write, not beside it.
- **Writing through the change tracker preserves encapsulation:** `entry.Property(e => e.CreatedAt).CurrentValue = now` reaches a **private** setter, because EF Core writes properties through its own accessors rather than through C# visibility. So the audit fields did not have to be made public for the interceptor's benefit, and CLAUDE.md's "entities have private setters" stays literally true.
- **Insert is not update:** `CreatedAt` is stamped only for `Added` entries and `UpdatedAt` only for `Modified` ones. Re-stamping `CreatedAt` on every save is the classic bug here — it passes a naive one-save test and silently destroys history in production, which is why there is a dedicated test for it.
- **One timestamp per save, not per row:** `GetUtcNow()` is called once and shared, so everything written in the same transaction agrees about when it happened.
- **snake_case as a convention, not a per-property attribute:** Postgres folds unquoted identifiers to lower case, so a `CreatedAt` column would have to be quoted forever. `UseSnakeCaseNamingConvention()` renames the whole model at once. Watch out: it also renames EF's own `__EFMigrationsHistory` columns.
- **An empty first migration is still worth having:** there are no entities yet, so `InitialCreate` creates only `__EFMigrationsHistory` — but it also fixes `AppDbContextModelSnapshot` as the baseline every later migration is diffed against, so task 1.1's Identity tables become a clean delta instead of one enormous first migration.
- **A health check should answer "can I do my job", not "am I running":** `AddDbContextCheck<AppDbContext>()` makes `/health` return `503 Unhealthy` when Postgres is unreachable. A process-only probe would let an orchestrator route traffic to an API that cannot serve a single request. Verified by stopping the container and watching the endpoint flip to 503 and back.
- **Design-time is a separate execution context:** `dotnet ef` builds and runs the startup project's host to find `AppDbContext`, and it reads `Properties/launchSettings.json` for environment variables. Without an `ASPNETCORE_ENVIRONMENT=Development` profile there, the migration commands run as Production and never see `appsettings.Development.json` or user-secrets. The global `dotnet-ef` tool also carries its own version and must be at least as new as the EF Core packages.
- **Fail loudly at startup, not at the first query:** `AddInfrastructure` throws with the exact `dotnet user-secrets set` command when no password is configured, instead of letting the first request die with a bare authentication error — the same reasoning as `${VAR:?message}` in `docker-compose.yml`.
- **You can test EF Core without a database:** building a model and tracking changes happen entirely in memory; a connection is opened only when a query or `SaveChanges` actually runs. So column naming, type mappings and the interceptor's behaviour are all testable with the *real Npgsql provider* and no Docker — which is not the same thing as the banned InMemory provider, whose whole problem is that it is a *different* provider with different semantics. Real database behaviour (constraints, concurrency, transactions) still needs Testcontainers, which arrives in task 0.6.
- **`FakeTimeProvider` is why `DateTime.UtcNow` is banned:** the interceptor's clock is injected, so a test can pin "created on 21 March" and "updated on 22 March" and assert exact values instead of asserting that something is "roughly now".
- **My notes:**

---

## 0.4 — API plumbing

- **Structured logging is not string logging:** `logger.LogInformation("Member {MemberId} checked in", id)` sends Seq a *property* called `MemberId`, not a sentence. That is why the request log line arrives with `RequestPath`, `StatusCode` and `CorrelationId` as queryable fields — and why Seq is in `docker-compose.yml` instead of a text file. Grep can find a string; only properties can answer "every 5xx for this member last week".
- **A correlation id reassembles a story from scattered lines:** one request produces log events from several layers, and without a shared id they are unrelated rows. ASP.NET Core already starts a W3C `Activity` per request and adopts an inbound `traceparent`, so the middleware *returns* that id rather than inventing one — verified by sending `traceparent: 00-4bf92f…-…-01` and getting `X-Correlation-Id: 4bf92f…` back. Inventing a second id would mean carrying two names for one thing.
- **Deferred header writes:** headers cannot be set once the response has started, and the request you most want to look up is the one that threw. So the id is registered in an `OnStarting` callback *before* calling the next middleware, not assigned after it returns.
- **A bootstrap logger covers the gap before the host exists:** anything thrown while the host is being built — including task 0.3's missing-password check — would otherwise die with no log line at all, which is exactly when a log line is worth most. `CreateBootstrapLogger()` writes to the console until the configured logger replaces it, and `try/catch/finally` around `app.Run()` with `Log.CloseAndFlush()` stops the buffered Seq events from being dropped on an abrupt exit.
- **Logging has a budget:** `/health` polled every ten seconds is 8,640 events a day that say nothing. `GetLevel` drops health probes to `Debug` while keeping 5xx at `Error`. Deciding what *not* to log is part of setting logging up — otherwise the signal drowns and people stop reading Seq at all.
- **Configuration over code for levels and sinks:** they live in `appsettings.json`, so turning production up to Debug for an hour is a config change, not a rebuild and a redeploy. Only what configuration cannot express stays in C#.
- **Config files merge by key, arrays merge by index:** so Serilog sinks are written as a keyed object (`"WriteTo": { "Console": … }`) and `appsettings.Development.json` adds `"Seq"` by name. With an array, Development could only add a sink by counting the entries in the base file — and would silently overwrite one if the count ever changed.
- **Culture leaks into logs:** the analyser refused `WriteTo.Console()` without an `IFormatProvider` (CA1305), and it was right in a way that matters here — this project sets `InvariantGlobalization=false` so the app can format Persian dates, so a machine set to `fa-IR` would write log timestamps and numbers in Persian digits that no query would match. Persian formatting is the frontend's job; logs are for engineers. A warning-as-error caught a real bug rather than being noise.
- **Environment-gated middleware:** Scalar and a credentialed CORS policy are development conveniences that would be a hole in production, so they are behind `IsDevelopment()`. That turns "do not ship the API explorer" into a property of the code rather than a deployment checklist item somebody has to remember.
- **`AllowAnyOrigin` and `AllowCredentials` are illegal together,** and for good reason: that pair would let any website on the internet call this API as the logged-in user. Origins are therefore listed explicitly, which is also why `AddVitePolicy` throws when the list is empty rather than starting with CORS quietly broken.
- **`TryAddSingleton` lets two layers declare the same dependency:** Application needs a clock for business dates and Infrastructure needs one for the audit interceptor, so both register `TimeProvider.System` and neither breaks when used alone or together. A plain `AddSingleton` twice would leave two registrations; a test asserts one instance comes back.
- **`ValidateOnBuild` and `ValidateScopes` move DI failures to the build:** registering a service and resolving it are separate events, so a missing registration normally surfaces on the first request that needs it, in production. Building the provider in a test with validation on finds it now — and `ValidateScopes` catches a singleton capturing a scoped `DbContext`, the bug that becomes a cross-request data leak rather than an exception.
- **Test doubles must actually do the thing:** `HttpResponseFeature.OnStarting` on a plain `DefaultHttpContext` is a no-op, because nothing is ever written to a socket. A test using it would have asserted on a header that was never going to be set either way — passing regardless of whether the middleware worked. `RecordingResponseFeature` records the callbacks and fires them where a real server would. The general lesson: a test that cannot fail is worse than no test, because it buys false confidence.
- **My notes:**

---

## 0.5 — Errors and validation

- **Expected failures are return values; exceptions are for the unexpected.** A signature of `Task<Result<MemberResponse>>` tells the caller this can fail and makes the compiler carry the failure along the same path as the success. An exception says nothing in the signature, costs a stack unwind, and — worse — makes "this phone already exists" indistinguishable from "the database is down". The trade-off: every caller must now unwrap a `Result`, which is exactly the point.
- **`Error` separates a code from a message.** `Code` (`Members.PhoneAlreadyExists`) is a published contract the Persian frontend maps in `lib/errors.ts`; `Description` is English prose for developers and logs. Because they are separate fields, rewording a message can never change what a member reads, and the API never has to speak Persian.
- **No `Error.None` sentinel.** The common tutorial design gives a success a blank error object; this one gives it none at all, and asking a success for its `Error` throws — the mirror of asking a failure for its `Value`. A blank error would otherwise travel on and be reported to the caller as a real failure with an empty code, which is a bug that surfaces far from where it was made.
- **One mapping table, in one place.** `ToHttpResult()` is the only code in the solution that picks a status code. If each endpoint chose for itself, "member not found" would be a 404 here and a 400 there and the frontend would need a special case per endpoint. This is also why `ErrorType` lives in the Domain but the status codes do not: a handler called from a Hangfire job in Phase 5 has no HTTP to speak of.
- **400 vs 422.** A 400 means the request is malformed — the form can point at the field that is wrong. A 422 means the request was fine and a rule in BUSINESS_RULES.md said no ("this subscription is expired"). The frontend reacts differently to each, so the distinction has to survive the trip.
- **An enum switch still needs a default arm.** Covering every declared `ErrorType` silences CS8509, but C# allows an enum to hold any underlying value, so CS8524 then demands a default — and with warnings-as-errors there is no way to have the compiler guard exhaustiveness here. The guard moved to a test that walks `Enum.GetValues<ErrorType>()`. General lesson: when the compiler cannot hold a rule, a test has to, and it is worth writing down which one does.
- **A 500 must leak nothing.** `GlobalExceptionHandler` returns a fixed sentence and a correlation id — never the exception message, type or stack. Messages carry connection strings, file paths and member names, and they help the reader with nothing; the id is the way back to the full exception in Seq. It also deliberately logs nothing, because ASP.NET Core's exception middleware and Serilog's request log already record it, and three copies of one event is how a log stops being read.
- **Validation is a filter, not the first fifteen lines of every handler.** `ValidationFilter<T>` short-circuits before the endpoint, so handlers can assume well-formed input and are left with the rules that actually need the database. It also means nothing was written on the way to a 400.
- **Where the filter lives is the dependency rule doing its job.** ARCHITECTURE.md originally put `ValidationFilter` in Application, but `IEndpointFilter` is an ASP.NET Core type and the layer test from task 0.1 fails the build on that reference. So the *validators* stay in Application (a command must be valid whoever sends it, including a background job) and only the HTTP shape of the answer moved to Gym.Api. An executable architecture rule caught a documentation error, which is the whole reason for writing those tests.
- **Field errors carry codes, not just sentences.** `Results.ValidationProblem` produces `errors: { field: ["message"] }` — English strings the Persian UI cannot use. This API returns `errors: { "phoneNumber": [ { code, description } ] }` instead, keyed by the JSON property name, so the frontend can attach a Persian message to the right input. The price is a non-standard `errors` shape, which is documented in ARCHITECTURE.md as part of the contract.
- **An assembly scan beats a registration list.** `AddValidatorsFromAssembly` picks up a new validator by its simply being there. A forgotten line in a manual list would not fail the build — it would silently disable validation for one endpoint, which is the worst way to find out.
- **Test the bytes, not the intent.** Asserting `result.ShouldBeOfType<ProblemHttpResult>()` tests what the code meant; `ExecutedResult.RunAsync` executes the `IResult` against a real `HttpContext` and asserts on the JSON that comes out — the casing, the field names, the extensions added by configuration. The frontend only ever sees the bytes.
- **A passing test can still be testing nothing.** The first "two rules on one field" test passed while only one rule was actually failing, so the grouping it claimed to check was never exercised. Worth re-reading a green test once and asking what would have to break for it to go red.
- **`InternalsVisibleTo` instead of widening the API.** The mapping tables are internal because no endpoint should call them; the test project gets access through the csproj rather than by making them public. Letting a test dictate the public surface is a small decision that compounds.
- **My notes:**

---

## 0.6 — Test harness

- **Two kinds of test, two kinds of bug.** A unit test asks whether a class is correct; an integration test asks whether the parts were plugged together. `WebApplicationFactory<Program>` starts the real `Program.cs` in process — real DI container, real middleware order, real routing — so it catches the bug a unit test structurally cannot see: a service registered with the wrong lifetime, a middleware nobody wired up, an endpoint that was never mapped. `CorrelationIdMiddlewareTests` proves the middleware works; only the `/health` test proves it is actually in the pipeline.
- **One assertion can cover a lot of seams.** For `/health` to return `Healthy`, the host must start, `AddInfrastructure` must build a working connection string, the migrations must apply, the endpoint must be mapped, and the health check must reach Postgres. Every item on that list is a seam between two things rather than a thing, which is exactly what unit tests cannot reach.
- **Why the InMemory provider is banned, concretely.** It is a *different* provider, not a fast Postgres: it ignores unique indexes, check constraints and concurrency tokens, so a green test there says nothing about the database that will actually reject the write. Testcontainers runs the same `postgres:18` image as production instead, on a random port, and deletes it afterwards.
- **Tests must not touch the development database.** The container is Testcontainers' own, never `gym-postgres` from docker-compose.yml — otherwise `dotnet test` would truncate the data you are looking at in the app. Worth checking explicitly for any harness: which database does this actually connect to?
- **Respawn instead of a fresh database.** Recreating a container or re-running migrations between tests would cost seconds each; truncating rows costs milliseconds. The price is one sharp edge: Respawn deletes *rows*, not tables, so `__EFMigrationsHistory` has to be ignored or the next run finds a fully migrated database that believes it has never been migrated. That is the failure `DatabaseHarnessTests` guards.
- **Collection fixture vs assembly fixture is a cost decision.** An assembly fixture would start Postgres for every run, including the ones that only exercise `Result` mapping in milliseconds. A collection fixture starts the container when the first database test asks for it and tears it down when the collection ends. The serial execution it forces is not a cost here — it is required, since a parallel test would have its rows deleted by another test's reset.
- **`WebApplicationFactory` cannot override configuration that was read before `Build()`.** This cost a debugging round: with minimal hosting, `Program.cs` calls `AddInfrastructure(builder.Configuration)` *before* `builder.Build()`, so the factory's `ConfigureAppConfiguration` delta arrives after the registrations have already read config — the app started with no connection string at all. Environment variables (`ConnectionStrings__Postgres`) are set before the host exists, and they are how production supplies the value too, so the test now travels the real path rather than a test-only hook. General lesson: to override configuration, you have to get in *earlier* than the code that reads it.
- **Environment `Testing`, not `Development`.** Scalar and the permissive CORS policy are development conveniences; a suite running with them on would not be testing the pipeline that gets deployed.
- **Warnings-as-errors keeps reaching into test code too.** CA1711 rejected `DatabaseCollection` (the `Collection` suffix is reserved for real collections) and CA1816 wanted `GC.SuppressFinalize` in an `IAsyncDisposable`. Renaming to `DatabaseCollectionDefinition` costs nothing — only the attribute name matters to xUnit.
- **A harness has to be testable itself.** If `DatabaseHarnessTests` breaks, every test built on the fixture is suspect, so the migration-applied check and the Respawn-configuration check are worth their weight. The probe table is created *before* its Respawner, because Respawn builds its delete plan from the schema it finds at creation time — asserting on the options object alone would have proved nothing.
- **Admitting what cannot be tested yet.** The ideal isolation test — test A inserts a member, test B sees an empty table — needs an entity, and the model has none until task 1.1. Writing a reassuring substitute would have been worse than leaving a note to add the real one then.
- **My notes:**

---

## 0.7 — Frontend skeleton

- **Generated API types are a compile-time contract.** `npm run gen:api` turns the API's OpenAPI document into `schema.d.ts`, and `openapi-fetch` only accepts paths and bodies that exist in it. When a backend field is renamed, `npm run build` fails instead of a screen quietly showing `undefined`. The trade-off is one more step after every endpoint change (regenerate and commit), which is why CLAUDE.md lists it as a command.
- **A dev proxy means one origin, like production.** The browser only talks to `localhost:5173`, and Vite forwards `/api` and `/health` to the API. Behind Caddy in production it is the same shape, so cookies and relative URLs behave identically in both places and CORS is never something the app relies on.
- **Server state belongs in TanStack Query, not in `useState`.** `useQuery` owns loading, error, retry, caching and refetching. A component only describes *what* it needs (`["health"]`, `fetchHealth`) and renders the three states. There is no hand-written `useEffect` + `fetch` + flags that could get out of sync.
- **"Unhealthy" is an answer, not a failure.** `/health` returns 503 with the body `Unhealthy` when the database is down. Treating every non-2xx as an error would show "server unreachable" exactly when the server is reachable and trying to tell you something. The test for this was checked by temporarily adding the tempting `if (!response.ok) throw` and watching it go red.
- **RTL works in three layers.** `<html dir="rtl">` is set before JavaScript runs, so there is no flash. Radix `DirectionProvider` exists because Radix computes placement and keyboard direction in JavaScript and does not read the `dir` attribute. And logical utilities (`border-e`, `ps-`) are enforced by an ESLint rule: the navigation is on the right because it comes first in a right-to-left row, not because anything says "right".
- **A business date is a day, not a moment.** `"2026-09-17"` is formatted in UTC so the day it names can never shift. A timestamp is formatted in `Asia/Tehran` so 21:00 UTC shows as 00:30 on the *next* Jalali day. Mixing these two up is the classic off-by-one-day bug.
- **Honest tests, again.** A "never shifts the day" test for dates passed with both the old and the new code, because Tehran is ahead of UTC and can't show the bug. It was renamed to what it actually checks instead of being kept as reassurance.
- **Invisible characters belong in escapes.** ZWNJ, Arabic ي and Persian ی look identical or invisible in an editor, so source code and tests write them as `\u200C`, `\u064A` and `\u06CC`. ESLint rejects literal ones, and the reviewer can see which code point is meant.
- **Normalization is a business rule, not a helper detail.** Treating half-space and space as the same, and stripping harakat and tatweel, decide which members a search finds. That is why these rules were written into BUSINESS_RULES §13 before the code was changed to match.
- **Generators need checking too.** The shadcn CLI read the wrong tsconfig, wrote into a literal `@/` folder and installed an unrelated npm package called `cn`. Reading `package.json` after running any generator is cheap insurance.
- **My notes:**

---

## 0.8 — CI and first decision record

- **CI is a clean machine that doesn't trust yours.** Locally, a test can pass because of something only your laptop has: `.env`, user-secrets, a `node_modules` built by an older install. The runner starts from an empty checkout, so anything the repository doesn't contain fails there first. The check that mattered before the first push was what the tests read from disk: `.env.example` (committed) and not `.env` (ignored).
- **The pipeline encodes the project's rules.** "Warnings are errors" and "every task ends with passing tests" were habits. Now `dotnet build -c Release` with `TreatWarningsAsErrors` and the two test jobs make them a gate on every push. A rule a machine enforces doesn't depend on anyone remembering it.
- **Build what you ship.** CI builds `Release`, not `Debug`. Some analyzers and trimming behave differently between them, and production runs Release.
- **Lock files make installs repeatable.** `npm ci` installs exactly what `package-lock.json` records and fails if `package.json` disagrees. `npm install` may quietly pick newer versions. The lock generated on Windows already listed the Linux native bindings (Rolldown, Tailwind oxide, lightningcss), which is why it installs on Ubuntu.
- **Testcontainers needs no CI setup.** GitHub's Ubuntu runners have Docker, so the integration tests start `postgres:18` exactly as they do locally. There's no service container to declare and no second database definition that could drift.
- **A gate you have never seen fail proves nothing.** After the first green run, a throwaway branch with a physical `ml-2` class was pushed to confirm the pipeline goes red on the Lint step. The same idea as the mutation check in 0.7, applied to the pipeline.
- **An ADR records the trade-off, not just the answer.** ADR 0001 lists what the modular monolith costs (more files per use case; module boundaries inside one database are only a convention) next to what it buys. Accepted records are never edited. A changed mind gets a new record that supersedes the old one, so the reasoning at each point stays readable.
- **My notes:**

---

## 1.1 — Identity and Owner seeding

- **Questions before code.** Four behaviors this task needed (what "Owner already exists" means, what happens when `Seed:*` is missing, the password policy, the FullName default) were not in BUSINESS_RULES.md. They were asked and answered before writing `IdentitySeeder`, then written back into BUSINESS_RULES.md §1 — so the next task reads the decision, not a comment buried in code.
- **`AddIdentityCore`, not `AddIdentity`.** `AddIdentity` also wires up cookie authentication and `SignInManager`, neither of which task 1.1 needs — there's no login endpoint yet. `AddIdentityCore<User>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>()` registers exactly `UserManager` and `RoleManager`, and task 1.2 adds `.AddSignInManager()` only if it turns out to need it.
- **`OnModelCreating` order is load-bearing once Identity joins.** `IdentityDbContext.OnModelCreating` (the `base` call) is what names the six Identity tables `AspNetUsers`, `AspNetRoles`, etc. `UserConfiguration.ToTable("users")` has to run *after* that base call or it gets silently overwritten back to `AspNetUsers` — the opposite of the order `AppDbContext` used before this task, when there were no entities for the order to matter to.
- **A Guid primary key can be client-generated or database-generated, and EF Core decides per-value.** `User`'s constructor sets `Id = Guid.CreateVersion7()` before the row is ever tracked, so EF Core sees a non-default value and inserts it as-is. `new IdentityRole<Guid>(roleName)` leaves `Id` at `Guid.Empty`, so the same convention detects "unset" and generates one instead. Same primary key type, two different paths, chosen by what the constructor already put there.
- **A validator that ignores its own parameters is still worth a real interface.** `LetterAndDigitPasswordValidator.ValidateAsync(manager, user, password)` only reads `password` — case-agnostic letter+digit isn't something `RequireLowercase`/`RequireUppercase` can express without also demanding a specific case. Because it doesn't touch `manager`/`user`, its tests call it directly with `null!` for both rather than standing up a real `UserManager`, which needs a full `IUserStore` to even construct.
- **`[LoggerMessage]` instead of `logger.LogWarning(...)`.** This is the first `ILogger` call in the codebase, and CA1848 (warnings-as-errors) rejected the extension-method form on grounds of allocation cost. The fix is a source-generated `partial` logging method (`[LoggerMessage(Level = LogLevel.Warning, Message = "...")]`) — no new package, since the generator ships with `Microsoft.Extensions.Logging.Abstractions`.
- **The pre-migration startup ordering from task 0.6 became a real design constraint, not just a fixture detail.** `WebApplicationFactory` runs `Program.cs` up to `app.Run()` while building the host, before `DatabaseFixture` calls `Database.MigrateAsync()`. That's exactly the moment `IdentitySeeder.SeedOwnerAsync` runs from `Program.cs`, so it has to decide whether `Seed:*` is configured *before* touching `RoleManager`/`UserManager` — if it queried first, every integration test in the suite would fail at boot, not just the Identity ones.
- **`IdentityResult` is a result, not an exception.** An unchecked `await roleManager.CreateAsync(...)` fails silently. Every Identity call in the seeder now checks `Succeeded`. A bad configured password is an expected mistake and gets a warning. Anything else is unexpected and throws, which is the same line CLAUDE.md draws between `Result` and exceptions.
- **Two saves that must both happen belong in one transaction.** `CreateAsync` and `AddToRoleAsync` each call `SaveChanges`. A crash between them would leave a user with no role, and the seeder would then be stuck forever on `DuplicateUserName`. `UserManager` shares the scoped `AppDbContext`, so `Database.BeginTransactionAsync()` covers both calls.
- **Prove a database invariant with raw SQL.** `UserManager` checks for duplicate names in C# before inserting, so a test through it proves only the C# check. `UserTableConstraintTests` inserts with plain SQL and expects SQLSTATE 23505 (unique) and 23514 (check). `ck_users_full_name_not_blank` exists because `IsRequired()` stops NULL but not `'   '`.
- **An ADR for a rule you bend.** `User` can't live in Domain because `IdentityUser<Guid>` is a framework type. ADR 0002 records that and the rejected "two user classes" option, so the next person doesn't have to rediscover the trade-off.
- **My notes:**

---

## 1.2 — Login and access tokens

- **A JWT is a signed claim, not a session.** The server writes "user X, role Owner, valid until 10:15" and signs it with a secret key. On every request it checks the signature and the expiry, with no database lookup. The price is that a token can't be taken back before it expires, which is why it lives only 15 minutes and task 1.3 adds refresh tokens that *can* be revoked.
- **Clock skew is a hidden extension of token lifetime.** The bearer handler accepts tokens up to five minutes past `exp` by default, to tolerate clocks on different machines. One machine issues and checks these tokens, so skew is zero. A mutation check proved the expiry test fails with the default.
- **Lockout and rate limiting guard different things.** Lockout guards one account: after 5 wrong passwords it is locked for 15 minutes, even for the right password. Rate limiting guards the endpoint: 10 attempts per minute per IP, however many accounts are tried. Without it, trying one password against every user name would never trigger a lockout.
- **The order of checks is a security property.** `UserAuthenticator` checks: unknown user → the same error as a wrong password. Locked → refuse before checking the password. Wrong password → count it. Inactive → only reveal it after the correct password. Each step leaks as little as possible to someone who doesn't know the password.
- **Interfaces at the layer boundary, again.** `LoginHandler` in Application can't see the Identity `User` (ADR 0002). It depends on `IUserAuthenticator` and `IAccessTokenIssuer`, which Infrastructure implements with `UserManager` and `JsonWebTokenHandler`. The handler is left with the use case itself: no token without a successful authentication.
- **Fail closed by default.** A fallback authorization policy makes every endpoint require a logged-in user unless it explicitly says `.AllowAnonymous()`. Forgetting a policy now causes a 401 instead of an open endpoint.
- **Validate configuration at startup.** `JwtOptionsValidator` with `ValidateOnStart()` stops the API when the signing key is missing or too short, with a message that says how to fix it. Otherwise the first sign of trouble would be a failed login in front of a user.
- **Options bound lazily see the final configuration.** `Bind(configuration.GetSection(...))` reads the section when the options are first used, not at registration. That's why a test host's `UseSetting` can change the rate limit, where a value read in `Program.cs` before `Build()` would be too late (the gotcha from task 0.6).
- **My notes:**

---

## 1.3 — Refresh tokens and logout

- **Two tokens, two jobs.** The access token is short (15 minutes) and can't be revoked. The refresh token is long (7 days, renewed on use) and *can* be revoked, because every refresh checks it against the database. Short-lived and stateless for every request, long-lived and checked for the rare refresh: each gets the property it's good at.
- **HttpOnly cookie instead of JavaScript storage.** A token in `localStorage` can be read by any script that ends up on the page. An HttpOnly cookie can't be read by JavaScript at all; the browser just sends it. `SameSite=Strict` stops other sites from making the browser send it, and `Path=/api/auth` keeps it off every other request.
- **Store a hash, like a password, but a fast one.** The database keeps only SHA-256 of the token, so a leaked backup contains nothing that logs anyone in. Passwords need slow hashes because people choose guessable ones. A 256-bit random value has nothing to guess, so a fast hash is enough and lets each refresh look the token up directly.
- **Rotation turns theft into a detectable event.** Each token works once. If a used-up token comes back, one of the two holders is a thief, and the server can't tell which, so it revokes the whole family (every token from that login). The thief loses access, and the real user re-enters a password the thief doesn't have. A mutation check proved the reuse test fails without the detection.
- **Optimistic concurrency with `xmin`.** Two requests can read the same active token at once. Postgres's `xmin` row version makes the second save fail with `DbUpdateConcurrencyException` instead of giving one parent two children. The handler then treats it as reuse, which is the "strict, no grace period" rule. A unique index on `replaced_by_token_id` is a second guard at the database level.
- **Rules in the entity, orchestration in the handler.** `RefreshToken.Rotate` and `Revoke` hold the rules (only active tokens rotate, a revoked token keeps its first reason) and are unit-tested without a database. `RefreshHandler` decides what to do with the results: look up, detect reuse, reload the user, save.
- **Say less when you refuse.** Missing, unknown, expired, revoked and reused tokens all return the same `Auth.RefreshTokenInvalid`, and logout always answers 204. Whoever holds a stolen or guessed token learns nothing about which ones are still worth trying.
- **My notes:**

---

## 1.4 — Current user, policies, change password

- **Authentication vs. authorization.** Authentication (1.2, 1.3) proves *who* you are. Authorization decides *what you may do*. They fail differently: 401 means "I don't know who you are, log in"; 403 means "I know who you are, and the answer is no." The frontend reacts to each differently, so the difference is worth keeping sharp.
- **Policies name a permission once.** `OwnerOnly` and `StaffOrOwner` are the permissions table in BUSINESS_RULES.md, written as code. An endpoint says which one it needs, instead of each handler checking roles itself, and a single test checks every combination of role and flag.
- **A requirement is a reusable rule inside policies.** The forced password change gate is `PasswordChangedRequirement`, added to every policy but one. Because it's a named requirement, the failure result says *which* rule failed, and the API can answer `Auth.PasswordChangeRequired` instead of a vague "forbidden".
- **Secure by default.** The fallback policy covers endpoints that forget their policy, `EndpointAuthorizationTests` covers endpoints that forget to *decide*, and the gate is part of both. Forgetting something now makes an endpoint closed, never open.
- **`ICurrentUser` hides HTTP from the inner layers.** Application and Infrastructure ask "who is this?" through an interface. Only Gym.Api knows the answer comes from a JWT claim, so the same handler works from a background job, where the answer is "nobody". The audit interceptor is its first user: `CreatedBy` and `UpdatedBy` now fill themselves.
- **A singleton can depend on per-request data through an accessor.** `IHttpContextAccessor` returns the current request each time it's asked, so `HttpContextCurrentUser` can be a singleton without capturing one request's user forever. Capturing a scoped value in a singleton is the classic DI bug that leaks one user's data into another's request.
- **Transactions have edges; choose what goes inside.** Changing a password saves the hash, clears the flag and revokes tokens in one transaction. The failed-attempt count is saved *before* the transaction, on purpose, so a rollback can't erase evidence of password guessing.
- **Old tokens don't learn about changes.** After a password change, the old access token still says `must_change_password=true` until it expires. The endpoint returns a fresh session, so the user moves on at once instead of hitting the gate for 15 more minutes.
- **My notes:**

---

## 1.5 — Staff management API

- **A policy on the group, not on each endpoint.** `MapGroup("/api/staff").RequireAuthorization(Policies.OwnerOnly)` makes "Owner only" a property of the whole URL space. A sixth endpoint added next month is protected without anyone remembering to protect it.
- **"Not found" as a safety rail.** The staff endpoints only see Staff accounts. Asking them to deactivate the Owner's id answers 404, as if the account weren't there, so the Owner can't lock themselves out through the staff screen.
- **Idempotent actions.** Deactivating an inactive account succeeds and changes nothing. A double-clicked button or a retried request can't turn into an error, and the result is the same however many times it arrives.
- **A test that passes for the wrong reason proves nothing.** The first deactivate test checked that refresh fails. But refresh rejects inactive users anyway, so it would have passed without the token revocation. The test now checks the tokens right after deactivation, and a mutation check confirms it fails without the revocation.
- **One rule, two enforcers.** `UserNamePolicy` and `PasswordPolicy` are read by both the FluentValidation rules (a friendly field error before anything is saved) and Identity's options (a guarantee on every path that stores a user). Neither can drift from the other because neither holds a copy.
- **Paging from the start.** Even a list of five staff returns `PagedResponse<T>`. Changing a response shape later breaks the frontend. Paging from day one costs almost nothing.
- **My notes:**

---

## 1.6 — Audit log

- **An interceptor sees every change, so no handler has to remember.** The audit rule is "every insert, update and delete". Forty handlers each writing their own audit row would be forty chances to forget. One `SaveChangesInterceptor` reads the change tracker and writes the rows for all of them.
- **Same save, same transaction.** The audit rows are added to the context *inside* `SavingChanges`, so they commit or roll back together with the change they describe. A test proves a failed save leaves no audit row behind.
- **The change tracker knows the old values.** `PropertyEntry.OriginalValue` and `CurrentValue` give "before" and "after" for free, and `IsModified` says which properties changed. EF marks a property modified when it's *assigned*, so the interceptor also compares the values.
- **Exclude secrets by name, and prove it with the real values.** The test doesn't only check that no row has a `PasswordHash` key. It loads every real hash and stamp from the database and checks that none appears anywhere in the log. A mutation check confirmed the test fails if the exclusion is removed.
- **Append-only belongs in the database.** The entity has no update methods, but code isn't the only thing that talks to a database. A trigger rejects UPDATE and DELETE from any connection. Triggers aren't part of EF's model, so the migration creates it with raw SQL and `ARCHITECTURE.md` records that the snapshot doesn't know about it.
- **Know how your tools touch the database.** A DELETE-blocking trigger could have broken every test reset. It doesn't, because Respawn uses TRUNCATE, which row-level triggers ignore. A test now pins that, so a Respawn upgrade that changes it fails loudly in one place.
- **My notes:**

---

## 1.7 — UI: login and staff

- **Where a token lives decides who can steal it.** The access token is a variable inside a module, and the refresh token is an HttpOnly cookie. Script on the page can read neither from storage, because there's no storage. The cost is a page reload forgets the access token, so `restoreSession()` asks for a new one with the cookie before the first screen decides anything.
- **One place for "my token expired".** `authFetch` wraps `fetch`: it adds the bearer header, and on a 401 it refreshes and retries once. No screen handles expiry, so no screen can get it wrong.
- **Single-flight refresh.** Three requests failing at once must cause *one* refresh. Refresh tokens rotate strictly, and a second refresh with the same cookie looks like theft and logs the user out. A shared promise makes later callers wait for the first refresh. A test fires three requests at once and counts the refreshes.
- **A request body can be read once.** Retrying a POST needs the body again, so the first attempt sends a `clone()` and the retry sends the original. A test checks that the retried body arrives intact.
- **Guards are for users, the API is for security.** `RequireAuth` and `RequireRole` keep people away from screens that would fail. The API still refuses the request if someone gets past them. The two protect different things.
- **Mock at the boundary, run everything else for real.** Tests replace only `fetch`, with a small router. openapi-fetch, `authFetch`, TanStack Query and React Router all run for real, so a test like "login with a temporary password lands on change-password" exercises the actual wiring.
- **A contract that spans two languages needs its own test.** Nothing links C# error codes to the TypeScript messages. `ErrorCatalogTests` collects every code the API defines, by reflection over errors and validators, and fails when `errors.ts` lacks one. A mutation check confirmed it.
- **Verify the Done-when for real, and doubt surprising results.** The live run through the Vite proxy showed a staff name as `??????`. Instead of assuming an app bug or ignoring it, the same request sent from a UTF-8 file came back intact: the Windows shell had mangled the argument. The dev data was repaired, and the gotcha is in `ARCHITECTURE.md`.
- **My notes:**

---

## Phase 1 review

A `code-reviewer` agent read all of Phase 1. It found no auth bypass, but it did find races and gaps that the task-by-task tests had missed.

- **"Read, change, save" is a race.** Identity's failed-login counter loads the count, adds one in C#, and saves. Eight parallel wrong passwords all read the same count: one save won, seven answered 500, and lockout counted one attempt instead of eight. The fix lets Postgres do the arithmetic in one `UPDATE ... SET count = count + 1`, on a row it locks. A test fires eight wrong passwords at once, and it failed on the old code with seven 500s.
- **Concurrency failures are expected, not exceptional.** Two people changing the same account at once is normal, so the answer is a 409 the Owner can retry (or, for token families, a retry loop), never a 500.
- **The same error message isn't enough; it must take the same time.** An unknown user name returned instantly while a known one ran the slow password hash, so timing leaked which names exist. Unknown names now run a dummy hash.
- **"Only one refresh at a time" must hold across tabs.** A module-level promise protects one tab. The refresh cookie is shared by every tab, so tabs coordinate with the browser's Web Locks API.
- **The cookie belongs to the browser, not the tab.** If someone else logs in from another tab, this tab's next refresh would quietly become them. The frontend now compares the token's `sub` and signs out instead.
- **A 401 isn't always an expired token.** Only `Auth.Unauthenticated` is worth a refresh. A handler's own 401 (locked out, deactivated) came with a valid token, and retrying would only resend the request.
- **A rule enforced only by the client is a suggestion.** Password digit conversion lived only in the browser, so a Persian-digit seed password could never log in. The API now converts too.
- **Why a review after the tasks.** Each task tested its own feature. The review looked across them: parallel requests, several tabs, two people at once. That's where these bugs were.
- **My notes:**

---

## 2.1 — Member creation and update

- **Canonical form before comparison.** `0912…`, `۰۹۱۲…`, `+98 912…` and `0098-912-…` are one phone number but five strings. A unique index compares strings, so every number is turned into E.164 (`+989121234567`) before it's saved or searched. The index is only as good as the normalization in front of it, which is why a check constraint also refuses anything that isn't E.164.
- **Use the library that knows the data.** Which Iranian ranges are mobiles, and how every country writes its numbers, is data that changes. libphonenumber (Google's, the one Android uses) carries it, behind `IPhoneNormalizer` so only Infrastructure knows it exists.
- **Store as entered, search on the normalized form.** `FullName` keeps what the receptionist typed. `NormalizedFullName` (ي→ی, ك→ک, half-space→space, lower case) is what task 2.2's search reads. Only the `Member` entity writes either, and always both, so they can't drift apart.
- **The first real domain entity.** `Member.Create` and `Update` return `Result` for rule failures (blank name, too long) and throw only for a caller's bug (a phone that wasn't normalized). Ten unit tests run without a database.
- **Check first, then let the index decide.** The handler asks "does this phone exist?" for a friendly 409. Six parallel creates can all pass that check, so the database's unique index decides, and `AppDbContext` turns its error into `UniqueConstraintException` so the losers get the same 409. A mutation check showed they got 500s without that translation.
- **Optimistic concurrency across a whole form.** `xmin` alone protects only the milliseconds between a request's read and write. Returning `Version` with the member, and requiring it back on update, protects the minutes a receptionist spends editing: if someone saved in between, the edit is refused instead of silently erasing their change.
- **Invisible characters need visible source.** A literal Arabic ي looks exactly like Persian ی, and editing tools quietly turned `\u064A` escapes into the character itself. Domain code and tests now write them as code points, `(char)0x064A`, which no tool rewrites and every reviewer can read.
- **My notes:**

---

## 2.2 — Member queries and lifecycle

- **Read side vs. write side.** Queries use `AsNoTracking()` and `Select(MemberResponse.Projection)`. The projection is an `Expression`, so EF Core turns it into SQL that reads only those columns and builds no tracked entities. Writes still load the entity and call its methods.
- **One search box, two searches.** The handler decides from the input: only digits, `+`, spaces and dashes means a phone search, anything else a name search. Both sides are normalized the same way before comparing, so "علي" finds "علی" and `۰۹۱۲…` finds `+98912…`.
- **Trigram indexes.** A B-tree index can't help `LIKE '%احم%'`, because the match can start anywhere. `pg_trgm` splits text into three-character pieces, and a GIN index over those pieces can find a match in the middle of a name or a phone number.
- **Escape user input inside patterns.** In `LIKE`, `%` and `_` are wildcards. Without escaping, a search for `%%` would list every member. It's the same idea as SQL injection, one level down.
- **Stable paging.** Sorting only by name lets two "علی"s swap places between two page requests, so one shows twice and the other never. Adding `Id` as a tie-breaker gives every row a fixed position.
- **An action that repeats safely.** Deactivating an already inactive member just succeeds. EF Core sees nothing changed, so it writes nothing, not even an audit row. A double-click or a retry after a network error can't do harm.
- **Where tests found real details.** `timestamptz` keeps microseconds while .NET keeps 100 ns, and the snake-case convention quietly renamed an index. Both are now in the Gotchas in ARCHITECTURE.md.
- **My notes:**

---

## 2.3 — UI: members

- **State in the URL.** The search text, page and filter live in the query string, not only in React state. Refresh, back from a profile, and a copied link all show the same results. Typing uses `replace` so the back button doesn't step through every pause; paging and filters push, so back undoes them.
- **Debouncing a call, not a value.** `useDebouncedCallback` waits until typing pauses for 300 ms, then writes the URL once. An effect watching a debounced value would also re-run whenever its other dependencies changed, like `setSearchParams`, which changes on every navigation.
- **Adjusting state during render.** When the URL changes from outside (back button), the search box follows it with `if (q !== shownQ) { … }` in the render itself, React's documented pattern. An effect would first paint the stale text.
- **Two layers of validation.** Zod catches blanks and lengths instantly, with the same Persian messages as the API's codes. Only the server knows whether a phone is a real Iranian mobile or already taken, so those codes are routed to the phone field (`codeFields`).
- **Optimistic concurrency, visible.** The edit form sends back the `version` it was filled from. On `Members.ChangedConcurrently` the page explains and offers to load the colleague's version. The form is keyed by `version`, so React rebuilds it with the fresh values.
- **Cache after a change.** A mutation puts the server's answer straight into the profile's cache entry and invalidates the lists, so a renamed member never keeps the old name in search results.
- **Bidi in practice.** In a right-to-left paragraph, `۰۹۱۲ ۱۲۳ ۴۵۶۷` is laid out as `۴۵۶۷ ۱۲۳ ۰۹۱۲`. Wrapping it in `dir="ltr"` keeps the groups in order.
- **The invisible-character trap, again.** An escape `\u064A` I wrote became a literal ي on disk, and a fix script then replaced ي with ي because its own escape had been converted too. Checking code points found it; the backslash is now built from its code point.
- **My notes:**

---

## 3.1 — Plans API

- **Two groups, one prefix, two policies.** `/api/plans` is mapped twice: a read group with `StaffOrOwner` and a write group with `OwnerOnly`. Every endpoint gets its policy from the group it lives in, so a new write endpoint can't be added without the Owner check. Staff still see plans, because they sell them.
- **Null that means something.** `SessionCount` is `int?`: null is "unlimited". A magic value like 0 or -1 would be a number every caller has to remember isn't a number; `null` makes the compiler remind them. `IsUnlimited` names the meaning and is ignored by EF Core.
- **Money is exact.** `decimal` in C#, `numeric(18,2)` in Postgres. A price with three decimals is refused, not rounded, because silently changing an amount nobody typed is the kind of bug you find in an audit.
- **A rule with one home, used later.** "Inactive plans cannot be sold" is `plan.EnsureCanBeSold()`. There is nothing to sell yet; task 4.2 will call it instead of checking `IsActive` itself, so the rule can't be implemented twice slightly differently.
- **Validator and entity share one source.** The limits are constants on `Plan`, and `PlanRules` uses the same constants and error codes (even `Plan.CheckPrice`). The form gets field-level messages, and the entity still refuses bad values if a caller skips validation.
- **The database repeats the rules.** Check constraints (`BETWEEN 1 AND 365`, `price >= 0`, `session_count IS NULL OR …`) and a unique index on the normalized name. Tests insert bad rows with raw SQL to prove the database refuses them by itself.
- **Unique in normalized form.** Uniqueness is checked on `NormalizedName`, not `Name`, so "ویژه" typed with an Arabic ي is the same plan. Check first for a friendly 409, and let the unique index settle the race (the parallel-create test).
- **My notes:**

---

## 3.2 — UI: plans

- **Guards are UX, the API is security.** The three plan routes are wrapped in `RequireRole role="Owner"` (now through a small `ownerOnly()` helper, also used for staff) and the menu item has `role: "Owner"`. A staff user who types `/plans` sees "no access" and no request is sent. The API's `OwnerOnly` group would refuse them anyway.
- **Big decimals never become JavaScript numbers.** A JS `number` is a 64-bit float and holds about 15–16 exact digits. `Number("9999999999999999.99")` is `10000000000000000`. The form keeps the price as text and sends it as a JSON string (`"price": "1500000.50"`). ASP.NET reads a string straight into `decimal`, and a new integration test proves it (`CreatePlan_PriceAsJsonString_IsStoredExactly`).
- **Validate what the user typed, convert when sending.** Number fields stay strings in the form. Zod checks them after `normalizeDigits`, so `۳۰` and `30` are equally valid, and they become numbers only in `onSubmit`. Parsing and validating share one function (`parseWholeNumber`, `priceProblem`), so they cannot disagree.
- **"Unlimited" is an explicit choice.** The API says `sessionCount: null`. The form has a checkbox that disables the count field, instead of an empty box that means "unlimited" if you forget to fill it.
- **Cross-field validation in Zod.** "A count is required unless unlimited" reads two fields, so it is a `.refine` on the object. Zod skips object refinements while any field has an error. `when: () => true` makes it run anyway, so every error appears on the first submit.
- **`useWatch` instead of `watch`.** `form.watch()` returns a function the React Compiler can't memoize safely. `useWatch` is a proper hook, so the component stays optimizable (the lint rule `react-hooks/incompatible-library`).
- **Same pattern, second time.** The edit page repeats the member edit page: send back `version`, handle `Plans.ChangedConcurrently`, key the form by `version`. Seeing it twice is how a pattern becomes a habit.
- **My notes:**

---

## 4.1 — Subscription domain model

- **Snapshot at the sale.** A subscription copies `PlanName`, `Price`, `DurationDays` and `TotalSessions` from the plan when it is sold. Editing or deactivating the plan afterwards changes nothing, like a receipt that keeps the price it was printed with. A test edits the plan after the sale to prove it.
- **Calculated, never stored.** `GetStatus(today)` works the status out from the dates, the sessions, the freeze and the cancel. A stored status would be wrong the morning after a subscription expires, until some job rewrote it.
- **Precedence as code.** When two statuses apply at once (frozen *and* past the end date), a fixed order decides: Cancelled, Frozen, Upcoming, Expired, Exhausted, Active. The `if` chain in `GetStatus` is that order. A test per pair pins it, and breaking the order on purpose showed the tests catch it.
- **"Today" is a parameter.** The entity never reads a clock. It receives a `DateOnly` in the gym's time zone, so a test can place it on any day. The tests use `FakeTimeProvider` to show why the time zone matters: at 20:30 UTC on 30 September it is already 1 October in Tehran (UTC+03:30), so the subscription has expired.
- **An inclusive end date.** `EndDate = StartDate + DurationDays - 1`. A one-day plan starts and ends on the same day. Off-by-one bugs in dates hide exactly here, so both edges (the end date itself and the day after) are tested.
- **Errors that say why.** Using a subscription fails with a different code per status (`NotStarted`, `Expired`, `NoSessionsLeft`, `Frozen`, `Cancelled`), because at the front desk each one is a different conversation with the member.
- **A limit that never traps anyone.** A freeze longer than the remaining allowance still ends. `Unfreeze` just caps the extension at the days left and returns how many days it added, so task 4.3 can move queued subscriptions by exactly that amount.
- **Bugs throw, users get `Result`.** A blank cancel reason is a user mistake, so it returns an error. Unfreezing on a date before the freeze began can only be a bug in the caller, so it throws.
- **My notes:**

---

## 4.2 — Assign and renew

- **A rule the database guarantees.** "A member never has two subscriptions covering the same date" is an **exclusion constraint**: `EXCLUDE USING gist (member_id WITH =, daterange(start_date, end_date, '[]') WITH &&) WHERE (cancelled_at IS NULL)`. A unique index can only compare equal values; an exclusion constraint compares with any operator, here "same member *and* overlapping dates". `btree_gist` lets a GiST index handle the plain `member_id` column. EF Core can't express this, so it's hand-written SQL in the migration.
- **What the race test found.** Six parallel sales for one member failed with 500. With the constraint deferred, each transaction waited at commit for another's uncommitted row, in a circle: a **deadlock** (40P01). Running the test ten times caught it 2 times out of 10. A race test that passes once proves little.
- **Take turns, don't fight.** The fix is a row lock: the sale opens a transaction and runs `SELECT … FOR UPDATE` on the member first. A second sale for the same member waits, then reads the first one's subscription and queues after it, so all six succeed. The constraint stays as a safety net. Removing the lock made the test fail 3 out of 3 times, which proves the lock is what fixes it.
- **Deferred vs immediate.** A deferred constraint is checked at `COMMIT`, and its error arrives from the commit itself, not wrapped in `DbUpdateException` like other save errors. It's now `DEFERRABLE INITIALLY IMMEDIATE`: checked on every write, but task 4.3 can defer it inside its own transaction when unfreezing moves several subscriptions at once.
- **"Today" has one owner.** `IGymCalendar.Today()` turns `TimeProvider` plus `Gym:TimeZone` into a Tehran date. A misspelled time zone stops the app at startup (`ValidateOnStart`) instead of quietly expiring subscriptions 3.5 hours late.
- **Shared logic without a framework.** Assign and renew differ only in *which* plan. `SubscriptionSeller` is a plain injected class holding the common part (lock, schedule, create, save), and the two handlers stay small.
- **The foreign key is the last word.** `ON DELETE RESTRICT` means a member or plan with sales can never be deleted, even by hand. It reports SQLSTATE 23001, not 23503, which the test found.
- **My notes:**

---

## 4.3 — Freeze, unfreeze, cancel endpoints

- **One row vs. several rows.** Freeze and cancel each change one field on one subscription, so the `xmin` token from task 4.2 is enough: a concurrent second write just fails with `DbUpdateConcurrencyException`. Unfreeze can change *several* subscriptions' dates at once (the one unfrozen, plus everything queued behind it), so it needs the member lock too — the same reason `SubscriptionSeller` takes it.
- **Deferring a constraint on purpose.** Moving a chain of date ranges later has to pass through a moment where the old, not-yet-shifted ranges overlap the new ones — if row A is updated before row B, A's stretched range briefly overlaps B's old one. `SET CONSTRAINTS ex_subscriptions_no_overlap DEFERRED` tells Postgres to check the exclusion constraint once, at `COMMIT`, after every row in the transaction is consistent, instead of after each `UPDATE`. This is exactly what the `AddSubscriptions` migration's comment (written in task 4.2) was waiting for.
- **Commit can fail too.** A deferred constraint's violation surfaces from `transaction.CommitAsync()`, not from `SaveChangesAsync()`, and it isn't wrapped in `DbUpdateException` the way an immediate one is. `IAppDbContext.CommitTransactionAsync` exists just to catch that raw `PostgresException` in Infrastructure (the only project allowed to know about Npgsql) and re-throw the same `ExclusionConstraintException` the immediate path already throws, so the handler's `catch` doesn't care which path it came from.
- **A second `IOptions<T>` on the same section.** `Gym:MaxFreezeDaysPerSubscription` sits in the same `"Gym"` configuration section as `Gym:TimeZone`, but it's bound by its own `SubscriptionPolicyOptions`, not added to `GymCalendarOptions`. Two small, single-purpose Options types reading the same section beat one growing type that answers unrelated questions.
- **The entity still only knows how to move.** `Subscription.ShiftQueued(days)` moves `StartDate` and `EndDate` together; it has no opinion on *which* subscriptions should be shifted or why. `UnfreezeSubscriptionHandler` decides that (same member, not cancelled, starts after the original end date) — the same split as `SubscriptionSchedule.NextStartDate` in task 4.2: the entity enforces the rule, the Application layer decides who it applies to.
- **My notes:**
---

## 4.4 — Payments

- **A pure function instead of a method on the entity.** `Subscription` doesn't know its own payments, so "payment status" can't be `subscription.GetStatus()`'s style of self-contained method. `PaymentStatusCalculator.Calculate(price, netPaid)` takes both numbers in and has no dependencies at all — the caller (`RegisterPaymentHandler`, later a history screen) is the one who sums the rows and asks.
- **An edge case the business rules didn't spell out.** "Paid when net paid >= Price, Unpaid when net paid = 0" both match a free (`Price = 0`) subscription with no payments. Checking the `Paid` condition first resolves it: a free subscription owes nothing, so it reads as `Paid`, not `Unpaid`. Documented in BUSINESS_RULES.md as a pending-review decision rather than silently picked.
- **A lock reused for a reason that isn't its name.** `IAppDbContext.LockMemberAsync` was built in task 4.2 so two sales for one member take turns. Registering a payment doesn't touch a member row or a subscription row at all, but "a subscription cannot be overpaid" is exactly the same shape of bug — two concurrent requests each reading net-paid-so-far as 0 and both approving a payment that only fits once. The same per-member lock, held across the read-then-write, closes it without a new mechanism.
- **A schema built ahead of its own feature.** `Payment.Kind` and the `ck_payments_refund_reason` check constraint model refunds now, even though nothing can create one until task 4.5 (Refund and void). The same thing happened with `Subscription.Freeze`/`Unfreeze`/`Cancel` in task 4.1, built a full task before their endpoints existed in 4.3: the entity's shape comes from the business rule, not from which use case is wired up this week.
- **Enums are numbers unless told otherwise.** `System.Text.Json` serializes an enum as its underlying integer by default. `SubscriptionResponse.Status` already opted a single field into strings with `JsonConverter(typeof(JsonStringEnumConverter<T>))`; `PaymentMethod` and `PaymentKind` use the same attribute on both the response and the request command, so the frontend sends and receives `"Cash"`, not `0`.
- **A validator rule that looks dead but isn't.** `.IsInEnum()` on `Method` seems unreachable once the command binds through a string converter — an unrecognized string would throw during JSON deserialization, before validation runs. But `JsonStringEnumConverter`'s default `allowIntegerValues: true` still accepts a raw out-of-range number (`"method": 99`), which deserializes without throwing and reaches the validator, where it belongs.
- **My notes:**

---

## 4.5 — Refunds and member history

- **"Void" is a description, not a code path.** BUSINESS_RULES.md §5 says a mistaken entry is fixed with "a full refund whose reason explains the mistake (a 'void')". There is no `Kind.Void` and no second endpoint — `RegisterRefundForSubscription` with an amount equal to the mistaken payment's amount *is* a void. `RefundEndpointTests.Refund_FullAmountOfAMistakenPayment_IsAVoidThatRecalculatesToUnpaid` names the concept in a test instead of in a type.
- **Pulling the shared part out once it's shared twice.** `Payment.RegisterForSubscription` and `RegisterRefundForSubscription` both need "check the amount, trim and check the reference number, build the row" — task 4.4 didn't extract that because there was only one caller. A private `Create(...)` now holds it; each public factory adds only what makes it a payment or a refund (nothing extra vs. a required, length-checked reason).
- **The same response shape, opposite direction.** `RegisterRefundHandler` returns the exact `PaymentResponse` shape `RegisterPaymentHandler` already returns — `SubscriptionNetPaid`/`SubscriptionPaymentStatus` computed after the write. "Status recalculates" (the roadmap's own words) is just that number going down instead of up; no new response type was needed to prove it.
- **A list gets its own response, on purpose.** `PaymentHistoryResponse` looks like a trimmed `PaymentResponse` but is a separate type: `SubscriptionNetPaid`/`SubscriptionPaymentStatus` describe "the result of the payment/refund that was just registered", a question that stops making sense for a list of many historical rows, possibly from different subscriptions. Reusing `PaymentResponse` there would mean either computing a meaningless field for every row or leaving it always wrong.
- **An inner join is a filter, not just a shortcut.** `ListMemberPaymentsHandler` joins `payments` to `subscriptions` instead of filtering `payments.SubscriptionId != null` by hand — a payment with no subscription (a future cafe-order payment) has nothing to join to and drops out on its own, which happens to be exactly "this member's payments".
- **A parent id gets checked before its children are listed.** Both new list handlers confirm the member exists (`MemberErrors.NotFound`, `404`) before querying subscriptions or payments, the same check `AssignSubscriptionHandler` already made for a *write* — a list is read-only, but "no such member" and "no history yet" are still different answers.
- **My notes:**

---

## 4.6 — UI: subscriptions and payments

- **A dialog is a concept, not a component.** The roadmap said "dialog" for assign/renew and register payment, but this codebase's only precedent (`StaffPage`'s password-reset, `CreateStaffForm`) is a button that reveals a form in place — no modal exists anywhere and no shadcn `Dialog` had been added. Decided with the developer to keep it that way rather than introduce Radix `Dialog` for the first time; the same reasoning made the history section a manual button-group "tablist" (`PlansPage`'s active/inactive filter, generalized) instead of shadcn `Tabs`.
- **Closing a gap left on purpose.** Tasks 4.4 and 4.5 deliberately kept `NetPaid`/`PaymentStatus` off `SubscriptionResponse`, noting in this same journal that it was "deferred to whenever the UI explicitly needs it." This task is that moment: one field added to the response, six call sites each passing a real net-paid figure (`PaymentLedger.GetNetPaidAsync` for one row, a single grouped query for a whole page to avoid N+1). Reading the earlier entries turned "should this touch five files" into "yes, exactly these five, for exactly this reason."
- **Two labels beat one ambiguous one.** Every inline form's submit button first repeated its toggle button's own label ("ثبت پرداخت" opened *and* submitted a payment). Beyond being confusing for a screen reader user (two same-named controls), it broke `getByRole` in tests, which resolves by accessible name. Renaming submits to "تأیید …" (confirm …) fixed both at once — accessibility and testability were the same problem.
- **A calculated field's ambiguity, from a test.** `getByText("فعال")` failed with "found 3" the first time: the same subscription is shown by the current-subscription card *and* by its own row in the default-selected history tab underneath it, each with its own status badge, plus the member's own "فعال". Real duplication, not a test bug — fixed by asserting counts (`getAllByText(...).length`) instead of assuming one match, and reaching for `waitFor` where two independent queries race to render the same text.
- **`findBy*` waits for one render, not for "done."** `screen.findByText("اشتراک فعلی")` resolved instantly because that title renders identically in the loading, error and loaded states — so it never actually waited for data. The fix is waiting for something that only exists in the loaded state (a button that depends on the fetched data), the same lesson as the earlier `isPending`/`isSuccess` split.

### Follow-up fixes (post-4.6 UI review)

- **Two different "active" flags, one confusing label.** `Member.IsActive` (an account toggle, defaults to true) and a subscription's calculated `Active` status look like the same word next to a member's name, but selling requires the member to already be active (`Members.Inactive`), so defaulting new members to inactive would make the very first sale impossible. The fix here was not code — it was confirming with the developer that the badge is correct as documented in BUSINESS_RULES.md §2 and §4, and that no business rule needed inventing.
- **A one-click button that mutates is a bug waiting for a double-click.** "تمدید" called `useRenewSubscription` straight from `onClick`, so a second click (or an impatient tap) queued a second subscription — renew has no idempotency key, each call is a new sale. Every other mutating action in this card already opens a confirm panel first (Assign, Cancel, Freeze uses a disabled-state guard); Renew was the one exception, fixed by giving it the same `RenewSubscriptionForm` panel pattern so the API call only fires from an explicit "تأیید تمدید" click.
- **Show the computed result instead of re-deriving the rule.** The renewed subscription's start date depends on the member's whole subscription history (today vs. queued-after-latest-`EndDate`, plus the `Exhausted` edge case in §4) — logic that already lives correctly on the server. Reimplementing it in the confirm panel would be a second, driftable copy of a business rule with edge cases; instead the panel stays generic before confirming, and the success message reads the actual `startDate`/`endDate`/`status` off the mutation's own response.
- **The same duplicate-accessible-name trap, one task later.** Adding a per-row "ثبت پرداخت" button to the subscription history table recreated the exact ambiguity already logged above for "فعال": whenever a member has exactly one subscription, its row and the current-subscription card both show a same-named button. Fixed the same way — `aria-label` carries the disambiguating detail (plan name and date) while the visible button text stays short.
- **"Current subscription" is a display convenience, not a management scope.** The developer found the real gap: freeze an active subscription, then renew it, and freezing the *active* one becomes impossible — the card always shows the newest subscription by start date (a queued renewal, once one exists), and every action button on it (freeze, unfreeze, cancel, refund, payment) only ever targeted that one id. The fix moved every action that operates on an *existing* subscription onto that subscription's own row in the history table (`SubscriptionHistoryRow`), each calling the API with its own row's id. The card kept only Assign and Renew, the two actions that always create a *new* row, where "which subscription" is never ambiguous in the first place.
- **A table row can render two rows.** Each history row optionally renders a second `<tr>` directly beneath it (`colSpan` across every column) holding whichever form is open, by returning a fragment of two sibling `<tr>` elements — valid because `<tbody>` only cares that its children are eventually `<tr>`, not that each mapped item produces exactly one. This put the open form right next to the row it belongs to, instead of pooling at the bottom of the whole table below the pager regardless of which row was clicked, which was the developer's other complaint: nothing about the form even said which subscription it targeted.
- **Not every mutating button needs a confirm panel.** Freeze and unfreeze kept their original direct-`onClick` shape (no inline form) — unlike Renew, calling Freeze twice on the same subscription is not silently repeatable: the domain only allows freezing an `Active` one, so a second click after the first succeeds just fails cleanly with an error instead of doing something wrong twice. Cancel, refund and payment need a form regardless, because they need typed input (a reason, an amount).
- **The row-based fix did not touch what the summary card itself shows.** The developer's very next screenshot found the deeper version of the same bug: "current" picked the newest subscription by start date, so a cancel-then-resell history put a *cancelled* subscription on the card while the actually-active one sat further down, invisible above the fold. `pickCurrentSubscription` (`features/subscriptions/api.ts`) replaced that with an explicit priority — active or frozen wins outright; otherwise the soonest upcoming; otherwise the most recently ended — computed client-side over a generously-sized page (50) rather than a new backend endpoint, since the history table below remains the exact source of truth for the rare member who exceeds it. A "sort order" decision turned out to encode a business judgment (what does "current" even mean) that was worth writing down, not just picking arbitrarily.
- **Reformat the DOM value, not the React value.** The money-grouping input (`MoneyField`) tried `useController` first so the field could be "controlled" — same digits stored, reformatted for display — and every property read off the returned `field` object (`.value`, `.name`, `.ref`, `.onBlur`) tripped this repo's `react-hooks/refs` rule (`eslint-plugin-react-hooks` v7, the React Compiler ruleset), which treats a destructured object as ref-tainted once any of its properties feeds a `ref` prop. The fix stayed uncontrolled instead, matching every other field in the codebase (`register()` spread straight onto the `<input>`): reformat `event.target.value` in place before `register`'s own `onChange` ever reads it, so react-hook-form stores exactly what's on screen. That value (with separators and Persian digits) was already valid input — `amountProblem`/`normalizeAmount` were written to accept it by hand from the start.
- **A "sort order" question turned into a member-list feature.** The developer's read of the same screenshot was product-level, not just UI: front-desk staff mostly want to see who *owes* money, not each member's payment status one subscription at a time — most members pay in full up front, so a "current subscription paid?" column would rarely fire. `MemberResponse` gained `HasUnpaidSubscription` (BUSINESS_RULES.md §4: net paid below price), computed only by `ListMembersHandler` in two batched queries (subscriptions for the page's member ids, then a grouped payments sum — the same shape `ListMemberSubscriptionsHandler` already used for its own N+1 avoidance) rather than per-member round trips. A cancelled-but-unpaid subscription does not count: cancelling is already how the gym says it is not chasing that money. Every other `MemberResponse` path (create, update, get-by-id, activate) leaves the field `false` by default — it costs nothing there and nothing reads it there.
- **A locked build output means someone is running it.** `dotnet build` failed copying into `Gym.Api`'s `bin` folder mid-session — not a compile error, but a `Gym.Api.exe` the developer had left running (from testing the earlier fixes) still holding the file open. Checked with `Get-Process -Id` before touching it, and asked before stopping someone else's running process rather than assuming a locked file is safe to fight past.
- **My notes:**

---

## 5.1 — Lockers API

- **A fact the entity can't look up, so it's a parameter.** `Locker.MarkOutOfService(isOccupied)` needs to know whether the locker is occupied, but Domain has no EF Core reference and cannot query Attendance itself. The caller (the handler, which *can* query) works it out and passes it in — the same shape as `Subscription.ConsumeSession(today)` taking today's date instead of reading a clock.
- **Derived, not stored, and not fakeable either.** BUSINESS_RULES.md §6 says occupancy is derived from an open attendance, never stored. Task 5.2 hasn't added Attendance yet, so today there is no way for any locker to be occupied — `IsOccupied` is hardcoded `false` in `LockerResponse`, with a comment explaining that's the *correct* answer right now, not a placeholder being left broken.
- **One mapping, two shapes.** `LockerResponse.From(Locker)` builds the response from a tracked entity (used after a write); `LockerResponse.Projection` is the same mapping as a `LINQ` expression tree, which EF Core translates straight to SQL for reads (`GetLocker`, `ListLockers`) so the database returns only the columns needed instead of whole rows.
- **The same two race guards, a third time.** Duplicate locker numbers and concurrent edits reuse exactly the patterns from Members and Plans: check first for a friendly error, then catch the unique-index violation (`UniqueConstraintException`) for the race the check can't close; `xmin` (exposed as `Version`) catches a concurrent status change (`DbUpdateConcurrencyException` → `Lockers.ChangedConcurrently`). Writing it a third time is what turns a solution into a habit.
- **A check constraint the entity already enforces.** `Locker.CheckNumber` rejects non-positive numbers before anything touches the database; the migration adds `ck_lockers_number_positive` as well, so a hand-written `INSERT` can't sneak one past application code. A test inserts one directly with raw SQL to prove the database, not just the app, refuses it.
- **The frontend error catalogue is a real test, not a suggestion.** Adding `Lockers.*` error codes without a matching Persian entry in `web/src/lib/errors.ts` fails `ErrorCatalogTests` on the .NET side — a reflection-based test that lists every `Error` in Domain/Application plus every FluentValidation code and checks the frontend file mentions each one. It caught the omission here.
- **My notes:**

---

## 5.2 — Check-in

- **A placeholder from last task became real, not a new decision.** Task 5.1 hardcoded `LockerResponse.IsOccupied` to `false` because Attendance didn't exist yet. Adding Attendance here means that hardcoding was no longer the accurate answer — `LockerResponse.Projection` changed from a static field to a method that takes the open attendances as an `IQueryable<Attendance>` and closes over it in the expression tree, so EF Core still translates the whole thing to one SQL query with a correlated `EXISTS` subquery. `SetLockerOutOfServiceHandler` got the same fix: the `isOccupied` it feeds to `Locker.MarkOutOfService` is now a real query, not a hardcoded value. A pattern from 5.1's own learning note repeated: a column or field can exist a task before the feature that fully uses it, as long as the note says why.
- **A filtered index instead of an exclusion constraint.** Subscriptions needed a hand-written exclusion constraint (task 4.1/4.2) because "no two date ranges overlap" isn't expressible in EF Core's fluent API. "At most one *open* row per member" is simpler: `checked_out_at IS NULL` is an ordinary filter condition, so `HasIndex(...).IsUnique().HasFilter("checked_out_at IS NULL")` is enough, and Postgres enforces it exactly like any other unique index — no raw SQL in the migration, no deferred-constraint machinery.
- **A column before the feature that mutates it.** `Attendance.CheckedOutAt` exists from this task and is never set by any code in it — check-out and cancel are task 5.3. It has to exist now because both partial unique indexes filter on it; without the column there's nothing to filter on. Same reasoning as `Locker.IsOutOfService` existing before task 5.1 had a UI for it, just one layer earlier (schema before behavior, instead of behavior before UI).
- **Reusing a lock for a reason that wasn't originally about check-in.** `IAppDbContext.LockMemberAsync` was built in task 4.2 so two subscription sales for the same member can't both read the same calendar. Check-in needs the identical guarantee for a different reason — two check-ins can't both consume the last session — so `CheckInHandler` opens a transaction and takes the same lock before touching the member's subscriptions. The lock is about "changes to this member happen one at a time," not about subscriptions specifically, so it was already the right tool.
- **Reusing `ConsumeSession`'s errors instead of inventing new ones.** Check-in's precondition is "has an Active subscription," but the roadmap's own test list names specific reasons a subscription might not qualify: expired, frozen, exhausted. Rather than re-deriving those as new `Attendance.*` codes, the handler picks the member's latest non-cancelled subscription and calls `subscription.ConsumeSession(today)` — the same method `Subscription` already exposes — and returns whatever `Result` it produces. One rule, enforced in one place, told to two different call sites (selling a subscription and using one).
- **No `Result` on `Attendance.CheckIn`.** Every other `Create`-style factory in this codebase (`Locker.Create`, `Subscription.Create`) returns `Result<T>` because it checks a field-level invariant. `Attendance.CheckIn` has none — every precondition it depends on (member active, subscription active, no open attendance) is a fact about *other* entities that Domain cannot look up, so it's checked in the handler before `CheckIn` is ever called. The entity just records what already passed.
- **My notes:**

---

## 5.3 — Check-out, cancel, lists

- **One field closes two different stories.** `Attendance.Cancel` sets both `CancelledAt` *and* `CheckedOutAt` to the same moment. `CheckedOutAt` is what the partial unique indexes and every occupancy query (`LockerResponse.Projection`, the "currently inside" list) actually filter on, so a cancelled visit has to look closed to all of them without teaching each query a second condition. `CancelledAt` alone answers a narrower question — *why* it closed — for the one place that cares (the member's own history).
- **Resource address depends on whether the resource exists yet.** Check-in stays posted under the member (`POST /api/members/{id}/attendance/check-in`) because there's nothing to address until it returns one. Check-out and cancel address the attendance directly (`POST /api/attendance/{id}/check-out`) once it exists, the same split `SubscriptionsEndpoints` already made between selling (posted under the member) and freeze/unfreeze/cancel (addressed by the subscription's own id).
- **"Who and when" doesn't always need its own column.** BUSINESS_RULES.md says cancelling "marks the attendance cancelled (who and when)." *When* is `CancelledAt`, a real column, because the domain rule (the cancel window) needs it. *Who* is already on every entity for free — `Entity.UpdatedBy`, stamped by `AuditableEntityInterceptor` from `ICurrentUser` — so no `CancelledByUserId` was added. `Subscription.Cancel` made the identical call in task 4.1; this is the second time it came up, which is what makes it a pattern rather than a coincidence.
- **A second method on an interface that only had one.** `IGymCalendar` existed to answer "what day is it" (`Today()`). Filtering `Attendance.CheckedInAt` — a UTC moment — by a `DateOnly` range needed the inverse operation, turning a business day back into a UTC moment (`StartOfDayUtc`). It belongs on the same interface because it's the same responsibility (the one place that knows `Gym:TimeZone`), not a new concern bolted on.
- **Deliberately not adding concurrency protection here.** Every other mutable entity (`Member`, `Plan`, `Subscription`, `Locker`) carries an `xmin`-backed `Version`. `Attendance` still doesn't, even though `CheckOut` and `Cancel` are its first mutations. The roadmap gives concurrency races for this exact feature their own task (5.4: "two parallel check-ins... fix any issues found"), so adding a guard now would be solving a problem before the task whose job is to go looking for it. Task 5.2's member lock was different: double-consuming a session was 5.2's own correctness requirement, not a race deferred to later.
- **Two aggregates, one `SaveChangesAsync`.** Cancelling loads and mutates both an `Attendance` and its `Subscription` in one handler, then calls `SaveChangesAsync` once. No explicit `BeginTransactionAsync`: EF Core already wraps a single `SaveChangesAsync` in one database transaction, so both writes commit together or neither does, without reaching for the heavier transaction+lock pattern `CheckInHandler` needed for a different reason (serializing two *concurrent requests*, not two writes in the same request).
- **An ambiguous business rule, asked rather than guessed.** BUSINESS_RULES.md excludes cancelled attendances from "attendance reports" (§7, §12), but 5.3's own member-history endpoint isn't the Phase 9 report the rule was written for. Rather than write another "decided by Claude, pending review" note, this one was asked directly: history includes cancelled visits, marked by `CancelledAt`, because it's an operational audit view of one member, not a statistic. The difference from the standing "decided while away" notes elsewhere in BUSINESS_RULES.md is that the developer was here to ask.
- **A cross-field FluentValidation rule.** `From <= To` isn't a per-property rule, so it's `RuleFor(query => query)` with a `.Must(...)` over the whole record, plus `.OverridePropertyName(nameof(To))` so the 400 response still points at a sensible field — the same trick `CreateStaffValidator` already used for a full-name check that depends on more than one input.
- **My notes:**

---

## 5.4 — Concurrency tests

- **A lock can turn a race into an ordinary business rule.** The roadmap expected "two parallel check-ins for the same member... one gets 409," but tracing `LockMemberAsync` shows the second request physically blocks at `SELECT ... FOR UPDATE` until the first commits — by the time it wakes up, it just sees an already-open attendance and returns the same `Attendance.AlreadyCheckedIn` (422) as two *sequential* calls would. The database's unique index (which would answer 409) never gets a chance to fire, because the lock already resolved the conflict one layer up. Two different-looking outcomes — "prevented" and "detected" — are really the same safety net working at two different points, and a concurrency test has to trace which one a given precondition actually reaches.
- **No lock at all is sometimes the right call, if something else catches the miss.** The free-locker query in `CheckInHandler` takes no lock — two different members' check-ins never serialize against each other — so two transactions can both see the same locker as free before either commits. That is the genuine race: whichever `INSERT` loses hits the partial unique index on `locker_id` and the handler's existing `catch (UniqueConstraintException ...)` turns it into `Attendance.ChangedConcurrently` (409). Locking every locker row would remove the race but serialize unrelated members' check-ins for no reason; catching the constraint violation costs nothing until two people actually grab for the same locker at once.
- **A concurrency test can pass for the wrong reason.** `ShouldAllBe(status == Created || status == Conflict)` is true even if the race never actually happens in a given run — every response could just come back `Created` because the six requests happened to interleave without ever colliding. Before trusting the test, it was run several times with the status codes captured to a file: every run produced exactly one `Created` and five `Conflict`s, confirming real parallel HTTP requests against the Testcontainers Postgres instance genuinely overlap enough to hit the index, not just that the assertion is loose enough to always pass.
- **This task's "fix any issues found" had nothing to fix.** Both races were already handled correctly by code written in 5.2 (the member lock, and the `UniqueConstraintException` catch block) — 5.3's own learning note even predicted this task by name when it explained why `Attendance` deliberately has no `xmin` column yet. Writing the tests here didn't change behavior; it turned an implicit design decision into an explicit, regression-proof guarantee. A concurrency task doesn't have to find a bug to be worth doing.
- **My notes:**

---

## 5.5 — Background jobs

- **A job persisted in the database survives what an in-process timer doesn't.** A `Timer` or `IHostedService` loop forgets everything the moment the process restarts — if the API redeploys at 22:58, a 23:00 in-memory schedule never fires. Hangfire writes the job's *definition* to Postgres (`RecurringJob.AddOrUpdate`) and a separate polling loop reads it back, so the schedule survives restarts and deploys. This is the same reasoning refresh tokens are rows instead of server memory (task 1.3): anything that must outlive one process belongs in the database.
- **Cron needs a time zone, not just a time.** `Gym:ClosingTime = 23:00` alone is ambiguous — 23:00 in what frame? `RecurringJobOptions.TimeZone` (built from the same `IGymCalendar.TimeZone` that already computes "today") is what makes Hangfire fire at 23:00 *Tehran* time regardless of the server's own clock, the identical problem `GymCalendar.Today()` solved for business dates in task 0's very first ADR-adjacent decision.
- **A second interface gains a member for a caller nobody expected yet.** `IGymCalendar` had `Today()` and `StartOfDayUtc()`, both consumed by request handlers. Nothing in Application needed the raw `TimeZoneInfo` until the job *scheduler* — infrastructure code that runs once at startup, not a use case — needed to hand it to Hangfire. Same interface, same responsibility ("the one place that knows `Gym:TimeZone`"), a caller in a different layer.
- **A background job goes through the same audit path as everything else, on purpose.** `AutoCheckoutHandler` loads open attendances as tracked entities and calls `SaveChangesAsync`, instead of a faster set-based `ExecuteUpdateAsync`. The set-based version would silently skip `AuditableEntityInterceptor` (which stamps `UpdatedBy`) entirely, because it issues raw SQL outside the change tracker. The interceptor's own doc comment already anticipated this: "`ICurrentUser` is null for rows written by... background jobs, which act on nobody's behalf" — so `UpdatedBy = null` is the *correct*, already-designed-for answer, not a gap to work around.
- **One database, two schemas.** Hangfire's own job-queue tables live in a `hangfire` schema instead of the app's `public` one. Not a style preference: the integration test harness's Respawn reset is scoped to `SchemasToInclude = ["public"]` specifically so a per-test cleanup can never touch infrastructure bookkeeping it doesn't own — the schema split is what makes that scoping safe to add here without either tool needing to know about the other.
- **A design decision walked back within the same session.** The Hangfire dashboard was first mapped alongside Scalar with `.AllowAnonymous()` reasoning applied only in a code comment, not in code — `UseHangfireDashboard` is old-style branch middleware (matches on `HttpContext.Request.Path` directly), not a routed endpoint, so there is no `IEndpointConventionBuilder` to call `.AllowAnonymous()` on. It still got routed through `UseAuthorization()`'s fallback policy and answered 401. A quick manual smoke test (`curl -i /hangfire`) caught it before calling the task done; the fix was to move the mapping *before* `UseAuthentication`/`UseAuthorization` in the pipeline, so it never reaches the fallback policy at all. Lesson: a conditional environment gate and an authorization bypass are two different things, and only one of them was actually written at first.
- **A real business-rule gap, not a hypothetical one.** BUSINESS_RULES.md §0 listed `Gym:ClosingTime` as "still to decide" before this task started — the roadmap needed it and the docs said to ask, so the developer picked 23:00 Asia/Tehran before any code was written, and the decision was recorded back in BUSINESS_RULES.md's "Decided values" list the same way `MaxFreezeDaysPerSubscription` was in task 4.1.
- **"Restricted to Owner" was scoped down, deliberately and visibly.** The JWT-bearer-only auth model has no way to authenticate a plain browser navigation to `/hangfire` (no session cookie, no ambient credential) — solving that properly (a query-string token bridge, or a second cookie-auth scheme just for this one route) was judged bigger than this task's actual size. The dashboard is Development-only for now, the same gate Scalar and OpenAPI already use, and the roadmap checkbox says so explicitly rather than silently claiming full compliance.
- **My notes:**

---

## 5.6 — UI: front desk

- **Generated types are a snapshot, not a live view.** `web/src/lib/api/schema.d.ts` still described check-in-only Attendance from task 5.2 — three tasks and a dozen fields out of date, because nothing had re-run `npm run gen:api` since. The generator needs the API actually *running*; it's easy to finish a backend task, commit, and forget the frontend has no way to know the contract changed until someone tries to use it. The type system caught it immediately once this task started (`AttendanceResponse` had no `checkedOutAt` to read), which is the whole point of generating types from the OpenAPI document instead of hand-declaring them — a stale contract is a compile error, not a runtime surprise.
- **A shared presentational table takes a callback, not a hook.** `MembersTable` grew an optional check-in column (`onCheckIn`/`checkingInId`) rather than calling `useCheckIn()` itself, the exact shape `PlansTable` already used for `onToggleActive`/`busy`. The table stays a pure function of props either way; the host page (`HomePage`) owns the mutation and decides what "one-click check-in" even means on that screen, while `MembersPage` — the full directory, not the front desk — passes nothing and gets no check-in column at all, for free.
- **A cache invalidation that crosses a feature boundary, done explicitly.** Checking in doesn't just change attendance — it changes locker occupancy too, a different feature's cache. `features/attendance/api.ts` imports `lockerKeys` from `features/lockers/api.ts` and invalidates both after every mutation. The alternative (a generic "refetch everything" or a shared event bus) would hide *why* two features are coupled; the import makes the coupling a fact the compiler enforces, not a comment hoping someone remembers.
- **The same field read twice for two different questions.** "Is this member currently inside?" has no dedicated endpoint — it's answered by reading the *first* row of the member's own attendance history (already sorted newest-first by the API) and checking whether `checkedOutAt` is still null. One `GET .../attendance` call serves both the profile's "currently inside" banner and its history table below it, instead of two requests asking almost the same question.
- **Scope trimmed twice, both times on purpose and both times written down.** Attendance history became a second stacked `Card`, not a real `<Tabs>` component — that pulls in `@radix-ui/react-tabs`, off the approved list, for one screen that doesn't need real tab-panel semantics. Locker creation became one inline number field on `LockersPage`, not a separate `/lockers/new` route with React Hook Form and Zod, because Members and Plans need that machinery for multi-field forms with cross-field rules and this one doesn't. Neither shortcut was silent: both are named in the plan and in this note, the same way `AttendancePolicy`'s Development-only dashboard was named in task 5.5.
- **"Attempt, then explain" beats duplicating a business rule in the client.** The cancel-check-in window (30 minutes) and a locker's occupied-while-out-of-service rule are both enforced only server-side; every button that could hit either one is always shown, always clickable, and a rejection just surfaces the server's own Persian message through the same notice pattern every other mutation on this page uses. Teaching a form to also know `Gym:CancelCheckInWindowMinutes` would be a second copy of a rule that already lives in `Attendance.Cancel`, guaranteed to drift the day someone changes one without the other.
- **A test suite can prove a feature works without a browser.** This session's Chrome extension wasn't connected, so there was no literal click-through — but 23 new Testing Library tests render the *actual* `CurrentlyInsidePage`, `MemberProfilePage` and `LockersPage` components into real jsdom, fire real clicks, and assert on what a person would actually see, against a mocked network boundary. That is meaningfully different from a type-check passing: it is proof the UI text, the button labels and the state transitions are correct, just not proof of pixels. The dev server and Vite's `/api` proxy were confirmed serving and forwarding correctly against the real backend; what wasn't done was an authenticated interactive walkthrough, and the roadmap says so rather than implying more coverage than there is.
- **A button label collided with one that already existed.** The check-out button was first named "خروج" — identical to `AppShell`'s sign-out button — and `getByRole("button", { name: "خروج" })` matched both, failing a test with "multiple elements found" the moment it ran. Renamed to "ثبت خروج" ("record check-out"). A small reminder that accessible names are a shared namespace across the whole rendered page, not just within one component.
- **My notes:**

---

## 6.0 — Deployment decisions (planning session, no production code)

The question that started this was whether a gym that is entirely internal — Iranian server, Iranian SMS panel, members who never log in — breaks anything in the design. The answer was no: the application needed no change, but Phase 6 of the roadmap had been written against assumptions that turned out to be wrong, so this session rewrote Phase 6 and recorded the deployment shape as `docs/adr/0003-deployment-topology.md`.

- **"Does this break the architecture?" is answered by looking for external dependencies, not by reading the architecture.** The check was concrete: does any layer call a foreign service, does the frontend load anything from a CDN, does business logic read a clock the deployment controls? All three were already no — `client.ts` uses `window.location.origin`, fonts are self-hosted by rule, "today" comes from `IGymCalendar`. Decisions made for other reasons (same-origin so cookies behave identically in dev and prod; self-hosted fonts so the build is reproducible) turned out to be exactly what a locally-hosted deployment needs. That is the usual shape of portability: it is the accumulated absence of ambient dependencies, not a feature someone adds later.
- **Capacity planning means finding the one number that binds.** The first version of this plan treated 5 GB of disk as the constraint and built the whole phase around slimming things down. The real figure was 50 GB, and the binding constraint turned out to be 2 GB of RAM instead. The plan changed shape completely — not because the conclusion "don't run Seq in production" changed, but because its *reason* did, and a reason recorded wrongly is a decision nobody can revisit correctly later. ADR 0003 says "rejected on memory" specifically so that adding RAM is recognisable as the thing that reopens it.
- **A reverse proxy is what makes "one origin" true in production.** Caddy serving the React build and proxying `/api` to the API is the production twin of the Vite dev proxy, and `vite.config.ts` says so in a comment written back in task 0.7. The payoff is that CORS stays a development-only safety net instead of something the application depends on, and the `SameSite=Strict` refresh cookie works in both places for the same reason rather than by coincidence.
- **A `Secure` cookie is a deployment requirement, not just a flag.** `RefreshTokenCookie` sets `Secure`, so a browser will not store or send it over plain HTTP to anything but `localhost`. That single line decides that production must be HTTPS — there is no "we'll add TLS later" path that does not also mean weakening authentication. Constraints that propagate outward from a security choice like this are worth noticing early, because they are cheap to satisfy when planning and expensive to discover during a go-live.
- **Automatic certificates need a name, not an address.** Let's Encrypt issues for domains through a challenge that proves you control the name; a bare IP has nothing to prove control of in the ordinary flow. This is why the plan spends a domain registration rather than deploying to `https://<ip>`, and why the earlier on-premise plan had reached for Caddy's `tls internal` instead — on a LAN with no public name, a private CA whose root you install on a handful of machines is the honest answer. Different topology, different correct answer.
- **Build where the RAM is.** `dotnet publish` and `npm run build` each comfortably exceed a gigabyte, and running one beside a live Postgres on a 2 GB host invites the OOM killer to pick a victim mid-deploy — possibly the database. Building on the development machine and shipping the image with `docker save`/`docker load` costs one extra step and removes an entire class of deploy-day failure. Note the reason is memory, not disk: with 50 GB the *space* was never the problem.
- **An EF migration bundle is a self-contained executable, so the server needs no SDK.** `dotnet ef migrations bundle --self-contained` produces one binary that applies the migrations and exits. The alternative — migrating at application startup — is convenient and already ruled out in ARCHITECTURE.md, because two API containers starting at once would race each other through the same migration, and a failed migration would leave you with an application that boot-loops instead of one that simply has not been upgraded yet.
- **Containers do not automatically have a time zone database or ICU.** `InvariantGlobalization=false` needs ICU to format Persian dates; `Gym:TimeZone = Asia/Tehran` needs tzdata to resolve at all. Debian-based .NET images carry both, Alpine does not. The good news is that the startup validation of `Gym:TimeZone`, added long before there was a container, makes this fail loudly: the app refuses to start rather than quietly computing "today" in UTC and expiring subscriptions a few hours early.
- **A proxy makes every client look like one client.** ASP.NET reads `RemoteIpAddress`, which behind Caddy is always Caddy. The login rate limiter would then put every user in one bucket, and `UseForwardedHeaders` is what restores the real address from `X-Forwarded-For`. This was already written down as a task 11.2 item; it moved to 6.2 because the severity depended on the topology — sharing a bucket among three staff on a LAN is a nuisance, but doing it on a publicly reachable login endpoint is a defect.
- **A dump is not a replica, and a backup is not a backup until it has been restored.** What the gym's flash drive will hold is a `pg_dump` file: bytes that *can* become a database, after a deliberate manual step nobody has practised. Calling it "a second database" would be comfortable and wrong, which is why task 6.3 has "restore rehearsed" as its own checkbox and its own "Done when". The failure mode being defended against is not losing the file; it is discovering on the worst possible day that the restore command was never run.
- **Direction of connection is decided by NAT, not by preference.** The server cannot open a connection to the gym's computer, because that machine sits behind a router with no inbound route to it. So the backup copy is *pulled* from the gym side on a schedule, not pushed from the server. Whenever one side of a link is publicly addressable and the other is not, the addressable side is the one that gets connected *to*.
- **Design an interface against the provider's real constraint, not the one you wish it had.** Iranian SMS panels generally require a pre-approved template for service messages: you send a template id and named parameters, not a sentence. An `ISmsSender` shaped as "send this string" would have to be rewritten the day the real provider was wired up in task 10.3. A template-first interface still works if the panel happens to allow free text, but the reverse is not true — so when two shapes are not symmetric in cost, pick the one that survives being wrong.
- **Log rotation without a new package.** Dropping Seq in production could have meant adding `Serilog.Sinks.File`, which CLAUDE.md would require asking about. It did not: Serilog already writes to the console, and Docker's `json-file` driver rotates that with `max-size` and `max-file`. Reaching for a dependency to solve a problem the platform underneath already solves is a habit worth catching.
- **My notes:**

---

## Random locker assignment

- **Not all non-determinism needs injecting.** CLAUDE.md is strict that time is never read ambiently: `DateTime.Now` is banned and `TimeProvider` is injected, because business rules depend on the *exact value* — expiry, freeze days, which day a subscription starts — so a test has to pin it down. Randomness here looked like the same problem and is not. No rule depends on *which* locker a member gets; every free one is equally correct. There is nothing for a test to pin, so `EF.Functions.Random()` goes straight into the query and no new interface appears. The question to ask is not "is this non-deterministic?" but "does any rule depend on the value?"
- **A statistical assertion can be stronger than it looks.** `CheckIn_RepeatedVisits_DoesNotAlwaysPickTheSameLocker` draws ten times from five lockers and asserts more than one distinct number came back. That sounds flaky, but the odds of a false failure are 5⁻⁹ — about one run in two million — while the behaviour it guards against (ordering by number again) fails it on *every* run. A test does not have to be deterministic to be reliable; it has to have a failure probability far below the rate at which real bugs appear.
- **`EF.Functions` is the escape hatch that stays translatable.** `OrderBy(l => Guid.NewGuid())` or `Random.Shared.Next()` inside a LINQ query cannot be turned into SQL — EF would either throw or silently pull the whole table into memory and sort it there. `EF.Functions.Random()` exists precisely so the provider can map it, and Npgsql's `RandomTranslator` turns it into Postgres's `random()`. Worth checking the provider actually has the translator before relying on one of these, which is a two-second look inside the package.
- **Changing a rule means changing the file that owns it.** The lowest-numbered pick was not an implementation detail; it was written down as step 3 of BUSINESS_RULES.md §7. Editing the handler without editing that line would have left the source of truth lying, and CLAUDE.md says the file wins when they disagree — so the next person would have "fixed" the code back.
- **The concurrency guarantee was never in the ordering.** It was tempting to worry that random picking would break `CheckIn_ParallelForTheLastFreeLocker_NoLockerIsAssignedTwice`. It does not, because that safety never came from *how* a locker is chosen — it comes from the partial unique index on `locker_id where checked_out_at is null`. Random picking actually reduces collisions, since two simultaneous check-ins no longer both reach for locker 1. When a change feels like it threatens an invariant, the useful move is to find where the invariant is actually enforced.
- **My notes:**

---

## Two reported bugs: live plan name, and which subscription a check-in uses

- **Snapshot or live is a per-field decision, not a per-entity one.** `Subscription` copied four things from `Plan` at sale time, and the reported problem was that renaming a plan left old sales showing the old name. The fix was not "stop snapshotting" or "keep snapshotting" but splitting the four: the **numbers** (`Price`, `DurationDays`, `TotalSessions`) stay copied because they are what the member bought and a receipt has to keep saying so; the **name** is read live because it is only a label. Asking "what breaks if this changes later?" field by field gives a different answer for money than for text.
- **Deleting the duplicate is what makes the rule true.** Once the name comes from `Plan`, leaving `plan_name` on `subscriptions` would have been a column nobody reads and nothing updates — the next person to query the table directly would get the stale one. Dropping it in a migration costs the historical name, which is exactly what the decision gave up, and leaves one place that can answer "what is this plan called".
- **Changing a method signature is a cheap way to find every caller.** `SubscriptionResponse.From` gained a `planName` parameter rather than reaching for the plan itself. Six call sites stopped compiling, each had to decide where its name comes from, and `SubscriptionSeller` — which already had the `Plan` in hand — needed no query at all. A default value or a nullable would have let some of them quietly keep serving nothing.
- **The same rule implemented twice will drift.** The check-in bug was not a typo. The frontend's `pickCurrentSubscription` knew that an active subscription beats a later-starting queued one, and said so in a comment. The backend's check-in sorted by end date and took the first. Both were written deliberately; neither knew about the other. The symptom was the worst kind: the profile card showed the right subscription while the button next to it refused the member. `SubscriptionSchedule.InEffectToday` is now the one place that answers the question, and the frontend rule is a display concern layered on top of it rather than a second copy.
- **A test that never existed is more dangerous than a test that fails.** Every check-in failure mode had a test — expired, frozen, exhausted, no subscription. Nothing covered "active **and** queued", because that combination only appears when a member renews early, and the tests each set up one subscription. The gap was invisible in a green run.
- **A rule written for one moment may need to hold at another.** BUSINESS_RULES.md §4 already said an exhausted subscription must not make anyone wait, and `NextStartDate` implemented it — at the moment of sale. A member who bought the renewal *first* and used up their sessions *afterwards* hit the same situation from the other direction and was stranded. Extending the rule meant asking when it should apply, not just what it says.
- **Shipping a schema change is two steps, and the second one has no reminder.** Dropping `plan_name` was correct in the code and correct in the migration, and the whole suite stayed green — because the integration fixture builds a fresh Postgres and migrates it on every run. The development database was never migrated, so the running app inserted subscriptions without a column that was still `NOT NULL`, and every single sale answered 500. Green tests say the code and the migration agree with each other; they say nothing about the database on your machine.
- **The log had the answer in one line, and guessing did not.** Two rounds of reasoning about exclusion constraints and queued subscriptions produced plausible theories and no progress. One query against Seq returned `23502: null value in column "plan_name"`, which named the cause exactly. When a system already records what happened, reading that record comes before reasoning about what might have happened.
- **"Unexpected error" is a design failure, not just an unlucky message.** A pending migration is a precise, detectable state with a one-line fix, and the application presented it as a mystery on an unrelated screen. `PendingMigrationsHealthCheck` gives that state a name in the place built to report exactly this kind of thing: `/health` turns Unhealthy, lists the missing migrations, and says what to run. The cost of not doing that is paid by whoever hits it next, including on the production server after a deploy that forgot the bundle.
- **Invalidating a cache is part of writing the feature, not cleanup.** Promoting a queued subscription during check-in rewrites its dates, so the attendance mutations now invalidate the subscription caches too. Seven frontend tests started failing — not because the change was wrong, but because they had stubbed only the endpoint they were thinking about while the page had always called two. The failing tests were describing the page less accurately than the page described itself.
- **My notes:**

---

## Reported bug: "the subscription has not started yet" after a same-day renewal

- **Not every reported bug is a defect in the behaviour; sometimes the defect is in what the system *says* about it.** Refusing that check-in was correct: BUSINESS_RULES.md §4 says an exhausted subscription that only started today still covers today, so the renewal starts tomorrow — and `InEffectToday_ExhaustedOnItsFirstDay_DoesNotPromote` had been asserting exactly that all along. Separating "the rule is wrong" from "the explanation is wrong" before touching anything is worth the ten minutes: the first needs a business decision and a migration, the second needed one error code.
- **An error chosen by convenience tells the wrong story.** The handler reported the failure through `live.MaxBy(s => s.EndDate)`, which in this case is the queued renewal, so the front desk was told "the subscription has not started yet". Every word of that is true and the whole sentence is misleading — it sounds like the sale went wrong, when the answer the member needs is "come back tomorrow". Which error a handler returns is part of the feature, not a leftover from the last check.
- **A message may only promise what the code guarantees.** "The next one starts tomorrow" is safe to say here, and not by luck: the branch is only reached when the exhausted subscription was clamped to its own start date, which is today, so the queue moves up on the first check-in attempt tomorrow whatever start date was sold. Had the queued row's own `StartDate` been used for the sentence, the message would have named a date three weeks out that the promotion rule was about to overwrite.
- **Knowing where an invariant is enforced tells you the price of changing it.** "Just let the renewal start today" reads like a one-line change to `CloseExhaustedEarly`. It is not: no-overlap is a Postgres exclusion constraint, and `ck_subscriptions_dates` requires `end_date >= start_date`, so a zero-day subscription needs a migration on both and leaves history showing a row that ended before it began. That cost is exactly what made "fix the sentence" the better trade here — the situation it describes happens only when a member burns every session on the day they bought the plan.
- **My notes:**

---

## 2.4 — Member birth date (and the first Jalali date input)

- **A rule that needs a calendar cannot live in a validator, and here that is enforced by a test you would not expect.** "Not in the future" is meaningless without a today, and the gym's today is Asia/Tehran, not the server's — so BUSINESS_RULES.md §2 puts the rule in the entity and has the handler pass the date in. What makes it non-negotiable is `ErrorCatalogTests`: it collects every validator's error codes by calling `Activator.CreateInstance` on each one. A `CreateMemberValidator(IGymCalendar)` would throw `MissingMethodException` and fail an architecture test that has nothing to do with birth dates. The same shape already existed — `Members.PhoneNotMobile` needs libphonenumber, so it too arrives as a whole-request failure and `codeFields` puts it under the right box on the form.
- **A nullable column still gets a constraint, but only one an immutable expression can state.** `birth_date <= CURRENT_DATE` is the obvious database mirror of the rule and Postgres refuses it outright: `CURRENT_DATE` is not immutable, so it cannot appear in a `CHECK`. The database therefore keeps the half it can enforce — a fixed `>= DATE '1900-01-01'` floor — and that floor is not a weak version of the 120-year rule. It catches a different bug: a Jalali year (`1370-05-12`) written straight into a Gregorian column, which is exactly the mistake this whole feature invites.
- **Changing a signature is how you find every caller, and it is worth the noise.** `Member.Create` gained two required parameters and seventeen call sites stopped compiling. Giving them defaults (`DateOnly today = default`) would have compiled everything untouched and made `today` silently `0001-01-01` for any caller passing a real date — turning every birth date into "in the future". Fourteen of those call sites were the identical fixture line, which is why they became one `TestMembers.Seed` helper rather than fourteen edits that would need making again next time.
- **`toString` on a date is a locale bug waiting for a machine with different settings.** `tomorrow.ToString("O")` failed the build on CA1305. The fix was not to add a format provider but to delete the formatting: `System.Text.Json` already writes a `DateOnly` as `yyyy-MM-dd`, so the anonymous object can carry the `DateOnly` itself. Converting a value to a string before something that already knows how to serialise it is usually a step backwards.
- **Midnight is not a safe time to build a date, and this is the bug that would have shipped.** `new Date(y, m, d)` builds local midnight, and Iran moved its clocks *at midnight* through 1991–2005 and 2008–2022 — precisely the years member birth dates fall in. A date built at 00:00 on one of those nights lands on the day before, so a birthday would silently shift by one. Every `Date` the conversions build is at **noon**, which no time zone has ever skipped. `toISOString()` is never called on these values either, for the same reason.
- **A library that is lenient about impossible dates will happily invent one.** `date-fns-jalali`'s `newDate(1404, 11, 30)` does not refuse the 30th of Esfand in a common Jalali year — it rolls over into 1 Farvardin 1405. Without converting back and checking the parts match, the form would have saved a date nobody picked. The round-trip is three comparisons and it is the difference between "refused" and "wrong".
- **Two implementations of the same calendar is a fact to test, not a thing to avoid.** The profile page shows dates through ICU (`Intl` with `calendar: "persian"`); the edit box shows them through date-fns-jalali. Merging them was not worth it — ICU is already there and free, and the picker needs real arithmetic — but if a Node or ICU upgrade made them disagree, a member's profile and their edit form would show different birth dates. `toJalaliInput_AgreesWithFormatDate` is the tripwire.
- **The widget decides whether a field can stay uncontrolled.** Every other field in `FormField.tsx` is spread from `register()`, and `MoneyField` shows the trick that keeps a *formatting* field uncontrolled: rewrite `event.target.value` before `register`'s `onChange` sees it. That trick cannot work here, because the value (`1991-08-03`) and the display (`۱۳۷۰/۰۵/۱۲`) are different strings, and clicking a day in a popup fires no native `change` event at all. So this is the codebase's first `Controller` — placed at the call site, so `JalaliDateField` itself stays as ignorant of React Hook Form as its neighbours.
- **Replacing a library's input was the cheaper path, not the harder one.** `react-multi-date-picker` renders its own `<input>`, and its own typings say `id`, `name` and `placeholder` stop working the moment you use `render`. Using `render` anyway bought three things at once: the field keeps the `<label htmlFor>` and `aria-describedby` wiring that the existing tests assert and `getByLabelText` depends on; typed text is parsed by `toIsoDate`, the one conversion this app tests, instead of a second parser that does not know Arabic-Indic digits; and the clear button has somewhere to live.
- **A test that fails can be right about the code and wrong about the intent.** `JalaliDateField_Blur_SnapsTheTextBackToTheCommittedDate` asserted that deleting part of a date and tabbing away restored the old one. It failed, and the component was correct: once the text stops being a whole date the value must become empty, or the form would send a date the box no longer shows. The invariant worth keeping is "what is on screen is what will be sent", and the test was renamed to say that instead.
- **A warning you did not cause is still worth measuring before you mention it.** `npm run build` warns that the bundle is over 500 kB. Stashing the frontend changes and building again gave 600.63 kB against 690.04 kB — so the warning predates this task, and the calendar added about 89 kB to a chunk that was already too big. Two minutes of checking turned "I think this was already there" into a number.
- **A green test suite does not prove a dependency renders in a browser, and this one did not.** Every jsdom test passed — including one asserting the Persian calendar mounts — and `/members/new` still died with "Element type is invalid … got: object". `react-multi-date-picker` is CommonJS and puts its component on `exports.default`; Vitest's interop reads that and hands back the component, while Vite's pre-bundling hands a default import the whole module object. Two toolchains, two answers, and only one of them is what the user sees. The fix was three lines; the finding was that the test I trusted most — "the calendar really mounts" — was the one that could not see the bug.
- **The transformed module is the evidence; everything before it is theory.** Two rounds of reasoning about ESM/CJS interop produced plausible stories. Fetching `http://localhost:5173/src/components/FormField.tsx` from the running dev server ended it in one line: `const DatePicker = __vite__cjsImport4_reactMultiDatePicker;` beside `const DateObject = __vite__cjsImport4_reactMultiDatePicker["DateObject"]` — the named import resolved, the default one did not. When a tool rewrites your code, read what it wrote.
- **A verification that cannot fail is not a verification.** After fixing it, a throwaway page rendered the field in headless Edge and showed `۱۳۷۰/۰۵/۱۲` over `1991-08-03`. That only meant something after putting the broken import back and watching the same page report the exact error the user had. A check nobody has seen fail is a check nobody knows works.
- **My notes:**

---

## 4.7 — Open accounts: member debt, and who may cancel or refund

- **A calculated number needs one owner, not one implementation per screen.** Debt shows up in three places (the members list, the profile card, the check-in response) and each could have summed the subscriptions itself. `MemberDebt` in Application is the single answer, the way `PaymentLedger` already owns "net paid" and `PlanNames` owns "the plan's name now". The proof it was the right seam: `ListMembersHandler` got *shorter* — its hand-rolled two-query `HasUnpaidSubscription` batch was already this calculation, written for a boolean.
- **A boolean answered the wrong question.** `HasUnpaidSubscription` told the front desk *that* a member owed something. Once the gym runs open accounts, everyone owes something sooner or later, so the flag lights up for a member who is 10,000 Toman short and for one who never paid at all. The column had to become an amount, and that is an API change (`bool` → `decimal`), not a formatting change.
- **Adding a required parameter is a search for callers that the compiler runs for you.** `Cancel(reason, now)` became `Cancel(reason, today, now)` because "is this expired?" needs a date, and seventeen call sites stopped compiling. A default (`DateOnly today = default`) would have compiled everything and silently evaluated every cancellation against year 1, where nothing is ever expired — the rule would have been in the code and absent from the behaviour.
- **The tests that break tell you whether you understood the rule.** The old `Cancel_AnyStatusButCancelled_Succeeds` theory listed five states. Under the new rule three of them still pass, `exhausted` fails as `AlreadyUsed` and `expired` fails as `Expired` — and the existing fixtures produced exactly that split without being touched, because `InState("exhausted")` consumes sessions and `InState("expired")` does not. A rewritten test that needs new fixtures to pass is worth re-reading; this one only needed splitting.
- **Where a check sits decides whether it is a rule or a suggestion.** `RefundAfterUse` first went in above the transaction, next to the `subscription` already loaded there. That reads fine and is wrong: check-in takes the member's lock before consuming a session, so a visit starting at that moment would slip between the read and the refund. Moving the read under `LockMemberAsync` costs one small query and makes the invariant true rather than usually true.
- **Two ways to say "you cannot do that", and only one of them is honest.** The subscription row used to grey out buttons. Disabled tells the user "not now" for an action that will *never* be possible again on a finished subscription, and it hides the one that is — "ثبت پرداخت" stays for as long as anything is owed, whatever the status, because debt outlives the thing that created it. Rendering only the possible actions made the row's five `disabled=` expressions into five named conditions, each one the rule the API would answer with.
- **A fixture that cannot exist teaches the test nothing.** `queuedRenewal` inherited `usedSessions: 3` from the subscription it was spread from — an `Upcoming` subscription with three visits on it. Nothing had cared until a rule started reading that field. The fix was one line, but the lesson is that a fixture is a claim about the domain, and an impossible one quietly waits for the rule that will trip over it.
- **Verification has to reach the thing that changed.** Task 2.4 ended with a jsdom suite that could not see a browser-only bug, so this task's check-in was a real browser again — except the app needs a login and the seeded owner password had been changed. Rather than reset the developer's database, a throwaway page mounted the three changed components in headless Edge behind a stubbed `fetch`. The dumped DOM listed five `aria-label`s: the used subscription offering payment and freeze, the unused one offering cancel and refund, and the finished, settled one offering nothing at all. That is the rule, read off the screen rather than off the test.
- **My notes:**

---

## 4.8 — One money field for the whole app

- **A formatting field can stay uncontrolled; a field that *explains* its value cannot.** Task 2.4's note said `MoneyField` showed the trick for keeping a formatting field on `register()`: rewrite `event.target.value` before React Hook Form's `onChange` sees it. Adding the words underneath broke that, and not for a stylistic reason — the words have to be right before anybody types, and an uncontrolled input's initial value is put there by RHF through a `ref` after render, where no `onChange` ever fires. The plan *edit* form is where that showed: it loads a price of `900000` and would have shown a bare run of zeros with no words under it. Making the field controlled, exactly like `JalaliDateField` beside it, fixed the display and the words in the same move. The dividing line is not "does it format" but "does the field need to know the value".
- **Removing duplication is easy; knowing which half to remove is the work.** `normalizePrice` and `normalizeAmount` were character-for-character identical, and `payments/schemas.ts` carried a comment explaining that the copy was deliberate. Only the *spelling* of an amount merged into `normalizeMoney`. `priceProblem` and `amountProblem` stayed apart, because they answer to `Plans.*` and `Payments.*` codes and the frontend maps codes to Persian text — merging them would have meant one of the two forms reporting an error code the API never sends for it.
- **Validation that can be made unreachable beats validation that fires.** `priceProblem` still returns «قیمت نمی‌تواند منفی باشد.», and the plan form can no longer produce it: `moneyDigits` drops a minus before it reaches the box. The `{ price: "-1" }` row in `CreatePlanPage.test.tsx` had to go, replaced by a test asserting that typing `-900000` sends `900000`. A rule the user cannot break is better than a rule the user breaks and is then told off for — but the server-side code stays in `codeFields`, because the API is still entitled to say it.
- **`bigint`, not `number`, is what a `numeric(18,2)` actually is.** `SubscriptionHistoryRow` computed the amount still owed as `Number(price) - Number(netPaid)`. Two doubles, so `0.30 − 0.10` can land on `0.19999999999999998` and an amount near the sixteen-digit ceiling loses its last digits outright. `subtractMoney` converts both sides to whole hundredths as a `bigint`, subtracts, and puts the point back — eighteen significant digits, which a double runs out of at fifteen.
- **A rule can be unenforceable at exactly one point and still worth stating.** §13 says no money value is ever a JavaScript number. Everything typed now obeys it, and so does everything displayed. The read path cannot: the API serializes `decimal` as a JSON number, so `JSON.parse` has already produced a double before a single line of this code runs, and 4.8 was scoped "no API change". `formatMoney` and `isPositiveMoney` therefore accept `string | number` and convert back to a string immediately, which turns an invisible leak into one named boundary. Closing it properly is a `JsonConverter<decimal>` on the API — worth doing, worth not smuggling into a frontend task.
- **An accessibility wire is also a correctness wire.** The words line is the check against a miscounted zero, so it is in the input's `aria-describedby` alongside the error. That turned two existing assertions from `toHaveAttribute("aria-describedby", message.id)` into `toContain(message.id)` — the price box is now described by two things. The failing assertions were right that the attribute changed and wrong that it should hold only one id.
- **Hand-writing number-to-words is mostly deciding what people actually say.** The tables are twenty minutes of typing. The judgement is that ۱۰۰۰ is «هزار تومان» and never «یک هزار تومان», while ۱٬۰۰۰٬۰۰۰ *is* «یک میلیون تومان» — so the rule is "drop the یک when the scale word starts with هزار", which also gives «هزار میلیارد» for 10¹². And `amountInPersianWords` returns **nothing** rather than a guess for a half-typed amount or one with three decimals: a line under a money box that is not the amount is worse than no line at all.
- **My notes:**

---

## 5.7 — Cardio (هوازی) and gym service charges

- **The rule you argue against is sometimes one you wrote yourself.** §5's "there is no wallet and no credit balance" was marked *"Decided by Claude during this session; pending review."* When the developer proposed a wallet, the honest first move was to say that out loud rather than defend the line as settled. The trade-off that decided it: a wallet splits "money arrived" from "money earned", so Phase 9's revenue figure would have to choose between the deposit date and the allocation date; debt stops being the sum of items the breakdown can point at; and refunds gain a destination. The rule survived review, which is worth more than a rule nobody looked at twice — and §5 now records the reasoning so the question does not start from zero next time.
- **A void of a paid charge needs somewhere for the money to go, and "nowhere" is not an option.** Without a wallet, a voided charge that had been paid would leave the gym holding money for something it has decided is not owed. So the void writes refunds in the same transaction. The part that took thought was the payment *method*: asking the user is impossible on the cancel-check-in path, which voids charges as a side effect and has nobody to ask. Grouping the net paid **by method** and writing one refund per method answers it without input and without guessing — and it is also the more correct answer, because money goes back the way it came.
- **Where a check sits decides whether it is a rule or a suggestion — again.** `ChangeAmount` refuses once anything has been paid. Reading the payments above the transaction would have been a suggestion: a payment committing between the read and the save would leave a paid charge showing an amount nobody agreed to. Both it and the void read under `LockMemberAsync`, the same lock registering a payment takes. This is the second task in a row where that was the subtle part; it is becoming the house pattern rather than a one-off.
- **The one-target rule moved from a comment into the type system.** `Payment` gained a third possible parent, and `Create` was about to grow a second nullable `Guid?` parameter with a comment explaining that exactly one must be set. A private `Target` record struct with `Target.Subscription(id)` and `Target.ServiceCharge(id)` says it instead, and Phase 7 adds one factory rather than a third nullable. The check constraint in the database says the same thing; the difference is that now the C# cannot express the invalid state either.
- **A boolean flag that the API answers beats a rule the screen re-derives.** `ServiceChargeResponse.CanChangeAmount` is "the visit is open, nothing is paid, not voided" — three facts living in three tables. The frontend could have re-derived it from `voidedAt`, `netPaid` and the visit's `checkedOutAt`, and would then hold a second copy of a rule that belongs to the API. One flag means the screen and the endpoint can never disagree about what is still allowed.
- **A test that will not compile is better than a fixture that quietly lies.** `MemberDebtItemResponse` lost `SubscriptionId` for a kind-tagged `Id`, and the .NET tests stopped compiling — good. The frontend's `debtItem()` fixture kept its old `subscriptionId` field and every test still *passed*, because TypeScript accepted the extra property and the component simply read `undefined`. The green suite was measuring nothing. Typing the fixture as `DebtItem` rather than letting its return type be inferred is what turned that back into a compiler error.
- **`tsc --noEmit` and `tsc -b` are not the same check, and only one of them is the build.** The frontend type-checked clean and the tests were green while three real type errors sat in the code, including a renamed field on `PaymentStatusBadge`. `npm run build` runs `tsc -b`, which walks the project references; `npx tsc --noEmit` at the root did not. The lesson is not about a flag: it is that the check to trust is the one CI runs.
- **A generated type can be nullable for a reason that has nothing to do with it.** `ServiceChargeKind` came back from openapi-typescript as `"Cardio" | null`, because the enum is used as an optional field on two responses and the generator marks the shared component nullable rather than the two usages. `NonNullable<...>` at the one place the frontend names the type is the honest fix: the null belongs to "this row is not a service charge", not to the kind itself.
- **Writing the test for a rule is what found the hole in the screen.** "Debt outlives the thing that created it" (§5) was already implemented in the API — a closed visit's charge still takes a payment. The test asserting it from the UI failed, because the member profile only renders the charge box for the *open* visit, and a finished visit had left that card. Nowhere on any screen could that money be collected. The fix was to give the attendance history row the full box for closed visits and leave the open one to the card above it. The API was right the whole time; nobody could reach it.
- **My notes:**

---

## 6.1 — Production image and compose

- **A Dockerfile is a build recipe, a compose file is a running recipe.** The Dockerfile says how to make an image (`dotnet publish`, then copy the result into a small runtime image); `docker-compose.prod.yml` says how images run together (ports, memory, restart, health). Keeping them apart is why one image can run on your laptop and on the server unchanged.
- **Multi-stage build.** The SDK image (compilers, about 1 GB) builds the app; only the published output is copied into the much smaller `aspnet` runtime image. The final image never contains source code or build tools.
- **Layer caching decides how fast a build is.** The `.csproj` files are copied and restored before the source, so a code change reuses the cached restore layer instead of downloading every package again. Same idea for `package-lock.json` and `npm ci` in the web image.
- **The build context is the repository root.** The projects share `Directory.Build.props`, `Directory.Packages.props` and `global.json`, and a Dockerfile can only `COPY` from inside its context. `.dockerignore` keeps `bin/`, `obj/`, `node_modules`, `.env` and `.git` out of it.
- **A healthy container is not the same as a running one.** `depends_on: condition: service_healthy` makes the API wait for `pg_isready` and Caddy wait for `/health`. `/health` also reports pending migrations, so an API against an unmigrated database never becomes healthy and Caddy never starts: deploy order is migrate, then start.
- **A minimal image has no `curl`.** The `aspnet` image is Debian but ships neither `curl` nor `wget`, so the health probe is a hand-written HTTP request over bash's `/dev/tcp`, the same trick as the Seq probe in the dev compose file.
- **`${VAR:?message}` fails at `up`, not at 3 a.m.** A missing secret stops compose with a readable message instead of starting a database with an empty password.
- **Defaults in the file, sizes in `.env`.** Memory limits and Postgres tuning are `${VAR:-default}`, so a server with more RAM is a change to `/opt/gym/.env` and not to a tracked file.
- **A limit somewhere is a limit everywhere.** `max_connections=50` looked like a Postgres setting, but Hangfire's default of 20 workers held 24 idle connections, leaving the API's own pool under half. Checking `pg_stat_activity` found it; `WorkerCount = 2` fixed it (24 connections became 6).
- **Persist the certificates.** The `caddy-data` volume holds the issued Let's Encrypt certificate. Without it every recreate asks again, and Let's Encrypt rate-limits repeated requests.
- **Verify on the real image.** A green `dotnet test` runs the app on your machine, not in the container. The smoke test found the things only the image can show: the timezone resolves, the Secure cookie is set through HTTPS, `/hangfire` and `/openapi` are not reachable, and the whole stack idles at about 225 MB.
- **My notes:**

---

## 6.2 — Release process

- **Trust a header only from whoever is allowed to set it.** `X-Forwarded-For` is just text a client can write. The API believes it only when the connection comes from Caddy's network; from anyone else the header is ignored, so nobody can invent a new address per request and dodge the login limit. The test that proves this (a sender outside the network forges the header and still hits the limit) matters more than the one that proves the happy path.
- **Prove a test can fail.** After the forwarded-headers tests passed, the middleware was removed on purpose and one test turned red. A test that cannot fail proves nothing; it takes ten seconds to check.
- **A test can stand in for the network.** The test server has no peer address, so a small `IStartupFilter` gives every request one, playing Caddy's part. Same idea as the fake `ssh` used to rehearse the deploy: replace only the thing you cannot have, run everything else for real.
- **Rehearsing found what reading could not.** The migration bundle looked like "just run it with a connection string". Running it showed it boots the whole application host and fails without the JWT key. Nothing in the docs said so. Run the real thing once before trusting the plan.
- **One block of settings, two consumers.** A YAML anchor (`&api-environment`) feeds both `api` and `migrate`, so the two cannot drift. Shared configuration in one place is the same principle as one `Policies.cs` for authorization.
- **Migrate before you start, and never at startup.** If the migration fails, the old containers are still running and the new version never started. Migrating inside the app on boot would risk a half-started new version against a half-migrated database.
- **Rollback is not time travel.** Going back to the previous image does not undo a migration. That is why a migration should add before it removes: one release where old and new code both work is what makes the rollback safe.
- **A script's error message is its user interface.** `server.sh` says "`.env` has mode 644; run chmod 600" and "no previous release recorded" instead of failing somewhere deep. The person reading it will be you, at night, on a server.
- **Only record a rollback target that exists.** The first rehearsal stored the placeholder `latest` as "previous" and offered a rollback to an image that was never there. State that can be wrong should be checked when it is written, not when it is used.
- **My notes:**

---

## 6.3 — Backups

- **A backup you have not restored is a hope, not a backup.** The rehearsal destroyed the members table, ran `restore --yes`, and checked that the three members, the changed owner password and `/health` all came back. Writing the dump script was twenty minutes; that check is the actual task.
- **Write to a name nobody looks for, then rename.** The dump goes to `.gym-*.partial` and becomes `gym-*.dump` only after `pg_restore --list` can read it. A rename is atomic, so the pull script can never download a file that is still being written, and a failed dump never looks like a backup.
- **Verify before you trust, at both ends.** The server checks the dump can be read back; the Windows script checks the downloaded size against the server's before renaming. Each is one cheap line, and each catches a failure that would otherwise be found on the worst day.
- **Rotation must know what it may delete.** It removes only `gym-*.dump`. The `pre-restore-*` safety copies and the log sit in the same folder and survive; the test put a `pre-restore` file in the folder on purpose to prove it.
- **Pull, not push, and give the puller almost no power.** The gym computer is behind a router, so it cannot be pushed to. The account it logs in as is not in the docker group and cannot read `.env`: if that PC is stolen, the thief can read backups and nothing else on the server. Least privilege is a design choice made before the incident.
- **A destructive command needs a way out and a speed bump.** `restore` demands `--yes`, and it takes a `pre-restore` dump first. The dangerous stretch is between `DROP DATABASE` and the end of `pg_restore`; the script says exactly where the old data is if that stretch fails.
- **Exit codes are a user interface for schedulers.** Task Scheduler shows only a number. 0 is fine, 1 is failure or a stale backup, 2 is "saved, but no flash drive". Being stale counts as failure on purpose: the most dangerous backup problem is the job that quietly stopped running.
- **Match the tool to the machine that runs it.** The server is Linux, so bash; the gym's computer is Windows, so PowerShell 5.1. Trying to share one script would have made both worse. Windows PowerShell 5.1 has no `&&` and no `?:`, so the script avoids them.
- **Rehearsing with stand-ins is honest only if you say what they stand in for.** `ssh`, `scp` and a file mode were faked; the scripts, Docker, Postgres and PowerShell were real. What is still unproven (the real SSH key, cron, the `gymbackup` account) is written down as unproven.
- **My notes:**

---

## 6.1–6.3 review — re-checking what was already "done"

- **Re-reading finds typos; re-running finds bugs.** Every one of these was invisible on the page and obvious the moment it ran. The scripts had already been rehearsed end-to-end and still held four real defects, because the rehearsal only ever walked the happy path.
- **`set -e` does not cover functions; `set -E` does.** The `ERR` trap in `restore` was never firing, so the one message naming the `pre-restore-*` dump — the whole point of taking it — was dead code. A safety net nobody tested is not a safety net.
- **Test the failure path of the failure path.** The trap was cleared halfway through `restore`, so a failure *after* the data was back left the gym's system stopped in silence. Found only by deliberately breaking `efbundle` mid-restore.
- **A security check can be wrong in the safe direction and still be wrong.** `[ "$mode" = "600" ]` rejected mode 400, which is stricter. The property that matters is "group and other can read nothing", so that is what the check now tests.
- **The docs said root-owned; the script needed user-owned.** `sed -i` on a root-owned `.env` as a non-root deploy user fails with a permission error part-way through a release. Two documents agreeing with each other is not the same as either agreeing with the code.
- **Order writes so a failure cannot lie.** `.previous_tag` was written before the migration ran, so a release that died on its migration recorded the still-running version as the rollback target. State that records "where to go back to" must be written only once going forward has actually happened.
- **One variable, two consumers, no drift.** The subnet was typed in twice with a comment asking a human to keep them in step. `${GYM_SUBNET}` removes the instruction by removing the possibility.
- **Run Linux things on Linux.** Git Bash on NTFS cannot represent mode 600, so the mode logic was checked inside a `debian` container. Testing a Linux script on Windows proves the syntax and nothing else.
- **My notes:**

---

## 6.0 — Deployment decisions and prerequisites

- **Prove the new way in before closing the old one.** The new user's key login was tested in a second window while the root session stayed open, and only then were passwords and root login switched off. Every lockout on a fresh server comes from doing those two in the other order. The provider's console is the last resort, and the time to find that button is before you need it.
- **A password is what a human can remember; a key is what a computer can't guess.** Roughly 50 bits against 256. Once `PasswordAuthentication no` is set, the thousands of guesses in the journal stop being a risk and become noise.
- **In `sshd_config` the first value wins, not the last.** The drop-in directory is read alphabetically, so the hardening file is named `00-` to sort ahead of anything the provider left there. And what matters is `sshd -T`, the merged effective configuration — not the file you just wrote.
- **`PasswordAuthentication no` alone is not enough.** PAM can still offer an interactive prompt that is a password in everything but name, so `KbdInteractiveAuthentication no` closes the same door from the other side.
- **Match the defence to the workload.** `ufw limit 22/tcp` blocks six connections in 30 seconds, and `release.sh` makes about five: ssh, three scp, ssh. That firewall would have blocked its own deployments, intermittently, looking like a network fault. `fail2ban` reacts to failed *logins* instead, which is the thing actually worth counting.
- **Docker bypasses the firewall.** A published container port is reachable from the internet whatever `ufw status` says, because Docker's rules sit in a chain consulted first. Proved it by accident: an nginx container answered from outside on a port nothing was told to allow. This is why Postgres has no `ports:` — on a server, publishing a port *is* opening it.
- **Diagnose before you change.** `Total failed: 0` looked broken. It had an innocent explanation — the counter resets on every restart, and four restarts had happened — and changing the config first would have meant debugging two problems. Two deliberate failed logins settled it in one minute.
- **Test the mechanism, not the configuration.** `fail2ban-regex` proved the patterns matched history; it could not prove the running jail was reading anything. Only a real failed login, followed by a counter moving, proves the path end to end. Same lesson as restoring a backup rather than admiring the dump file.
- **Swap is not extra RAM.** It exists so a memory spike degrades into slowness instead of the OOM killer picking the largest process, which here would be Postgres. That is why 2 GB is right and 4 GB would be worse: more room to thrash before dying.
- **Test `/etc/fstab` before the reboot that depends on it.** `swapoff` then `swapon -a` exercises the line you just wrote. A malformed `fstab` is discovered at boot, when the only way in is the provider's console.
- **The host's timezone is a label for humans; the app's time comes from its own configuration.** Moments are UTC `timestamptz` and business dates come from `IGymCalendar` reading `Gym:TimeZone`, so `timedatectl set-timezone` changes nothing in the application. It was changed anyway because `backup.sh` names dumps with the host clock — on UTC, the 03:00 Tehran dump carries the previous day's date, and picking the wrong night's backup is a bad way to learn that.
- **`ClockSkew = TimeSpan.Zero` is about steps, not drift.** One process issues and validates the tokens, so a clock that is steadily wrong harms nothing. What zero tolerance removes is the cushion that hides a sudden correction after a long unsynchronised stretch — which is why "NTP service: active" matters more than being right at this instant.
- **DNS has three layers, and the response code names the one that is broken.** `NXDOMAIN` with the TLD's own SOA means no delegation at the registry; `REFUSED` from the delegated nameserver means that server does not hold the zone; `NOERROR` with no answer means the record is missing. Reading the code turned "my domain doesn't work" into one fault at the DNS provider, with evidence good enough for a support ticket.
- **One canonical hostname, because cookies are scoped to a host.** Serving the app on both domains would give staff a separate session per name and sign them out when they typed the other one. The second domain redirects instead — six lines of Caddy config.
- **Compose interpolates variables inside `.env`.** A `$` in the Postgres password becomes part of another variable name, and the database silently receives something other than what the file shows. Generating letters-and-digits secrets avoids a failure whose cause is invisible.
- **`umask 077` before creating a secrets file, not `chmod` after.** The file is then never briefly world-readable, instead of being fixed once it already exists.
- **The `docker` group is root by another name.** A member can mount the host's filesystem into a container. Fine for the deploy user who already has `sudo`; deliberately withheld from the backup account.
- **Trust the kernel's numbers over the provider's label.** The panel said 4096 MB; `free -h` and `df -h` confirmed it, and the memory sizes were already variables in `.env`, so a machine twice the planned size cost one edit instead of a rebuild. Configuration that is a variable is configuration that survives being wrong.
- **The one thing no backup contains is `/opt/gym/.env`.** The nightly dump holds the database; the password and signing key live only in that file. A copy of it, kept apart from the dumps, is part of the backup plan rather than an afterthought.
- **My notes:**

---

## 6.5.1 — Lockers for the front desk

- **A group-wide authorization default is a decision nobody makes again.** Every locker endpoint was Owner-only because the whole `MapGroup` carried `RequireAuthorization(Policies.OwnerOnly)` once, written when the assumption was that staff would never browse lockers. The assumption aged; the policy did not, and nothing forced anyone to look at it again. Naming the policy on each endpoint costs five lines and makes every future endpoint an explicit choice rather than an inheritance.
- **The comment that explains a rule is also the thing that outlives it.** The file's own summary said staff "never need to browse the list, because check-in picks a locker itself". That was true and helpful — and it was still sitting there being wrong. When a rule changes, the prose defending it has to change in the same commit, or the next reader trusts it.
- **Derived data stays derived.** "Whose is locker 1?" could have been a `HolderMemberId` column on the locker, kept in step by check-in and check-out. It is a correlated subquery instead, for the same reason occupancy already was: two places recording the same fact eventually disagree, and the open attendance is the one that cannot be wrong.
- **A computed property beats a parallel field.** `IsOccupied` used to be a stored parameter of the response that the caller passed in beside the holder. Now it reads `OccupiedByMemberId is not null`, so "occupied but nobody holds it" cannot be expressed at all. Making a bad state unrepresentable is cheaper than testing that it never happens.
- **Hiding a button is not authorization.** The create form is hidden from staff so the screen does not offer what would fail; the API refuses the request regardless. Two different jobs — one is courtesy, the other is the rule — and the test suite checks both separately.
- **Tests that assert the old rule are part of the rule.** Four tests said staff get `403` on the locker list. They were not obstacles to route around: they were the previous decision, written down. Rewriting them to assert `200` is how the change gets recorded where it will be noticed.
- **My notes:**

---

## 6.5.2 — The "currently inside" board, one row one line

- **A form inside a table cell is a layout decision disguised as a component.** `ServiceChargeBox` was written for the member profile, where a form that expands in place is fine. The same component then went into two tables, and a row grew to three lines. Nothing was wrong with the component; it was right for one of its three homes. Moving the forms into a dialog fixed all three at once — and the cafe, which wants the same slot, now inherits a pattern that scales instead of a column that does not.
- **The row that grows is the design problem; the dialog is just where the form went.** The rule written into BUSINESS_RULES.md is "a row is always one line", not "use a dialog". A rule about behaviour outlives the widget that implements it.
- **`role="status"` is a shared namespace.** The hidden live region added to the charge box claimed the role that each page already used for its own message, and `findByRole("status")` started returning a hidden empty span from the first table row. `aria-live="polite"` announces just as well without claiming the role. Roles are global to the document, so adding one inside a repeated component means adding one per row.
- **A dialog is labelled by its title, so the title is an accessible name too.** Titling the dialog "مبلغ هوازی" while the field inside it carried the same label made `getByLabelText` ambiguous. The fix improved the UI as well: the title now says the action ("افزودن مبلغ هوازی") and the field keeps the noun.
- **The board dropped the status badge for the reason it was asked for.** Check-in refuses a subscription that is not usable today, so a status column here would read "Active" on every row forever. The useful signal is proximity to running out, which is why the row carries a low-sessions and near-expiry mark instead. A badge that never varies is decoration.
- **A progress bar needs a denominator.** An unlimited subscription has none, so `SessionsBar` says "نامحدود" rather than drawing a bar that would be a lie either full or empty. The type says it too: `total` is nullable, so the unlimited case cannot be forgotten.
- **Thresholds are business rules, not magic numbers.** "Three sessions" and "five days" came from the Owner and are written in BUSINESS_RULES.md §7, next to a note that Phase 10's SMS reminders must be configured with the same numbers — otherwise the desk and the member's text message would disagree about what "running out" means.
- **The generated API types widen integers to `number | string`.** The shared component takes the wide type and narrows it once, rather than making every call site remember a `Number(...)`. Normalising at the boundary of a component is the same idea as normalising at the boundary of a system.
- **`Attendance.SubscriptionId` made a hard question trivial.** The board could have re-derived "the subscription in effect today" and occasionally disagreed with the check-in that actually consumed the session. The attendance already names the subscription it used, so there was nothing to derive. When a fact is already recorded, the work is finding it, not computing it.
- **My notes:**

---

## 6.5.0 — Panel subdomain and a public page

- **A login form is not a front door.** Anyone typing the gym's domain met the staff login screen, and search engines were free to index it. The fix is not to hide the panel but to stop it being the apex: the gym's name serves the gym's page, and the application gets a host of its own.
- **A subdomain, not a path, and the cookie is the reason.** The refresh cookie is scoped to one host, so on `example.ir/panel` it would be set on the public domain and travel with every request to the public page. On `panel.example.ir` it cannot. The rest — separate rate limits, `noindex` on one host only, a public page that survives the API being down — follows from the same separation.
- **The plan said redirect the second domain to the panel; building it showed that was backwards.** Whoever types the gym's `.com` is a visitor, not a receptionist. Sending them to a staff login form is exactly what this task existed to prevent. The roadmap entry now records the change and why, because a plan that was quietly departed from teaches nobody anything.
- **The public page has no JavaScript and never calls the API, on purpose.** It keeps serving during a release, a migration or a database outage. The cheapest way to make something reliable is to give it nothing to depend on.
- **Ship the code and flip the switch as two separate acts.** The new image, released against the old `.env`, changes nothing a user can see: `PUBLIC_DOMAIN` is unset and `DOMAIN` still names the old host. So a broken build is discovered in a harmless release rather than in the five minutes before the gym opens. The disruptive step is then three lines in a file.
- **`X-Robots-Tag: noindex` is tidiness, not defence.** It asks well-behaved crawlers to stay away. It stops nobody else, and saying so in the comment keeps the next reader from mistaking it for a control.
- **Smoke-test the config, not the diff.** A Caddyfile is not covered by any test suite, so the whole production stack was built and run locally with `DOMAIN=localhost` and all four names exercised with `curl --resolve`. Reading the file proves the file; running it proves the deployment.
- **My notes:**

---

## 7.1 — Cafe products and categories

- **Asking the Owner first deleted half the task.** 7.1 was written as "products and stock": a `StockMovement` ledger, a non-negative stock constraint, purchases and adjustments with reasons. One question — what unit is stock in? — got the answer that the gym does not count stock at all and does not want to. The cheapest feature is the one that is never built, and the only way to find it is to ask before writing code, not after.
- **A rule that changes has to change in the source of truth, not just in the code.** BUSINESS_RULES.md §8 still said "stock changes only through the StockMovement ledger". Deleting that paragraph and writing down what replaced it, with the date and who decided, is what stops the next session from re-adding a stock column because the document said so.
- **Permissions are a table, and a phase can rewrite a row of it — twice in one day.** "Products and categories: Owner only" first became two rows (products for both roles, categories Owner-only), and then one row again when the Owner said staff have no restriction in the cafe at all. Splitting first was not wasted: the second change was one policy name, because nothing had been built on the assumption.
- **One policy per endpoint, even when a whole file shares it.** Products and categories still live in two endpoint files, and each names `StaffOrOwner` rather than inheriting a default. The names are what a future reader edits when the rule moves again, and this rule moved twice before the task was finished.
- **A flag's name in the code and its name on screen are allowed to differ.** `IsActive` reads as موجود / ناموجود at the desk, because the gym counts no quantities and this switch is the only thing that says whether something can be bought today. The rule is written down in BUSINESS_RULES.md; the column keeps the name every other entity here uses.
- **A derived answer beats a copied one.** Switching a category off could have written `IsActive = false` onto each of its products. Then switching it back on would have to remember which ones were off before — and it could not. "Sellable" is read as both switches together instead, so the shelf comes back exactly as it was. Same reasoning as occupancy in 6.5.1: the fact that cannot drift is the one nobody stores twice.
- **A filter means what the caller needs, not what the column says.** `GET /products?isActive=true` asks "can this be sold now", which is false for a switched-on product under a switched-off shelf. Naming the concept once, in the query's own documentation and in the response's `IsSellable`, is what stops each screen inventing its own version of the question.
- **Snapshots are what make an editable price safe.** Staff can change a price because an order copies the name and the price when it is rung up, exactly as a subscription copies its plan. Without that copy, editing a price would rewrite history, and the permission could not have been given at all.
- **Deleted, or deactivated — decide by asking what points at the row.** A product is deactivated forever, because orders reference it. A category is a heading with no financial history, so it can be deleted, but only while no product uses it. Same table shape, opposite lifecycle, and the reason is the reference, not the importance.
- **A pre-check and a constraint answer the same question at two different moments.** `DeleteProductCategoryHandler` asks whether the category is empty, and then catches the foreign-key violation for the product that was added a millisecond later. This task added `ForeignKeyConstraintException` alongside the existing `UniqueConstraintException`, so a race answers 409 instead of 500 — Application still knows nothing about Postgres.
- **`numeric(18,2)` money arrived by copying the rule, not the code.** `Product.CheckPrice` is `Plan.CheckPrice` with this feature's own error codes, so the Persian message names the field the user was typing into. Sharing the implementation would have shared the message too.
- **Generated API types are shared ground.** Regenerating `schema.d.ts` pulls in everything the running API exposes, including another branch's half-finished endpoints. Running it mid-way through someone else's task broke the frontend build, and the right move was to revert the generated file and leave the regeneration to the task that actually needs it (7.4).
- **A test that only passes for part of the day is a broken test.** `CurrentlyInsidePage.test.tsx` built an expiry date from `Date.now()` in UTC while the board counts days in the gym's time zone, so it failed between midnight and 03:30 local time. Anchoring the fixture to `gymToday()` — the same clock the code uses — is the fix; "it passes on my machine at 2pm" is not a property worth keeping.
- **My notes:**

---

## 6.5.3 — Single-session entry (تک‌جلسه‌ای), the rules and the API

- **The expensive part of a feature is the list of rules it has to be invisible to.** The entity change was one bool and the migration was one afternoon; the work was the five places that order a member's calendar — the queue, the exclusion constraint, the exhausted-promotes-the-queue rule, the freeze shift, and the board's attention thresholds. Each one was a different way for a single visit to rewrite something the member had already paid for.
- **The worst bug in this task would have changed data, not behaviour.** Selling a single visit to a member whose pack had run out of sessions called `CloseExhaustedEarly`, which sets that pack's `EndDate` to yesterday. Nothing errors, nobody is refused, and the member quietly loses the rest of their term. Tests that assert "nothing else moved" are the only ones that catch this class of bug — which is why most of `SingleSessionSubscriptionTests` asserts about the *other* subscription.
- **A flag that a database constraint reads has to live on the row it constrains.** The exclusion constraint is on `subscriptions` and cannot join to `plans`, so `IsSingleSession` is snapshotted at the sale rather than read through `PlanId` the way the plan's *name* is. The same conclusion §4 already reached for price and duration, arrived at from the opposite direction: not "history must not change" but "the constraint cannot see that far".
- **Relaxing an invariant means writing down which one you kept.** The condition went from `WHERE (cancelled_at IS NULL)` to `WHERE (cancelled_at IS NULL AND NOT is_single_session)`. "We made the overlap rule weaker" is not something a reviewer can check; "two memberships still never cover the same date, and that is now the whole of the rule" is.
- **A default parameter is right exactly when the default is the truth.** `PlanKind kind = PlanKind.Membership` left all 45 existing `Plan.Create` call sites alone, not to save typing but because every plan that existed before really was a membership. A required parameter would have made 45 files claim a decision none of them made.
- **A tie-break becomes a business rule the moment money moves.** Once a single visit may overlap a membership, two subscriptions can both be `Active` today and something has to choose which session gets consumed. Picking the single visit (worth nothing tomorrow; the membership's sessions keep) is defensible, but it is a decision about whose money is spent, so it is marked *pending review* rather than buried in an `OrderByDescending`.
- **A column default is a compatibility surface, not a model detail.** I dropped the new columns' defaults, reasoning that a default the model does not declare shows up as a phantom diff later. That reasoning was wrong — EF compares the model to the *snapshot*, never to the live database — and dropping them broke every hand-written `INSERT` in the table tests. Kept both: they fill the existing rows once, and they keep raw SQL written before the column existed working.
- **An enum crosses the wire as text only where you say so, and input is a separate place from output.** `PlanResponse` carried `[JsonConverter(typeof(JsonStringEnumConverter<PlanKind>))]` from the start, so the *reply* read `"SingleSession"`. The command did not, so sending the same word back was a 400 until it did too.
- **A rule that names a screen is a UI requirement, and writing it down does not build it.** §3 said "the Owner creates it once from the plans screen", the API accepted `kind`, the entry screen even told the desk to go there — and the plans form had no box for it. Every test was green because every test checked a piece; nothing walked the path a person would. The gap was found the way the Owner would have found it: by trying to create the plan.
- **"It will not start" has more than one cause, and the first fix is not the last.** The dev database was two migrations behind (the same trap as the dropped `plan_name` in 4.x — green tests say nothing about the database on your machine), and later Docker itself was down after the machine slept, which took the API with it. Read the actual error each time instead of re-applying the last fix.
- **422 is a refused business rule; 400 is input the API could not read.** Asserting `HttpStatusCode.BadRequest` on a check-in refusal was my mistake, and the fix was not a better status assertion but a better test: assert the error code, which is the thing the front desk actually maps to a Persian sentence.
- **My notes:**

---

## 6.5.4 — The entry screen

- **The API already knows; asking it beats re-deriving it.** The plan was to work out each person's state in the browser and show one action for it. "Can this member come in today" is `SubscriptionSchedule.InEffectToday` plus `ConsumeSession` plus the exhausted-with-a-queue rule — all of it in Domain, all of it operating on a list of subscriptions. Rebuilding that in React would have been a second copy of two sections of BUSINESS_RULES.md, and the copy would drift. The screen presses check-in and reads the refusal instead.
- **That also made the guarantee stronger.** The worry behind "one primary action" was a member with a usable subscription being charged for a single visit. Deriving state in the browser would have made that a bug waiting in the derivation; reacting to a refusal makes it impossible, because the offer exists only where the API said no.
- **A refusal is not always an error message.** Six error codes mean "needs a subscription" and open a way forward; everything else check-in can answer stays a red alert. The difference is the whole feature: the walk-in case is the one the desk meets all day, and it was previously a dead end.
- **A filter you can reach beats a page you have to find.** The single-session plan is one row that can sit on any page of a paged list. `GET /api/plans?kind=SingleSession` is three lines in the query and the handler, and replaces "fetch page after page and hope".
- **Say which thing is missing.** "The plan does not exist" and "the plan is switched off" have different fixes, and the Owner is the person who does both. The panel asks without an `isActive` filter so it can tell them apart, and shows no button at all rather than one that would fail.
- **Two requests that are not a transaction, and why that is safe here.** Selling the visit and checking in are separate calls. If the second fails, the member has a paid visit for today and the ordinary check-in button finishes the job — the failure is visible and recoverable. The reverse order would not be, which is why the order is the design and not an accident.
- **Generated types are a shared contract, and someone has to regenerate them.** 6.5.3 left `npm run gen:api` to this task on purpose, because the frontend had no use for `kind` and `isSingleSession` until now. Running it earlier — as this session did once, mid-way through 6.5.3 — broke the frontend build with a contract half the codebase had not caught up to yet.
- **My notes:**

---

## 7.2 — Cafe orders

- **A column that waits three phases for its first writer.** `Payment.CafeOrderId` and the one-target check constraint have existed since task 4.4, documented as "nothing sets this before Phase 7". Filling it in was a factory method, an enum member and two more `Concat`s in `MemberDebt` — no migration to the payments table, no backfill, no change to how any existing payment reads. Designing the shape once, while the rule was fresh, was worth more than the column cost.
- **"Never edited" is a design, not a missing feature.** There is no endpoint to change a line on an order, because §5 says financial records are corrected with a cancellation and a fresh record. Writing that into the endpoint file's own summary is what stops the next session adding a PUT and calling it an improvement.
- **The snapshot is the whole reason the price is editable.** Staff can change a product's price because an order copies the name and the price at the till. The test that edits a product and re-reads yesterday's order is the one that protects that permission — if it ever fails, the permission has to go, not the test.
- **Two switches, one answer.** A product can be unsellable because it is switched off or because its category is. The till gets `Products.Inactive` either way: the person at the counter needs to know the item cannot be sold, not which flag said so. Where the two *do* differ — the management screen — both flags are on the response.
- **The same invariant, guarded the same way, for the third time.** "Cannot be overpaid" is a sum across rows that no check constraint can express, so the cafe payment handler locks the member row exactly as the subscription and service-charge handlers do. A walk-in order has no member to lock and also cannot be paid later, so the lock is conditional and the comment says why rather than leaving a reader to wonder.
- **A check constraint can police arithmetic.** `line_total = unit_price * quantity` is one line in the configuration and makes a hand-written INSERT with an inconsistent total impossible. The stored total is what the customer was charged; the constraint is what stops it drifting from the two numbers beside it.
- **The only cascade in the schema, and it earns it.** Every other foreign key here is `Restrict`, because financial records must not vanish with the thing they point at. An order line has no meaning and no money without its order, so it cascades — and the comment says the application never deletes an order anyway, so the cascade is about the model being honest rather than about a feature.
- **My notes:**

---

## 6.5.4 follow-up — The entry screen, after real use

- **A button that can only be refused should not be offered.** After a single visit the member was inside, but the row still showed "ورود", and pressing it could only get `Attendance.AlreadyCheckedIn`. The API was right; the screen was offering an action it already knew the answer to. The row now shows "داخل باشگاه" instead.
- **Derived on read, never stored.** `MemberResponse.CurrentVisit` is "the attendance with no `CheckedOutAt`", or null, the same test `CheckInHandler` uses. Storing a flag on the member would be a second copy of that fact that check-out, cancel and the nightly auto-close would all have to remember to update.
- **Batch per page, not per row.** Like `Debt`, it is one query for the whole page (`WHERE member_id IN (...)`), not one per member. That keeps the search at a fixed number of queries however many rows it shows.
- **Cache invalidation follows the data, not the feature.** Member lists now carry attendance state, so the attendance mutations invalidate member lists too. Without that, a check-in would succeed and the row would keep showing the old button until the next refetch.
- **Start the form from what was already typed.** The search box already holds a name or a phone, so the registration form starts from it using the same "only digits and phone punctuation" rule the API uses to decide between a phone search and a name search. react-hook-form reads `defaultValues` only when the form mounts, which is fine here because the form appears only after the click.
- **Return what the next action needs, not just a flag.** A yes/no "is inside" was enough to grey out a button, but check-out needs the visit's id and the exit box needs the locker. Returning the open visit itself (`CurrentVisit`) answers the yes/no *and* feeds the next request, without a second call per row.
- **Confirm before, report after, in one place.** The dialog is a small state machine (`confirm → checkedIn | needsSubscription | checkedOut | failed`). Keeping every step in one box means the desk's eyes never leave it, and mounting it with a fresh `key` per press is what resets it to "confirm" — React throws away the old state instead of us resetting it field by field.
- **Guard against the accidental second press.** Nothing is focused when the box opens, and a click outside it does nothing. A held Enter or a stray click is exactly how a confirmation gets skipped, so the dialog refuses both. (Later reversed for the click: see "Dialogs close on a click outside".)
- **Depend on the least the component needs.** The box first took a whole search-result `Member`, so only the search screen could open it. Narrowing it to `DeskMember` (id and name) and `DeskVisit` (attendance id and locker) let the profile and the "inside" board use it too, each building those two small objects from the data it already has. A hook (`useDeskDialog`) keeps the "fresh key per press" detail in one place instead of three.
- **A shared label fixes a bug in two places.** The profile's debt card called cafe orders "اشتراک", because its label function only knew two kinds. Moving it to `debtItemLabel` with a `switch` over every kind means TypeScript now complains if a fourth kind is added and not labelled.
- **A valid format is not a valid number.** libphonenumber checks whether a number falls in an assigned operator range, not just its shape, so `0945…` is refused even though it looks right.
- **My notes:**

---

## 7.3 — Cancelling a cafe order, and the order history

- **Check again after you take the lock.** The payment handler read the order, saw it was not cancelled, and only then took the member lock. A cancellation finishing in that gap would leave a payment on an order that owes nothing. The fix is to ask the question again *after* the lock: under Postgres's default isolation (read committed), each statement sees everything committed before it started, so the second read sees the cancellation the lock made us wait for. Checking before taking a lock and trusting the answer afterwards is the classic "time of check to time of use" race.
- **Two different guards for two different races.** An order on a member's account is protected by the member lock, the same lock every payment takes. A walk-in order has no member to lock, but it also takes no payments after it is created, so the only race left is two cancels at once. The order's `xmin` version handles that: the second `UPDATE` matches no row, EF Core throws `DbUpdateConcurrencyException`, and because the refunds were written in the same `SaveChanges` inside the same transaction, they are rolled back too.
- **Refunds per payment method.** `PaymentLedger.GetNetPaidByMethod…` groups payments by method in SQL and keeps only the methods still in credit. Voiding a service charge and cancelling an order now share that query instead of each having its own copy.
- **Batch per page, again.** The history reads one page of orders, then makes exactly two more queries for the whole page: member names (`WHERE id IN …`) and net paid per order (`GROUP BY cafe_order_id`). An order with no payments is missing from that dictionary, so it is read with `GetValueOrDefault`, which gives zero.
- **Filter on the business date, not the moment.** The history filters on `OrderedOn` (a `DateOnly` in the gym's time zone), so "the orders of 3 Mehr" needs no time-zone arithmetic. The attendance history had to turn dates into UTC moments because a visit only stores the moment.
- **One handler behind two routes.** `/api/cafe/orders?memberId=` and `/api/members/{id}/cafe-orders` return the same thing. The member route's handler only adds "unknown member is a 404" and then calls the counter's handler, so the query logic lives in one place.
- **A gap found by following the money.** The refunds a cancellation writes needed somewhere to be seen, which exposed that the member's payment history had never included cafe payments at all. Adding a third target meant a third `Any(...)` in the filter and a third branch in the target kind, plus a `switch` in the frontend so TypeScript flags a fourth kind if one is ever added without a label.
- **My notes:**

---

## 7.4 — The cafe screens

- **Put the arithmetic where it can be tested without a screen.** The cart is plain functions over a list of lines (`cart.ts`): add, set quantity, remove, total. The till page only calls them. Testing "a second tap raises the quantity" or "3 × 25,000 + 120,000" then needs no rendering, and the rendered tests can stay about what the desk sees.
- **Money is multiplied as whole hundredths, not floats.** `multiplyMoney` and `addMoney` sit beside `subtractMoney` and turn amounts into `bigint` hundredths first. A float can hold 25,000 × 3 correctly, but not every amount the API accepts, and one helper that is always exact beats remembering when a float happens to be safe. The server's total is still the one that counts; the cart only previews it.
- **A value that follows another until somebody touches it.** The amount box starts at the cart's total and keeps following it while items are added. Once somebody types, it keeps what they typed. That is one piece of state holding `null` ("follow the total") or a string ("what was typed"). There is no effect copying one value into another, which is where "the box changed under me" bugs come from.
- **A controlled input that also follows outside changes.** The quantity box has to accept "۱۲" typed one digit at a time and also follow the + and − buttons. Remounting it with a new `key` on every change would lose focus after the first digit. Instead it adjusts its text during render only when the committed number differs from what the box already says (the same "adjust state while rendering" pattern the Jalali date field uses).
- **Put the filter in the URL.** The till's customer (`?member=`) and the history's date range (`?from=&to=`) live in the URL, not only in component state. The member profile can link to the till with the member already chosen. Refreshing or pressing back keeps the filter. The URL holds the ISO dates the API reads; only the boxes speak Jalali.
- **Don't send a request you know will be refused.** A backwards date range is shown next to the box and the query is disabled (`enabled: false`), rather than sent to collect a 400. The same idea as showing only the row actions the API would accept: a cancelled order shows no buttons at all.
- **Fetch every page when the whole list must be on screen.** The till's grid and the category picker need every row, and the API returns at most 100 per page. `fetchAll` keeps asking until it has `totalCount` rows. For a cafe that is one request, but the code does not quietly stop at the hundredth product.
- **My notes:**

---

## 7.4 follow-up — The cafe on the "currently inside" board

- **The same shape, a second time.** A هوازی charge hangs off its visit, and now a cafe order can too. The backend repeats the pattern rather than inventing one: a nullable `AttendanceId`, a handler check that the visit is open and belongs to that member, a batched `ByAttendanceAsync` for the board, and the same dialog-over-the-row UI. When a second feature copies a pattern that works, the reader who knows the first one already understands the second.
- **A nullable link and a check constraint together.** `attendance_id IS NULL OR member_id IS NOT NULL` is the database repeating the domain rule "a visit always belongs to a member". The domain guards what the application writes; the constraint guards everything else, like a hand-written `INSERT`.
- **An old server can look like no server.** The API on the machine had been started before the order history existed. It answered `405` with no body, openapi-fetch returned `{ error: undefined }`, the hook read missing data, and the resulting `TypeError` was shown as "cannot reach the server". A small middleware now turns an empty failure into an error with its status. The lesson was about the diagnosis: check *when the running process started* before debugging the code.
- **Group by source, then by item.** At check-out the desk says "this much for the plan, this much for هوازی, this much for the cafe". `debtBySource` adds the items up by kind with the exact money helpers, and the item-by-item list stays underneath. The breakdown is never just a bare total.
- **One broken page should not take the whole app down.** With no `errorElement`, a single `undefined.map` on the board replaced the entire site with React Router's English error screen. A pathless route with `errorElement` around the framed pages keeps the header and menu, and shows a Persian message where the page would be. An error boundary decides *how much* of the screen an error can take with it.
- **Regenerating types without disturbing the running app.** A second API instance on another port (`--urls http://localhost:5199`) served the new OpenAPI document for `openapi-typescript`, and was stopped afterwards. The developer's own API kept running.
- **My notes:**

---

## 7.4 follow-up — Saying "saved" at the desk

- **A port can only have one listener.** `dotnet run` failed with `address already in use` because an earlier API was still running with nothing attached to it: the window that started it was gone. `Get-NetTCPConnection -LocalPort 7134` shows which process holds a port, and its start time shows whether it is running today's code. `Ctrl+C` stops the API in its own terminal. `Get-Process Gym.Api | Stop-Process` stops one nobody can reach anymore.
- **A dialog that vanishes says nothing.** Closing the box after a save relied on the desk noticing the row change behind it, and at a busy desk nobody does. The box now ends on a success step (`DialogSuccess`): a green title, what was saved, and a close button. It is the same shape check-in and check-out already used, so the desk learns one pattern.
- **Show what the server saved, not what was sent.** The cafe's success step lists the order from the API's answer: each line, its quantity, its price, and the total. If the server had changed anything, such as a price edited a moment earlier, the desk would see it there.
- **State that outlives the state it started in.** Recording a first هوازی amount turns "no charge" into "a charge" while the dialog is open, because the mutation waits for the refetch before it resolves. The box used to have one dialog per state, so the success step would have been unmounted in the middle of showing. Now there is one dialog for every state, and it picks its content from `open` first.
- **Move the focus off a form that no longer exists.** When the form is replaced, the element that had the focus is gone. `autoFocus` on the close button gives screen readers somewhere to land, and lets Enter close the box.
- **My notes:**

---

## 7.5 — Settle a member's debt in one step (تسویه یکجا)

- **Automate the rule, don't change it.** §5 already said "a lump sum is entered against each item". The settlement endpoint does exactly that and nothing more: one ordinary `Payment` per item. No new table and no wallet, so debt, payment status, refunds, voids and cancellations keep working without a single change. Adding a feature by *reusing* the existing record keeps every rule that already reads that record correct.
- **A pure function for the rule that decides whose money is spent.** `SettlementAllocator` lives in the Domain and knows nothing about the database: items and an amount in, shares out. The order "cafe → هوازی → subscription, oldest first" is pinned down by ten fast unit tests instead of integration tests that would each have to build three kinds of debt.
- **"What the desk saw is what gets paid" (optimistic check).** The request carries each ticked item *with the figure the desk was shown*. Under the member lock the handler reads the debt again and refuses with `409 Settlements.DebtChanged` if anything differs. It is the same idea as `xmin` concurrency, done by hand: compare what the client read with what is there now, and refuse rather than guess.
- **One lock that every writer takes.** Paying, voiding a charge and cancelling an order all take the member lock (`LockMemberAsync`), so the settlement only has to take it too. Four settlements pressed at once become one success and three `409`s, and the member is never charged twice (the parallel integration test proves it).
- **All or nothing.** The rows are written in one transaction. If the third payment failed, the first two would roll back too. A half-written settlement would be worse than none, because the desk would think it had failed and take the money again.
- **Keep the success step at one place in the tree.** React keeps a component's state only while it stays at the same position. The debt card first rendered `SettleDebt` in two different branches (owed / not owed), so clearing the debt would have remounted it and wiped the "تسویه ثبت شد" step at the exact moment it appears. Rendering it once, after the branch, fixes that.
- **Store the exception, not the rule.** The form remembers which items were *unticked*, not which were ticked. After a refetch, a new item appears ticked like the rest without any code to reconcile the two lists.
- **Break an import cycle with a file.** `cafe/api.ts` imports `payments/api.ts`, so the settle hook (which refreshes the cafe's cache) lives in `payments/settle.ts` rather than making the two files import each other.
- **My notes:**

---

## 7.5 follow-up — Confirming money at the desk

- **Validate first, ask second, send third.** Each money form's `handleSubmit` no longer sends anything. It only stores the checked values (`toConfirm`), which opens `ConfirmPaymentDialog`. The request goes out only from the dialog's "yes". Validation errors still appear the usual way, and nobody is asked "was the money received?" about a form that would have been refused anyway.
- **A guard that names what it guards.** The question shows the amount and the method ("۶۴۰٬۰۰۰ تومان با روش کارت"). A generic "are you sure?" is clicked through out of habit. A concrete figure is something the desk can check against the money in hand.
- **No default is a decision too.** With "نقدی" preselected, a card payment the desk forgot to switch was recorded as cash, and the revenue-by-method report (§12) would inherit the mistake. An empty first option, which the Zod schema refuses (`z.enum(..., { error })`), forces a choice. The empty option is not `disabled`, because a browser skips a disabled first option and would show "کارت" as if it were chosen.
- **One component for one rule.** `PaymentMethodField` holds the empty option and the order (card, bank transfer, cash) for all six forms. The next form that takes money gets the rule by using it, not by remembering it.
- **A dialog in a portal still bubbles through React.** Radix renders the dialog's DOM under `<body>`, but React events travel up the *component* tree. So the dialog sits beside the `<form>` in a fragment rather than inside it, and its buttons are `type="button"`. A click on "yes" can never also submit the form.
- **Tell `useForm` the type when the defaults are partial.** `useForm` infers its values from `defaultValues`. Without a `method` there, the inferred type lost the field, and the resolver no longer fitted. `useForm<RegisterPaymentValues>` names the full shape, and `DefaultValues<T>` types the partial defaults.
- **My notes:**

---

## 11.5 — A password policy after NIST

- **Length beats complexity.** NIST SP 800-63B asks for a long password and a blocklist, and advises *against* "one upper case, one digit, one symbol". People meet such rules the same predictable way (`Ali@12345`), so the rules add typing pain without adding guessing cost. The policy is now 12+ characters, English only, no user name, no keyboard run, not on the list.
- **A blocklist compares cores, not strings.** `Football2024!` is `football` with a disguise. Trimming digits, symbols and spaces from both ends before comparing catches the usual disguises, while equality (not "contains") still lets a passphrase with an ordinary word in it through.
- **Data can ship inside an assembly.** The 100,000-entry list is an `EmbeddedResource` in `Gym.Domain`, read once into a `FrozenSet`. No package, no network call, no password ever leaves the server to be checked, and Domain still references nothing.
- **One rule, two enforcers, one error code.** FluentValidation reports the policy as a field error before anything happens; Identity's `IPasswordValidator` checks it again on every stored password. The Identity error carries the policy's own code (`Auth.PasswordTooCommon`), so the frontend shows the same Persian sentence whichever layer refused.
- **The only moment you see a password is login.** The database holds hashes, so an old weak password cannot be found by a query. At a successful login the server has the real password in hand for a moment; that is where "this no longer meets the policy" is checked and `MustChangePassword` set.
- **Why English only.** ی/ي and ک/ك look identical but are different code points on different keyboards. A Persian password set on one device can fail on another, and nobody could see why.
- **`useWatch` instead of `watch()`.** The React Compiler cannot memoize a component that calls `form.watch()`; `useWatch({ control, name })` subscribes properly and keeps the lint clean.
- **My notes:**

---

## 11.6 — A lockout an attacker cannot turn against the gym

- **Every protection can become a weapon.** A lockout stops guessing, and it also lets anyone who knows a user name lock that person out forever. Security features need to be read from the attacker's side too: "what can someone do *with* this rule?"
- **Two doors instead of one (OWASP device cookies).** A browser that logged in successfully gets a secret cookie and its own failure count. Wrong passwords from anywhere else lock only the "unknown devices" door. The attacker can still lock something, but it is a door the gym never uses.
- **Never trust a value you did not issue.** The device secret in the cookie is reused only if the database already knows it. Otherwise a value someone planted (cookie tossing from another subdomain, say) could become a trusted device.
- **Atomic counters in SQL.** `ExecuteUpdateAsync` with `SET failed_attempts = failed_attempts + 1` lets Postgres do the arithmetic on the locked row, so ten parallel wrong passwords count ten times. Reading, adding in C#, and saving would count one.
- **Some operations should have no endpoint at all.** Resetting the Owner from the web would put the whole system one stolen password away. `dotnet Gym.Api.dll admin …` builds the same host and runs one command without starting the web server. SSH access is the authorization.
- **Secrets never go on a command line.** Arguments show up in shell history and in `ps`. `server.sh set-password` reads the password with `read -s` and pipes it on standard input.
- **Rotate secrets on every use.** A review pointed out that a copied device cookie would have stayed valid for 90 days. Now every login and refresh gives the browser a new secret, so a copy dies the next time the real browser is used. The same idea as refresh-token rotation, applied to a second cookie.
- **Read a feature from the attacker's side after writing it.** The tests all passed, and a separate review still found a stolen-cookie path, a 500 on a race, and a shell `read` that silently trimmed spaces from a passphrase. Tests check what you thought of; a reviewer checks what you did not.
- **Two sessions, one folder, is a trap.** Another session was editing the same working tree. A `git worktree` gave this task its own folder and branch, with its own `bin` (no locked DLLs) and its own `node_modules`, and the other session's files were untouched.
- **My notes:**

---

## 8.1 — Expenses API

- **Reference data belongs in the migration.** The eight categories are `HasData` rows, so they arrive on the same deployment step as the table, exactly once. A start-up seeder would run on every start, and one that re-created a missing name would bring back a category the Owner renamed.
- **Fixed ids for seeded rows.** A migration has to name its rows, and a later migration or report can point at "خرید بوفه" by id without depending on a name the Owner may change.
- **Test resets must restore what production always has.** Respawn deletes every row, seeded ones included. The fixture writes them back from the same C# list the migration came from, and reads the table once right after migrating, which is the only moment that proves the migration itself seeds them.
- **Editable is not the same as deletable.** A payment is never edited, because someone else's balance depends on it. An expense is the Owner's own note, so it can be corrected, and the audit log keeps every earlier value. A void is still final, because a voided row that could change would make the history arguable.
- **A total the client cannot compute.** The list is paged, so the browser sees one page. `TotalAmount` is summed in SQL over every row the filter matches, voided rows left out, before paging.
- **A rule the database cannot hold.** "Not after today" moves every midnight, and a check constraint must stay true for a row forever. The entity checks it against the gym's today; the database checks only what never changes (amount > 0, a void always has a reason and a user).
- **Join before paging.** `Skip`/`Take` go after the join and the `OrderBy`, so the order the database pages in is the order the client gets.
- **My notes:**

---

## 8.2 — UI: expenses

- **The filter lives in the URL.** `/expenses?from=…&to=…&category=…&page=2` is the page's state, not `useState`. A refresh, the back button and a pasted link all open the same list, and changing a filter replaces the history entry while changing the page pushes one, so "back" means "the page I was on".
- **The server's total, not the client's sum.** The page shows `totalAmount` from the API and never adds the rows up. The browser sees twenty rows; the total covers every page the filter matches, voided ones left out, and only the database can say that.
- **Say what the API would refuse before asking it.** A backwards date range, a future date, a zero amount: each is refused next to its box and no request is sent. The API still checks all of them. The form's copy is for speed and clarity, the API's is the rule.
- **Optimistic concurrency reaches the screen as a message.** The edit form sends the `version` it read. If someone else saved in between, the API answers 409 `Expenses.ChangedConcurrently` and the form shows it above the button, instead of quietly overwriting the other edit.
- **Hide what the API would refuse.** A voided row has no buttons at all, because §9 says it is final. A disabled button would make the user wonder why; no button says there is nothing left to do.
- **Extract on the second caller.** `dateFromParams` lived inside the cafe's order history. The expenses page needed the same thing, so it moved to `lib/searchParams.ts`, not copied. One copy can be a local detail, but two copies drift apart.
- **My notes:**

---

## 6.5.5 — The locker map: the desk chooses the locker

- **A rule enforced by the compiler.** "Nobody creates a locker" is not a check in a handler: `Locker.Create` is `internal`, and only `Gym.Domain.Tests` can see it (`InternalsVisibleTo`). Application cannot call it at all. The real 72 come with the migration (`HasData`).
- **Ids from a formula.** `LockerSeed.IdOf(12)` is `…-000000000012`. A migration has to name its rows, and 72 pasted GUIDs are 72 chances for a typo nobody would notice.
- **"Exactly one of two" in SQL.** `(locker_id IS NULL) <> (reserve_slot IS NULL)` is an XOR. Prefixing it with `checked_out_at IS NOT NULL OR` limits it to open visits, so old closed visits with neither stay legal.
- **The unique index is the referee.** Two desks can click the same free locker in the same second. Both pass the "is it free?" read; the partial unique index lets exactly one insert through. The handler maps that index's name to the same error as a locker taken long ago (`Attendance.LockerTaken`), because the desk's next step is the same.
- **A row nobody edits can still race.** A visit is never "edited", but moving it and checking it out are two writers on one row. Without `xmin`, a move that read the visit before check-out would put a closed visit on another locker. With it, the second save is refused.
- **Test a race by making the stale read on purpose.** Two parallel requests "succeed" whether the protection works or not. Loading the row in one `DbContext`, changing it through the API, then saving the stale copy proves the token deterministically.
- **Say it, do not infer it.** A reserve place has no locker, but so does a visit closed before 6.5.5. `UsesReservePlace` says it outright, so the screen never has to guess from a `null`.
- **A floor plan is data.** `layout.ts` holds zones → groups → cabinets, and a test proves every number from 1 to 72 appears exactly once. The drawing code only walks the data.
- **A left-to-right island in a right-to-left page.** The wall runs 1 → 30 left to right, so each zone is `dir="ltr"` while the rest of the page stays RTL.
- **One component, two modes.** `LockerMap` in `desk` mode opens boxes; in `pick` mode only free lockers are clickable. Moving a visit reuses the same map instead of a second picker.
- **My notes:**

---

## 6.5.6 — Custom plans and two fixed prices

- **Settings the Owner edits belong in the database, not in `appsettings`.** `Gym:TimeZone` changes once, with a deployment. A price changes with inflation, from the Owner's own screen. That makes it data: a row with an `xmin` token, an audit trail and an endpoint, not a configuration key.
- **A one-row table.** `price_lists` has a fixed id (`PriceList.TheId`), seeded by `HasData`, and a check constraint `id = '<that id>'`. A second row cannot exist even by hand, so "which price list?" has one answer. The entity has no public constructor: nothing in the app ever creates one.
- **`null` is not zero.** The prices start empty, not at 0. A seeded 0 would be a price nobody chose that the desk could sell at. The entity refuses to sell with `Pricing.SessionPriceNotSet`, and the screens say the Owner has to set it.
- **Snapshot the result, not the formula.** A subscription stores its price, days and sessions, never "the rate that was used". Changing the rate afterwards changes nothing already sold, the same way a printed receipt does not change when the price list does.
- **Pass the value, not the aggregate.** `CreateMembership` takes `decimal? sessionPrice`, not the whole `PriceList`. The rule still lives in the entity, and a unit test does not have to build a row that only the migration can create.
- **Delete a concept completely.** "Unlimited sessions" went from the entity (`int?` → `int`), the column (`NOT NULL`), the constraints, the responses and every `"نامحدود"` branch in the UI. Leaving half of it would be code that handles a state the database now forbids.
- **The server computes, the screen previews.** The sale form shows `۱۲ جلسه × ۷۵٬۰۰۰ = ۹۰۰٬۰۰۰` with `multiplyMoney`, but the request carries only days and sessions. The server prices it again from the list at that moment, so a preview that went stale cannot become the price.
- **Numbers from the API, words in the browser.** A plan has no name now. The API sends `durationDays`, `totalSessions` and `isSingleSession`, and one function, `planLabel`, turns them into «۳۰ روز · ۱۲ جلسه» on every screen.
- **State that must survive a re-key.** The settings form is `key`ed by `version`, so fresh data rebuilds it. A "saved" message kept inside the form died with that rebuild; it had to live one level up. A test caught it.
- **Big mechanical test changes: script, then compile.** Twenty-five test files built a `Plan`. A small script did the repeated edit, the compiler listed what it missed, and the handful of real rewrites were done by hand. One file quietly lost its price in the script, and only the full test run showed it.
- **My notes:**

---

## 6.5.7 — Sell at the locker: the sale and the check-in in one step

- **One transaction instead of two requests.** The single visit used to be two calls: sell, then check in. If the second failed, the member had paid for a visit with no locker. Now check-in takes an optional `sale` and does both in one database transaction, so they are saved together or not at all.
- **Split a method by who owns the transaction.** `SubscriptionSeller.SellMembershipAsync` opens a transaction, locks the member and commits. Check-in already holds its own transaction and lock, so the pricing and scheduling part moved into `AddMembershipAsync`, which only adds the row. The standalone sale is now just "begin, lock, `Add…`, save".
- **Save inside the transaction, commit at the end.** Check-in calls `SaveChangesAsync` right after the sale, so its own lookup finds the new subscription like any other row. Nothing is committed until the visit is saved as well, and a transaction disposed without a commit rolls both back.
- **Test what did not happen.** The key test takes the locker first, then sells a plan with a check-in on it. It asserts the 409 and also that the member has no subscription at all. An atomicity rule is proved by the row that is missing.
- **FluentValidation: `WithErrorCode` only applies to the rule right before it.** `NotNull().InclusiveBetween(...).WithErrorCode(X)` gives a missing value the default `NotNullValidator` code, not `X`. One `Must(...)` that covers "missing" and "out of range" gives both the same code.
- **`OverridePropertyName` keeps the form simple.** The API reports `sale.durationDays` as `durationDays`, so the same `PlanForm` puts the error under its field, whether it is selling from the profile or from the locker.
- **Minimal APIs run filters even when body binding failed.** The argument is `null` and the status is already 400. `ValidationFilter` took that for a wiring mistake and threw a 500. A test that sends no body caught it.
- **Reuse by extracting the part that differs.** `PlanForm` knows the fields, the price preview and how to show a server error. What happens on submit is passed in as a prop: `assign` on the profile, `checkIn({ sale })` at the locker.
- **Generate types from the code you just wrote.** An API that was already running on :5134 was the old build, so `gen:api` would have read the old document. The new build ran on a spare port for one generation and was stopped afterwards.
- **My notes:**

---

## 6.5.8 — Cancel check-in: the desk chooses, one purchase at a time

- **Nullable fields turn "missing" into an error.** With `bool VoidCardio`, a body without the field still binds, as `false`. That is a silent guess. With `bool?` plus a `NotNull` rule, a missing choice becomes a 400 with its own code, so a client can't cancel a هوازی, or keep one, by accident.
- **Send ids, not a flag, when each item is its own decision.** "Cancel the cafe" as one boolean would also cancel an order added after the desk opened the box. A list of ids cancels exactly what the desk saw and ticked. Anything added later is simply not named.
- **All or nothing without extra code.** When one named order doesn't belong to the visit, the handler returns the failure before `SaveChangesAsync`. The transaction is then disposed without a commit, so the session, the locker and the other orders are all left as they were. The test checks exactly that: the visit is still on the "inside" board.
- **Extract a helper when a second caller appears.** Cancelling an order at the till and cancelling it with a check-in both refund "the way the money came". `CafeOrderRefunder` now holds that once, the same shape `ServiceChargeRefunder` already had.
- **The second question is a UI step, not an API call.** The box keeps the ticks in its own state. "بازگشت" returns to them unchanged, and nothing reaches the server until the last button. The tests assert the request count is still zero at the second step.
- **Tell staff what to do, not how the ledger works.** The second question says "hand back what you collected; if nothing was collected, nothing to do", and adds the recorded figure when there is one. The refund rows are the system's job; handing over the cash is the desk's.
- **Read the data the screen already has.** The "inside" list already carries each visit's هوازی and cafe orders with what was paid. So the cancel box reads that list on every screen instead of needing a new endpoint.
- **My notes:**

---

## 6.5.9 — A frozen member who comes in is unfrozen

- **One rule, one place, two callers.** The Owner's unfreeze button and a check-in both end a freeze. The queue-shifting logic was inside `UnfreezeSubscriptionHandler` as a database query. It moved into `SubscriptionSchedule.Unfreeze` in the Domain, which works on the member's subscriptions already in memory. Both handlers now call it, and it is unit-tested with no database.
- **Load everything, let the Domain choose.** Moving the queue into the Domain meant loading all of the member's subscriptions (tracked) instead of querying only the queued ones. For one member that is a handful of rows. The payoff is that "which ones are queued behind this one" is a plain C# rule a test can check.
- **A deferred constraint needs the right commit.** Unfreezing moves several rows whose date ranges overlap for a moment, so the overlap check is deferred to commit. Check-in used to call `transaction.CommitAsync` directly. A deferred violation surfaces at commit, and only `db.CommitTransactionAsync` translates it into the `ExclusionConstraintException` the handler catches.
- **Rollback is the "undo" for a refused check-in.** If the plan turns out expired once unfrozen, `ConsumeSession` refuses and the handler returns before saving. The unfreeze was only a change in memory, so the plan stays frozen with no special code. The test checks the stored row: still frozen, same end date.
- **Add to a response with an optional field.** `UnfrozenDays` is `int?` with a default of `null`. Existing code building `AttendanceResponse` did not change, and `with { UnfrozenDays = … }` sets it only where check-in knows it.
- **Warn with data the screen already fetches.** The confirm step warns about a frozen plan using `useCurrentSubscription`, the query the profile card uses. It already puts a plan usable today ahead of a frozen one, the same order as the server, so a member holding a single visit is not warned. It is only a warning: the result box reports what the server actually did.
- **Generated integer types are `number | string`.** The OpenAPI document allows an integer as a string, so the TypeScript type is `null | number | string`. The screen wraps it in `Number()` before formatting it, the same as `totalCount`.
- **My notes:**

---

## 6.5.5 (follow-up) — Bigger locker doors with the holder's name

- **Size from the container, not the content.** Each door's width is `clamp(min, (map width − frames) / 14, max)`, set once as the CSS variable `--door` on the map. Nothing inside a door feeds into that number, so a long name can never make one door bigger than its neighbours.
- **Container query units (`cqw`).** `100cqw` is the width of the nearest ancestor marked `@container`, here the map itself. Unlike `vw`, it follows the card, so the same map fits the full page and the narrower "move to another locker" dialog.
- **Container queries inside the door.** The door's inner box is its own container. The name appears only when that box is at least 4.5rem wide (`@min-[4.5rem]:`), so small doors show just the number instead of a squashed name.
- **Clamp text instead of growing the box.** `line-clamp-2` with `break-words` cuts a long name to two lines with an ellipsis; the full name stays in the tooltip and the screen-reader label.
- **Remove visible text, keep the meaning.** The zone headings are gone from the screen, but each zone keeps its `aria-label`, so a screen reader and the tests still know "inside" from "outside".
- **My notes:**

---

## 6.5.5 (follow-up) — «بدهکار» on a debtor's locker

- **Add a derived field after the query, not inside it.** Debt is calculated by `MemberDebt`, which is C# over several queries and cannot sit inside the EF Core projection. So the projection passes `0`, and the list handler fills `OccupiedByMemberDebt` afterwards with `record with { … }`, the same way the member list fills `Debt`.
- **Expression trees cannot skip optional arguments.** A constructor call inside `Expression<Func<…>>` must pass every argument, even one with a default, so the projection writes `0m` explicitly.
- **Batch per page, not per row.** `MemberDebt.GetTotalsAsync` takes all holders' ids at once: a fixed number of queries for the whole map instead of one or two per occupied locker.
- **Cut a shape instead of rotating a box.** The first version was a rotated 48px rectangle clipped by the door, and it only just reached the left edge; in the real page it fell short. `clip-path: polygon(22px 0, 100% 0, 0 100%, 0 22px)` on a 42px square draws exactly the strip between x + y = 22 and x + y = 42, so both ends lie on the door's edges by construction; 42px still fits the smallest door (44px). On a debtor's door the number and name move to the bottom, with a little padding under them so a one-line name does not sit on the frame, which keeps them out of that corner at every door size, however long the name.
- **Tailwind's `translate` and `rotate` compose.** They are separate CSS properties, so `-translate-x-1/2 -translate-y-1/2 -rotate-45` puts the word's centre on a point and then turns it about that centre.
- **Logical insets and `dir`.** `start-*` becomes `inset-inline-start`, which follows the text direction. A positioned element inside the left-to-right map must not carry `dir="rtl"` itself, or its "start" could turn into the right.
- **My notes:**

---

## 6.5.10 — Who had a locker today

- **Answer a question from the rows you already keep.** The history needs no new table: every visit already stores its locker and its check-in moment, so "who had locker 5 today" is a filtered query over `attendances`. The trade-off is that a move overwrites `LockerId`, so a visit shows only under its final locker. Keeping the old one would mean a new table and a migration, for a case that is nearly always the desk correcting a mistake.
- **"Today" is a range of moments.** `CheckedInAt` is a UTC `timestamptz`, while "today" is a date in the gym's time zone. `IGymCalendar.StartOfDayUtc(Today())` turns that date into the UTC moment of the gym's midnight, and the query keeps `CheckedInAt >= start`. The test puts a visit one minute before that moment to prove the line is drawn in the right place.
- **Not every list needs paging.** Every list endpoint is paged because it can grow without limit. One locker on one day holds a handful of visits, so this endpoint returns a plain array. The handler says why in a comment, so nobody "fixes" it later.
- **Fetch on demand.** The list is a React Query hook inside a component that renders only when the desk opens the history step. So nothing is requested until the button is pressed, and the test checks that no request went out before the click.
- **A step that remembers where it came from.** The history step stores `back: Step`, the step it was opened from. «بازگشت» restores that exact step, so the desk returns to the same chosen member's confirmation and does not have to search again.
- **Extend a shared component with a slot.** `ConfirmButtons` gained an optional `children` rendered after «انصراف». The other three screens that use it are unchanged, and only the locker box puts a third button there.
- **My notes:**

---

## 4.7 (follow-up) — What the cafe debt is for

- **Put the detail in the response that already owns the list.** The member's cafe purchases endpoint is paged, so an old unpaid order might not be on the page the profile loaded. The debt response already names exactly the orders that owe money, so each cafe item now carries its `CafeItems`, and every line always matches a row.
- **Reuse the response type, not only the idea.** The lines are `CafeOrderItemResponse`, the same record the purchases card reads. The name and price are the snapshot taken at the till, so the debt and the purchase history can never disagree.
- **Keep the shared calculation lean.** `MemberDebt.GetItemsAsync` also feeds settling a debt and the totals on the member list, which have no use for product lines. The lines are loaded in the one handler that shows them: one extra query for all the orders, grouped with `ToLookup`, instead of one query per order.
- **A lookup has an empty answer for a missing key.** `lookup[id]` returns an empty sequence for an id it does not hold, where a dictionary would throw `KeyNotFoundException`. It is the natural type for "the lines of each order", where any order may have none in the result.
- **Indent with a logical utility.** The sub-rows use `ps-4` (padding-inline-start), so the indent sits on the right in Persian and would flip by itself in a left-to-right layout.
- **My notes:**

---

## 8 (follow-up) — Till orders join the member's open visit; purchases only from the locker

- **Let the server fill in what the client cannot know.** The till may run on another computer and has no idea who is inside, so the handler looks up the member's open visit itself (`CheckedOutAt == null`) and ties the order to it. Every screen that reads "this visit's purchases" is then right without any of them changing. The trade-off is that the till can no longer ring up an order *outside* a visit for a member who is inside. That case has no business meaning, which is why the rule could change.
- **A database index makes the lookup safe.** `SingleOrDefaultAsync` would throw if a member had two open visits; the partial unique index `ix_attendances_one_open_per_member` guarantees that cannot happen, so the code states the assumption and the database enforces it.
- **Polling is the cheap form of "live".** `refetchInterval` on the visit's purchase query re-reads it every 15 seconds, the same interval as the locker map. There are no WebSockets and no server push: for a desk of a few people a short poll is enough, and it needs nothing on the server.
- **Fewer entry points, fewer ways to disagree.** Taking the هوازی and cafe buttons off the board and the profile removes code as well as confusion: one place to ring up a visit's purchases means one place to look at them.
- **Group in the view when the data is right but the reading is not.** Each order keeps its own lines, which is correct for the ledger. The visit list groups them by `productId` with a `Map` and adds the amounts with `addMoney` instead of multiplying quantity by price, so a price changed between two orders still adds up to what was charged.
- **Poll every query the screen shows, not only the one you were asked about.** The purchase list polled but the debt did not, so the same card showed a drink in one place and not in the other. Two queries on one screen that describe the same event need the same refresh.
- **Freeze what the user confirmed.** Once the debt polls, it can change while "was the money received?" is open. The settle form now keeps the ticked items together with the typed values when it asks, and sends exactly that list; a new order stays owed instead of being paid without anyone agreeing to it.
- **Test the timer, not the wait.** `vi.useFakeTimers({ shouldAdvanceTime: true })` plus `vi.advanceTimersByTimeAsync(15000)` moves the poll forward instantly, while real time still runs so Testing Library's `findBy` works. Running the new test against the old code first proves it catches the bug.
- **My notes:**

---

## UI (follow-up) — Dialogs close on a click outside

- **Remove the override, keep the library default.** Radix closes a dialog on Escape and on a press outside it by default. Three desk dialogs (check-in/out, the free locker, the occupied locker) had switched the outside press off with `onInteractOutside={(e) => e.preventDefault()}`. Deleting those three lines makes them behave like every other box, so the desk no longer hunts for the ×.
- **A press outside means "cancel", never "confirm".** The earlier worry was a stray click skipping a confirmation, but closing the box sends nothing. The one real cost is a half-filled form (registering a member, selling a plan) being lost to a missed click; that was accepted in exchange for one simple rule.
- **The request in flight is still protected.** Each dialog's `onOpenChange` ignores a close while its request is pending, so a click outside cannot cut off a check-in that is being saved.
- **Test the tick the library waits.** Radix starts listening for outside presses one tick after the dialog mounts, so the test helper `clickOutsideDialog` waits that tick before pressing the backdrop; without it the press lands before anyone is listening.
- **My notes:**

---

## 6.5.12 — The desk panel: birthdays and renewal opportunities

- **An `EXISTS` inside a projection stays one query.** `HasQueuedRenewal` is `subscriptions.Any(...)` inside the `Select` expression, so EF Core writes it as `EXISTS (SELECT 1 ...)` in the same statement. Calling `GetStatus(today)` there would not translate, because it is C#. The condition therefore repeats the columns `GetStatus` reads (not cancelled, not frozen, starts after today), and the XML comment points at the method it mirrors, so the two are changed together.
- **Pass "today" into an expression as a parameter.** `Projection(..., DateOnly today)` captures the value, and EF sends it as a SQL parameter. The database never decides what day it is: the gym's calendar does, through `IGymCalendar`.
- **Business dates stay Gregorian; the calendar people celebrate is a display concern.** The API sends the stored birth date. The frontend matches it by Jalali month and day, where the Jalali code already lives. The Gregorian anniversary can drift by a day in years after a leap year, and a test pins that drift.
- **One definition, two readers.** The "running out" thresholds moved from the board's component into `features/attendance/renewal.ts`, so the board and the panel cannot disagree about what "running out" means.
- **A slot prop keeps a component ignorant of its neighbour.** `LockerMap` takes an `aside` it places at the end of the first zone, without knowing what it is. The move dialog's map passes nothing and is unchanged.
- **Lift shared state to the closest common parent.** The hovered entry lives in `LockersPage`: the panel sets it, the map reads it. Neither child knows about the other.
- **Logical margins follow the element's own direction.** `ms-auto` on a wrapper inside `dir="ltr"` is a left margin that pushes it right. Putting it on the panel itself, which is `dir="rtl"`, would have flipped it. `empty:hidden` removes the wrapper when the panel renders nothing, so it cannot wrap onto a blank line.
- **My notes:**

---

## 6.5.13 — Long stay bar on the door

- **Keep the rule in a pure function.** `stayProgress(checkedInAt, now)` takes the current moment as an argument instead of reading the clock, so its test needs no fake timers at all: it passes six moments and checks six answers. The component only draws what the function says.
- **A clock is state.** `useNow(60_000)` keeps the current moment in `useState` and replaces it every minute with `setInterval`. React re-renders because the state changed, not because time passed. Without it the bar would only move when the 15-second poll happened to bring new data. The effect's cleanup (`clearInterval`) stops the timer when the page is left.
- **One timer high up, not one per item.** The hook is called once in `LockersPage`, and `now` flows down as a prop. Seventy-two doors each with their own interval would be 72 timers ticking out of step.
- **Derive, don't store.** The progress per locker is a `Map` built on every render from the visits list and `now`. Nothing about it is kept in state, so it can never disagree with the data it comes from.
- **An optional prop turns a feature off where it does not belong.** `LockerMap` draws a bar only when it is given `stays`. The move dialog's map, where the desk picks a free locker, passes none and did not change.
- **Say it to a screen reader, not on the screen.** The bar is `aria-hidden`; its meaning goes into the button's `aria-label` («بیش از ۳ ساعت»). The door keeps its room for the number and the name, and a blind user still hears the warning.
- **Fix the time a test depends on.** Two existing tests used a check-in on 2026-09-18 with the real clock, so after this change they suddenly read as long stays. Their fixtures now check in "just now". The new tests set the clock with `vi.setSystemTime` and move it with `vi.advanceTimersByTimeAsync(60_000)` inside `act`, which proves the minute tick itself redraws the bar.
- **My notes:**

---

## 6.5.16 — The desk screen's new look, dark

- **A theme is a second set of values for the same tokens.** Every component reads `--background`, `--card`, `--success` and so on; `.dark` in `index.css` gives those names new values. Nothing in the components changed to go dark, and the whole app can switch later by moving one class.
- **Put the theme class where portals can see it.** Dialogs render into `document.body`, outside the page's own `<div>`. A `dark` class on that `<div>` would leave every box the page opens light. `useDarkScreen()` puts it on `<html>` on mount and removes it in the effect's cleanup, so leaving the screen turns it off.
- **Mix colours in CSS, not in JavaScript.** The long-stay bar's colour is `color-mix(in oklch, var(--destructive) var(--stay-mix), var(--success))`, and the component only sets `--stay-mix` to the fill. Mixing in oklch walks the hue from green through yellow to red, and because it mixes tokens it stays right in either theme.
- **A CSS custom property is a prop for a stylesheet.** `style={{ "--stay-mix": "50%" }}` passes a number into a class that was written once. The test reads it back with `style.getPropertyValue("--stay-mix")`, which is easier to check than a computed colour.
- **Adjust state while rendering to compare with the previous props.** `useChangedDoors` keeps the last lockers list in state and, when a new list arrives, works out which doors changed and stores that, all during render. An effect would draw the new colours first and the pulse one paint later. React allows `setState` during render for exactly this, as long as it is guarded by a condition.
- **A `key` restarts an animation.** The pulse is a small `<span>` keyed on the refresh round. A door that changes twice gets a new key, so React mounts a new element and the CSS animation plays again.
- **Structural sharing keeps "unchanged" cheap to detect.** TanStack Query hands back the same array when a refresh brings identical data, so `seen !== lockers` is only true when something really changed.
- **A ticking clock belongs in the smallest component that shows it.** `SidebarClock` has its own one-second `useNow`, so only its two lines re-render each second, never the page beside it. Putting it in `AppShell` puts it on every screen at once.
- **One style module, two components that must look alike.** `doorStyle.ts` holds the door's face, motion and state classes; the map's doors and the reserve places both build from it, so a later change to the look reaches both.
- **Search the data you already have.** The name search filters the two lists the page has already loaded, through the same `normalizePersianText` as member search. No request, no debounce, and it can never disagree with what the map shows.
- **Keep formatters away from files they do not own.** Running Prettier over `docs/` rewrote tables and emphasis all through `BUSINESS_RULES.md`. The file was restored from git and only this task's edits put back: a diff should hold what the task changed and nothing else.
- **Tests should find things the way a user does, but not assume there is only one.** An old test used `getByRole("status")` in the check-in box and broke once the debt's own status loaded first. It now finds the notice by its text and checks that it sits in a status.
- **My notes:**

---

## 6.5.17 — A birthday door celebrates

- **`@property` makes a custom property animatable.** A plain `--party-angle` is just text to the browser, so it cannot tween between `0deg` and `360deg`. Registering it with `syntax: "<angle>"` tells the browser it is an angle, and then a keyframe can turn the conic gradient that uses it.
- **A ring that follows any rounding: fill, pad, mask.** The ring is a box filled with the gradient, with 2px of padding, and a mask that keeps everything except the content box (`content-box exclude`). What is left is a 2px frame in the shape of whatever it sits in, a square door or a rounded place, with no SVG.
- **Decoration goes under the words, and `relative` puts the words back on top.** The confetti is `absolute` and drawn first; the number and name are wrapped in a `relative` span, which puts them above it, so the party never makes the door harder to read.
- **Fixed "random" values keep an effect testable and calm.** The eight confetti pieces have set positions, delays and speeds. Every birthday door looks the same, a test sees the same thing twice, and nothing depends on `Math.random` during render.
- **An effect only for the eye still says its meaning.** The ring and confetti are `aria-hidden`, and the door's label gets «امروز تولدش است», so a screen reader hears what a sighted person sees.
- **My notes:**

---

## 6.5.18 — A plan's days follow its sessions

- **When one value follows from another, stop asking for it.** A request that carries both the sessions and the days lets them disagree, and then the server has to reject the combination. With only `sessionCount` in the body, a wrong days value can't be sent at all. The server works the days out, the same way it already worked out the price.
- **Keep one copy of a table and build everything else from it.** `Subscription.DurationTable` is the only place the tiers are written. `DurationDaysFor` reads it, and so does the database check: `SubscriptionConfiguration` turns the rows into `CASE WHEN total_sessions <= 10 THEN 30 …`. If the Owner changes a tier, you edit that table, add a migration, and the entity and the database both follow.
- **A `CASE` with no match is `NULL`, and a check lets `NULL` through.** Above 140 sessions no row matches, so `duration_days = CASE … END` is `NULL` rather than false. The separate sessions-range constraint is what refuses that row. Knowing that is why there are two constraints, not one.
- **Postgres tests check constraints in name order.** A row that breaks two checks is reported under the first name alphabetically. When `ck_subscriptions_duration_days_for_sessions` arrived, a test that expected `ck_subscriptions_used_sessions` had to move its row to a valid days/sessions pair, so it still breaks only the one check it is testing.
- **Move test helpers to a value that keeps the old meaning.** Most tests were written around "30 days, 12 sessions", which now reads as 45 days. The helpers now sell 10 sessions, which still lasts 30 days, so dozens of date assertions stay correct without edits.
- **The screen may copy a rule to show it, never to decide it.** `planDaysFor` in the web app mirrors the table so the locked days box can fill in as you type. Nothing it computes is sent: the server works the days out again, just as it prices the plan again.
- **Ignoring unknown JSON fields is a free compatibility window.** System.Text.Json skips properties it doesn't recognize. A web app still open from before the release, sending `durationDays`, sells the right plan instead of failing, and a test pins that down.
- **My notes:**

---

## Fix (follow-up to 6.5.18) — A flaky check-in, and a white dropdown in the dark

- **A flaky test is a real bug until proven otherwise.** `CheckIn_ExhaustedWithAQueuedRenewal…` returned 409 now and then. The cause was real: moving a queued plan forward changes two rows, and the no-overlap constraint is checked after each statement. If the queued row is written first, it briefly overlaps the exhausted one and the database refuses.
- **EF Core writes independent updates in key order, not in your order.** Nothing in the code says "close the old one first", so EF sorts by primary key. With v7 ids made in the same millisecond, the order came down to random bits, which is what made the test "sometimes".
- **Make the flake deterministic before fixing it.** A new test gives the queued row the smallest possible id and the exhausted one the largest, so the bad order happens every time. It failed before the fix and passes after, so it proves the cause instead of assuming it.
- **Defer the check when a transaction must pass through an invalid moment.** The constraint is `DEFERRABLE INITIALLY IMMEDIATE`; `SET CONSTRAINTS … DEFERRED` makes it wait for `COMMIT`, where only the end result is checked. Check-in now defers once, before either move (promoting or unfreezing), the same way the Owner's unfreeze already did.
- **Native controls draw part of themselves.** An open `<select>` list is drawn by the browser, not the page. The box was transparent, so the list fell back to white while its options inherited the dark theme's light text. Giving `option` the card colours (`[&_option]:bg-card`) fixes it in both themes, for every select at once, because they all go through `SelectField`.
- **My notes:**

---

## 6.5.14 — Today by hour, under the map

- **An index for speed is still part of the schema.** `ix_attendances_checked_in_at` enforces no rule. It lets Postgres jump straight to one day's rows by `checked_in_at` instead of reading the whole table, which grows by hundreds of rows a day. It lives in the entity configuration, so a migration creates it like any other index.
- **Filter by a range of moments, not by a date function.** Each day is `checked_in_at >= midnight AND < next midnight`, with both midnights worked out in the gym's zone by `StartOfDayUtc`. A condition like `date(checked_in_at) = …` would stop the index from being used, and it would also use UTC's midnight, which is the wrong one.
- **Fetch the small thing, then compute in C#.** The query returns only the check-in moments, a few hundred at most. Converting them to Tehran time and counting per hour is a short loop that anyone can read. The same thing in SQL (`AT TIME ZONE`, `extract(hour …)`, `GROUP BY`) would be faster only at a size this gym will never reach.
- **An average needs its divisor chosen on purpose.** "The last 4 Wednesdays" could be divided by 4 or by the Wednesdays the gym was open. The two give different answers after a holiday, so it was a business decision (open days only), written into BUSINESS_RULES.md before the code. The response says how many days went in (`DaysAveraged`), so the screen can be honest about it.
- **Integration tests can call a handler with its own clock.** The API stamps check-ins with the real time, so the tests write visits into the table at chosen moments and build `TodayByHourHandler` directly with a `FakeTimeProvider` and a real `GymCalendar`. The database is real; only "now" is fixed. The HTTP tests just check the wiring: roles, 401, and a real check-in showing up.
- **A chart is a few rectangles.** Without a chart package, the SVG has one `<g>` per hour holding a `<rect>` bar, a dashed `<line>` for the average and two `<text>` labels, all placed with plain arithmetic. `viewBox` gives it its own units, so it scales to any width.
- **Give a picture a text twin.** The SVG is `aria-hidden`, and a `sr-only` table carries the same numbers for a screen reader. Each hour's `<title>` gives a sighted user the exact numbers on hover.
- **A query key can join an existing family.** The chart's key starts with `"attendance"`, and every check-in, check-out and cancel already invalidates `attendanceKeys.all`. So the chart refreshes after a check-in without any new code in those mutations.
- **Extra information must fail quietly.** The chart's request is separate from the map's. If it fails, one grey line says so and the desk keeps working. A failed chart should never block a check-in.
- **Generated types can be wider than the data.** The OpenAPI types allow `number | string` for every number, so the hook converts each one with `Number()` once, and every component after it works with plain numbers.
- **My notes:**

---

## 6.5.15 — Locker usage map

- **Start the query from the thing that must always be listed.** Grouping the visits by locker would drop every locker nobody used, and those are the ones this view exists to find. `LockerUsageHandler` starts from `Lockers` and counts each one's visits in a subquery (`attendances.Count(...)` inside `Select`). EF turns that into one SQL statement with a correlated `COUNT`, and an unused locker comes back as 0.
- **"The last 7 days" needs its edges decided.** Today and the 6 before it, in the gym's days, is `from = today - (days - 1)`. As a moment range, that is `>= StartOfDayUtc(from)` and `< StartOfDayUtc(today + 1)`. The tests pin both edges: 00:00 on the first day is counted, 23:59 the day before is not.
- **Let a query-string parameter have a default and a whitelist.** `LockerUsageQuery(int Days = 30)` binds `?days=7` through `[AsParameters]`. The validator allows only 7, 30 or 90, so a caller can't ask the database for ten years of rows.
- **A value derived from current state gives some rules for free.** A move overwrites `Attendance.LockerId`, so counting by `LockerId` already counts a moved visit for the locker it ended on. The only code for that rule is the test that proves it.
- **Shade relative to the busiest, but keep "used" distinct from "unused".** `usageLevel` scales against the most-used locker, so the map means something at 7 days and at 90 alike. It rounds up with a floor of 1, so one use beside forty never looks like zero, and zero gets its own amber, dashed look.
- **`color-mix` makes a scale from one token.** Each shade is `color-mix(in oklch, var(--door-use) N%, var(--door))`. Redefine `--door-use` and `--door` for the dark palette and all five shades follow, with no second list of colours.
- **If it can't be clicked, don't make it a button.** A usage door is a `div` with `role="img"` and a label. It can't take focus or be clicked, and a screen reader hears it as a picture with its count, which is what it is here.
- **`enabled` and `placeholderData` on a query.** `enabled: usageView` means the counts are never fetched until someone asks for them. `keepPreviousData` keeps the old period's shades on the doors while the new period loads, so the map doesn't blink back to "loading".
- **My notes:**

---

## 6.5.19 — One member list, and a roomier locker box

- **Merge two screens by merging their URL state.** The member list already kept `status` and `page` in the URL; the search screen kept `q`. One `show({ q?, status?, page? })` helper builds the next query string from the current values plus the one that changed, so changing the filter keeps the search and a new search goes back to page 1, without each button rebuilding the URL on its own.
- **An old URL gets a redirect, not a 404.** `{ path: "/search", element: <Navigate to="/members" replace /> }` sends a bookmark to where the feature went. `replace` keeps the dead address out of the back button's history.
- **An optional prop with a default beats a second copy.** `VisitSummary` is used in three boxes, and only the locker box already shows the sessions. `withSessions = true` lets that one caller turn the line off, and the other two don't change at all.
- **One `<dt>`, several `<dd>`.** A description list allows more than one value per term, so «دوره اعتبار» has the date range and the days left as two `<dd>`s. A screen reader still reads them as belonging to that one label.
- **ISO dates compare as strings.** `"2026-10-01" > "2026-09-25"` is true because the format is fixed-width and goes from year down to day, so "has this plan started?" needs no `Date` object. Counting days still goes through `daysUntil`, which reads both dates at noon so daylight saving can't shift the count.
- **Narrow before the closure instead of `!`.** `visit.lockerId!` inside an `onClick` tells TypeScript "trust me". Copying it to `const lockerId` and checking `lockerId !== null` around the button lets the compiler prove it, and the closure keeps the narrowed type.
- **Reuse the threshold, don't invent one.** "Days left" turns red at `expiringDaysThreshold`, the same number the desk panel's renewal list uses, so two screens never disagree about which plan is running out.
- **My notes:**

---

## 6.5.20 — Debtors filter on the member list

- **Filter before paging, never after.** Debt was only worked out for the 20 rows of a page. Dropping the non-debtors from that page would leave short pages and a total that counts everyone. The condition has to be part of the SQL, so `COUNT`, `OFFSET` and `LIMIT` only see debtors.
- **An `Expression<Func<T, bool>>` is a condition EF can translate.** `MemberDebt.OwesSomething(db)` returns an expression tree, not compiled code, so `members.Where(...)` turns it into SQL. A plain `Func` would make EF load every member and test each one in memory, or throw.
- **"Total above zero" can become "any item above zero".** No item's outstanding amount is ever below zero, so a member owes something exactly when one of their items is still unpaid. That is three `EXISTS` subqueries with no need to add up every member's items first. The shortcut only holds because the never-below-zero rule does.
- **Two code paths for one rule need their own tests.** The number on the row comes from `GetTotalsAsync` and the filter comes from `OwesSomething`. If one starts counting something the other doesn't (say, a voided charge), the row and the filter disagree. Each kind of item (subscription, هوازی, cafe) has a filter test next to its existing debt test.
- **A toggle, not another option in the group.** Status is one of three values, but "owes money" is a separate yes/no. Keeping it as its own `aria-pressed` button, with its own `debt=1` URL parameter, lets the two combine, and pressing it again leaves the status alone.
- **My notes:**

---

## 6.5.21 — One theme, light

- **A theme is a set of token values, not a set of styles.** Every screen uses `bg-background`, `text-foreground`, `bg-door` and so on, and only the values behind those names change under `.dark`. That is why turning the locker map light took deleting one hook call, with no screen restyled.
- **Keep the palette, drop the switch.** The `.dark` tokens cost nothing while no element has the class, and if the whole app goes dark later, it's one class on `<html>`. Deleting the tokens now would mean choosing all those colours again.
- **A theme belongs to the app, not to one screen.** A per-screen dark mode had to put the class on `<html>` anyway, because dialogs render in a portal outside the screen. Then the header and the menu flickered dark and light as you moved between screens. One theme for the whole app avoids both.
- **My notes:**

---

## 6.5.22 — A dark theme switch

- **Blocking inline script against the flash.** React only runs after the bundle downloads. A theme applied there would draw the page white and then turn it dark. A few lines in `index.html` run before the first paint and put the class on `<html>` first.
- **The DOM as the starting truth.** `useTheme()` reads its first value from `<html>`, which the script has already set, and doesn't read storage a second time. One place decides, so the button and the screen can't disagree on load.
- **Storage can throw.** `localStorage` throws in some private windows and when site data is blocked. Every read and write sits in `try/catch`, and the fallback is the safe default (light) rather than a crash.
- **Per device vs per user is a design decision.** Saving the theme in the browser needs no API, no migration and no tests against a database. The cost is that it doesn't follow a person to another device. For a desk PC shared by several staff, that is arguably the better behaviour anyway.
- **CSS cascade layers decide before specificity.** Tailwind's rules sit in layers, and a library that injects plain CSS at runtime beats every layered rule. The calendar's dark overrides live outside any layer, where the usual specificity (`.dark .rmdp-wrapper` beats `.rmdp-wrapper`) applies again.
- **`aria-pressed` for an on/off button.** One fixed name («تم تیره») plus a pressed state is what a screen reader expects from a toggle. A label that flips between two texts makes the user guess which one is the current state.
- **My notes:**

---

## 6.5.23 — A queued plan's dates read as provisional

- **Show what is certain, label what is not.** A queued plan's stored dates are correct today but can move, while its length can't. The row shows the length as fact and the date as «فعلاً», so the desk doesn't promise the member a start day that the next check-in may change.
- **Derive display state from data you already have.** Whether a plan is "queued" isn't a column. It follows from its neighbours: upcoming, with a live plan ending the day before. The history page already holds those rows, so the screen works it out without a new API field.
- **Fall back to the plain answer when the data is incomplete.** If the plan before it is on another page, the helper says "not queued" and the row shows the stored dates. Those dates are still true for today, so the worst case is the old screen, never a wrong one.
- **Check what is already stored before planning a migration.** "When was it sold?" sounded like new data, but every entity already has `CreatedAt` and the API already returned it. Showing it was one table column. "Who sold it?" really is new data: a column, a migration, and a value for every old row.
- **My notes:**

---

## 6.5.24 — Birth date required

- **Let the type carry the rule.** `DateOnly?` became `DateOnly` in the entity, so "a member without a birth date" can't even be written in C#. The domain test for it disappeared, because the compiler now checks it.
- **Nullable at the edge, not inside.** The command stays `DateOnly?` on purpose. JSON with no `birthDate` would otherwise turn into `0001-01-01` and be refused as "too old", a confusing message. Nullable at the API edge means a missing value is reported as missing.
- **Read what a migration scaffolds.** Making a column `NOT NULL`, EF added `defaultValue: 0001-01-01` to fill old empty rows. That quietly invents data. Without it, Postgres refuses the change while any row is empty, which is the honest failure.
- **A silent discard looks like a broken input.** The box threw away anything it could not parse when focus left it. That was by design, but with only `/` accepted, a date typed with dots simply vanished, and "it does nothing" was the honest description. Accept the forms people actually type, and shape what they type (the slash mask), rather than make them guess the one format.
- **An input mask must not fight backspace.** The slashes are added only when the text grows. Applying the mask on every change would put a deleted slash straight back.
- **Test what the person does, keystroke by keystroke.** A test that pastes the finished string in one `change` passed, and the mask was still broken. Only adding one digit at a time to what the box actually showed exposed it: after the first slash, the second never appeared.
- **Changing a rule is cheap before go-live.** With no members anywhere, requiring the field is one `SET NOT NULL`. After go-live the same change would need a decision about every member already registered without one.
- **My notes:**

---

## 6.5.11 — Guest visit (ورود مهمان)

- **One table, two shapes, held apart by check constraints.** A guest's visit is an `attendances` row with a name instead of a member and a subscription. `(member_id IS NULL) <> (guest_name IS NULL)` means "exactly one of the two", and `(member_id IS NULL) = (subscription_id IS NULL)` means "both or neither". A second `guest_visits` table would have needed every locker query to look in two places.
- **Widening a column is the safe direction.** Making `member_id` nullable and adding a nullable `guest_name` can't refuse a single existing row, so the migration carries the gym's real data forward untouched. The checks hold for every old row because each of them has a member.
- **NULLs don't collide in a unique index.** The partial unique index "one open visit per member" lets any number of guests in at once, because Postgres treats every NULL `member_id` as different from the others.
- **A factory per shape.** `CheckInGuest` returns a `Result`, because a typed name can be wrong, while `CheckIn` for a member returns the entity directly, because its inputs were already checked. Each factory says what can fail.
- **The domain decides, the caller supplies the facts.** "Cafe unpaid" lives in another aggregate (orders and payments), so `CheckOut(now, hasUnpaidCafe)` takes the answer as an argument and the entity applies the rule. It's the same split as `locker.MarkOutOfService(isOccupied)`.
- **Lock the row the race is about.** A member's purchases are serialized by locking the member's row. A guest has none, so `LockAttendanceAsync` locks the visit instead (`SELECT … FOR UPDATE`). Check-out, settling and a new order on the visit all take that lock, so a drink can't land on a guest who was checked out a moment earlier.
- **Know what a check constraint can't see.** It reads one row. "An order's member is its visit's member" needs a second table, so the old check was dropped and the rule lives in code and in an integration test. That is a deliberate, written-down gap, not a forgotten one.
- **An inner join silently drops rows.** `SetLockerOutOfService` joined attendances to members. A guest's visit has no member, so the join returned nothing and a guest-held locker looked free. A correlated lookup (`members.Where(...).FirstOrDefault()`) keeps the row whatever the member side holds.
- **"Pay what the box showed" as a concurrency check.** `settle-guest` takes the total the desk saw. If an order was added at the till meanwhile, the totals differ and nothing is paid. The request carries its own expectation, the same idea as `xmin`.
- **Let TypeScript find the assumptions.** After `npm run gen:api`, `memberId: string | null` broke every screen that assumed a visit has a member. The compiler listed them, and a small `holder.ts` (`holderName`, `holderOf`) gave every screen one answer to "whose visit is this?".
- **Narrow once, then branch.** `const memberId = visit.memberId` and `memberId !== null && …` in JSX let the compiler prove the member view has a member id, with no `!`.
- **A new state is a new key in every `Record<LockerState, …>`.** Adding `"guest"` made the compiler point at each colour table (doors, legend, change ring) that needed an entry.

---

## 6.5.25 — The gym's history

- **A rule that depends on who asks belongs in the handler, not only in the policy.** An authorization policy answers "may this role call this endpoint at all". "Staff may see payments, but only from the last 3 days" depends on the role *and* on the request *and* on today, so the handler checks it with `ICurrentUser.IsOwner` and `IGymCalendar.Today()`. The policy still guards the endpoint as a whole.
- **Put the rule in Domain when it can be a pure function.** `PaymentHistoryWindow.Check(from, isOwner, today)` takes everything as parameters, so the "3 days" rule has plain unit tests with no database, no clock and no HTTP. The handler only gathers the inputs.
- **"No start date" is a range too.** An unbounded request reaches every payment ever taken, so for Staff it is refused exactly like one that starts too early. A check that only looked at a `from` that was present would have let anyone in by leaving it out.
- **Batch the lookups for a page, never one per row.** A page of 20 payments needs member names and staff names. Two queries with `Contains(ids)` cost the same for 1 row or 100; one query per row is the "N+1" problem that only shows up once there is real data.
- **Reading another layer's table through an interface.** Staff names live in Identity's `users` table, which Application must not see (ADR 0002). `IUserNames` declares exactly the question Application needs answered, and Infrastructure answers it. That keeps the dependency arrow pointing inward without a generic repository.
- **A moment range for a business date.** "Payments of 1405/07/07" means midnight to midnight in Tehran, not in UTC. `StartOfDayUtc(from)` and `StartOfDayUtc(to + 1)` turn the dates into two UTC moments, and the filter is `>= start` and `< end`, so the index on `paid_at` can answer it. A visit at 00:10 in Tehran is still the previous day in UTC, and the tests check exactly that edge.
- **An index is a speed decision, so check what exists first.** `checked_in_at` already had one from 6.5.14. Only `paid_at` and `charged_on` needed new ones, and that migration adds indexes without touching a row, which is what a database with real data needs.
- **Absent vs empty in the URL.** `?from` missing means "the default, today"; `?from=` present but empty means "the person cleared it". Two states that a single "undefined" could not tell apart, kept apart by `params.has`.
- **Mark, don't hide.** A cancelled check-in, a voided هوازی, a refund: each stays on the list with a mark. A history that hid them could not explain why the money doesn't add up.
- **My notes:**

---

## 6.5.26 — A settlement's rows together in the payment history

- **Store a relationship; don't infer it.** The rows of one «تسویه یکجا» already shared an exact moment, so the screen could have grouped them on that. But that rests on an unwritten habit of the handlers. A `SettlementId` column says it outright, survives a later change to how the moment is set, and leaves room for one printed receipt.
- **A backfill carries old rows forward instead of refusing them.** The migration adds a nullable column, then fills it for the settlements already on the server, using the one fact those rows were known to share. Nothing is deleted or rejected, which is what a database with real data needs.
- **Volatile functions and query plans.** `gen_random_uuid()` in a plain subquery looked like "one id per group", but Postgres rescanned the subquery for every row it joined and each row got its own id. A `MATERIALIZED` CTE is computed once and stored, so a group's rows all read the same value. A local run against real-looking data caught it; reading the SQL alone did not.
- **A domain method for a step the system takes, not the user.** `JoinSettlement` is only called by the settle handlers, never with something the desk typed. So misuse (a refund, an empty id, a second settlement) is a bug, and it throws instead of returning a `Result`.
- **The database repeats the rule.** `ck_payments_settlement_payment_only` refuses a refund with a settlement id, whatever code wrote it. An integration test proves it by trying with raw SQL.
- **CASE keeps a correlated subquery from running for nothing.** `SettlementId == null ? null : db.Payments.Sum(...)` becomes `CASE WHEN ... THEN (subquery)`, so a payment taken on its own never runs the sum. Without the guard, EF's null semantics would compare `NULL = NULL` as true and sum every loose payment.
- **The heading counts the whole handover, not the page.** A filter or a page boundary may hide some rows of a settlement. The total and item count come from the API over all of its rows, so the heading never claims a smaller handover than the desk took.
- **Group on the client when the rows are already neighbours.** The API keeps a flat list (paging and filters unchanged), and `groupBySettlement` folds neighbouring rows of one settlement into a group. That works because every row of a settlement has the same `PaidAt` and the list is ordered by it.
- **My notes:**

---

## 6.5.27 — Cardio-only visit (ورود فقط هوازی)

- **A flag on the row, not a new kind of row.** A cardio-only visit is still a member's visit: it holds a locker, buys from the cafe, owes money and is moved and cancelled like any other. One `is_cardio_only` column keeps every one of those paths working and changes only the three that differ: check-in, check-out and the nightly job.
- **Keep the id, change what it means, and say so.** The visit still names the member's plan, so the board shows the plan's sessions without a second lookup. What the plan id means changed ("the plan they came in on", not "the plan a session came from"), so the cancel handler now asks `IsCardioOnly` before it gives a session back. The doc comment on `SubscriptionId` records the new meaning, because a reader would otherwise assume the old one.
- **A query that changes nothing next to one that does.** `InEffectToday` may close an exhausted plan and move a queued one forward; it is written for a check-in that consumes a session. `PlanForCardioOnly` answers a different question (does this member hold a plan?) and must touch nothing, so it is its own method, with a test proving the queue does not move.
- **A default that refuses.** `CheckOut(..., hasCardioCharge = false)`: a caller that forgets to ask about the charge gets a refusal on a cardio-only visit, not a silent close. When a parameter guards a rule, its default should be the safe side.
- **The same lock as the action you race.** Voiding a charge takes the member's lock. Check-out of a cardio-only visit takes the same lock before it reads "is there a charge?", so a void cannot slip in between the check and the close.
- **A new column on a table with real data.** `AddColumn(..., defaultValue: false)` gives every existing row a value in the same statement, so nothing is refused and nothing is backfilled by hand. The check constraint (`NOT is_cardio_only OR member_id IS NOT NULL`) passes for all of them by construction.
- **One more state, everywhere a state is listed.** `LockerState` gained `cardio`, and TypeScript's `Record<LockerState, ...>` made every table of colours, labels and counts fail to compile until it had an entry. The type found the places a search would have missed.
- **My notes:**

## 6.5.28 — Miscellaneous sale from the locker (فروش متفرقه)

- **A new kind before a new table.** A sale with a typed name and price is "money owed for something during a visit", which `ServiceCharge` already is. Adding a kind kept payments, debt, «تسویه یکجا», voids with refunds and both histories working unchanged; a new table would have meant a fourth payment target and a wider one-target check constraint on `payments`. The cost is that every place assuming "a charge is هوازی" had to filter by kind, and those were found by reading each `ServiceCharges` query.
- **Nullable columns tied together by a check constraint.** `description`, `quantity` and `unit_price` belong to one kind only. The constraint says "all three or none, and only for that kind, and the amount is exactly price × quantity", so the database refuses a half-filled row even if the code is bypassed.
- **A partial unique index can narrow its filter.** "One live هوازی per visit" became `WHERE voided_at IS NULL AND kind = 'Cardio'`: the same index, now silent about miscellaneous sales, which may repeat.
- **Two entry points, each guarding the other.** `ServiceCharge.Record` refuses `Miscellaneous`, because only `RecordMiscellaneous` takes a name and a quantity. A factory that would build an invalid row for one value of its argument should refuse that value, not trust the caller.
- **One save for the sale and its payment.** The handler adds both and calls `SaveChangesAsync` once, so EF Core writes them in one transaction. No member lock is needed: nothing else can pay a charge that does not exist yet.
- **A screen choice that the API sees as two parameters.** The history filter offers هوازی and متفرقه as two sources; the API has one `Source` plus `ServiceKind`. `paymentSourceQuery` is the single place that translates one into the other.
- **`useWatch` instead of `form.watch`.** The React Compiler cannot memoize a component that calls `watch()`; `useWatch` subscribes to the fields it needs and keeps the live total compatible.
- **My notes:**

## 6.5.29 — Purchase tiles in the locker box, فروشگاه and آنالیز

- **Generalise by what really differs.** The first pass gave آنالیز the shop's name/quantity/price. Once it became "only a price", it turned out to be the هوازی shape (a single amount) with the shop's rules (many per visit, never edited). So the code now asks two separate questions: "single amount or item lines?" (which factory and endpoint) and "is it sold at the desk?" (`ServiceCharge.IsSaleKind`: editing and cancel ticks).
- **The cheapest migration is the one you delete.** `AddAnalysisSale` was never released, so it was rolled back locally (`dotnet ef database update AddMiscellaneousSale`) and removed (`dotnet ef migrations remove`). With آنالیز carrying no item columns, the 6.5.28 constraint already describes it. `dotnet ef migrations has-pending-model-changes` confirms the model and the last migration agree.
- **One request, many rows, all or none.** The shop endpoint takes a list of items and calls `SaveChangesAsync` once, so EF Core writes every row in one transaction; the domain checks each item first, and one bad item refuses them all.
- **No user-defined conversion to an interface.** `Result<IReadOnlyList<T>>` cannot be produced from a `List<T>` by the implicit operator, because C# never applies user-defined conversions to interface types; `Result.Success<IReadOnlyList<T>>(list)` says it outright.
- **Form errors have the shape of the form.** React Hook Form reads `errors.items[0].description`, a nested object. The hand-written `zodResolver` used flat dotted keys, which worked only while every form was flat; it now builds the nesting from each Zod issue's path.
- **`useFieldArray` for repeating lines.** It gives each line a stable `id` for React's `key`, and `append` / `remove` that keep the form's values and errors lined up with the right row.
- **Colour as design tokens.** Each tile reads `bg-tile-*` and `text-tile-*-ink`, defined once in `index.css` for light and dark, never as raw colours in a component.
- **One component, two looks.** `ServiceChargeBox` shows a compact one-line summary in a table cell and a large tile in the locker box, chosen by a `tile` prop, so the dialogs and rules behind it exist once.
- **My notes:**

## 6.5.30 — Sales in the history (فروش‌ها در تاریخچه)

- **One list from three tables: `UNION ALL` in the database.** Sales live in subscriptions, service charges and cafe orders. The list is paged and filtered by "paid or not", so it cannot be merged in memory without loading every sale of the range to show 20. `Concat` on `IQueryable`s becomes `UNION ALL`, and `Where`, `CountAsync`, `OrderBy`, `Skip` and `Take` after it wrap the union in a subquery, all in one SQL statement.
- **What a set operation needs from each branch.** EF Core matches the branches column by column, so each projects into the same small class (`SaleRow`) with the same members, set with an object initializer. A constant per branch (`Source = SaleSource.Cardio`) is fine; the three charge kinds are three branches for that reason.
- **Keep the union narrow, describe the page afterwards.** The union carries only what it is sorted and filtered by (id, amount, net paid, moment, undone). The names, plan numbers and cafe lines are read for the 20 rows of the page, one batched query per table. Wide unions with many nullable columns are where set-operation translation gets fragile.
- **A computed status filtered in SQL.** "Paid" is not stored (§4: it is calculated). Each branch computes net paid as a correlated `SUM` subquery, and the filter `NetPaid >= Amount` runs on it in the database. EF wraps a non-nullable `Sum` in `COALESCE(..., 0)`, so an item with no payments is 0, not NULL.
- **A filter's meaning is not a status's meaning.** `SalePaidFilter` has two values while `PaymentStatus` has three. "Unpaid" here means "still owes", which takes in `Partial`. Reusing `PaymentStatus` as the filter would have made the API say one thing and mean another.
- **An enum only seen in a query string.** Response enums get `JsonStringEnumConverter` on the property, which is also what makes OpenAPI describe them as strings. `SalePaidFilter` appears in no response, so the converter goes on the enum type itself; without it the generated TypeScript said `number`.
- **A policy per endpoint, not per group helper.** The history endpoints shared a `Group(...)` helper hard-wired to `StaffOrOwner`. A parameter with that as its default lets `/api/sales` be `OwnerOnly` without touching the other three.
- **Role-dependent tabs and links that arrive early.** Until the signed-in user is loaded, the page does not know which tabs exist. It keeps any known tab from the URL meanwhile and only falls back once the role is known, and it asks for sales only when the role is confirmed Owner. A Staff member with an Owner's link sees the check-ins, and the API is never asked.
- **My notes:**

## 6.5.31 — Services for guests, and the guest debt list (خدمات مهمان، بدهی مهمان‌ها)

- **Widening a rule is a nullable column, not a new table.** A guest's هوازی is still a `ServiceCharge`; only `MemberId` became `Guid?`. The migration is one `ALTER COLUMN ... DROP NOT NULL`: every existing row already satisfies it, so production data is carried forward untouched.
- **The compiler finds every place that assumed "always a member".** Changing `Guid` to `Guid?` broke the member-debt query (`memberIds.Contains(charge.MemberId)`) and the history's name lookup. Each error was a spot that would otherwise have silently mixed a guest's charge into a member's debt or shown an empty name.
- **Which row to lock depends on who owns the money.** Payments, voids and amount changes on one charge are serialized by a row lock. A member's charge locks the member (every payment of theirs takes it); a guest's has no member, so it locks the visit, the same lock the guest's check-out and «تسویه یکجا» take. `ServiceChargeLock` makes that choice in one place.
- **Check, lock, check again.** Recording a purchase on a guest's visit reads the visit as open, but the check-out could close it a moment later. So the handler takes the visit's lock and asks "still open?" again inside the transaction (`GuestVisitLock`). Without the second check, a charge could land on a guest who has already left and owe money nobody can collect.
- **One helper so three callers agree.** Check-out, cancel and «تسویه یکجا» all ask "what does this guest still owe?". `GuestPurchases.UnpaidAsync` answers once, cafe and charges together, so the box's total, the refusal and the payment can never disagree.
- **A worklist is a filtered union.** «بدهی مهمان‌ها» uses the 6.5.30 pattern: two `IQueryable`s (charges, cafe orders) concatenated into `UNION ALL`, filtered by "net paid < amount" in SQL, then paged. A row disappears by itself once it is paid; nothing has to remove it.
- **Renaming an error code is an API change.** `Attendance.GuestHasUnpaidCafe` would have lied once هوازی counts too, so it became `GuestHasUnpaidPurchases`. The frontend maps codes to Persian, so `errors.ts`, the tests and the docs changed with it in the same task.
- **Cache keys follow the money.** Paying a guest's charge changes the locker's «بدهکار» and the debt list, so the service-charge mutations now invalidate `lockerKeys` and `guestDebtKeys` too. Stale lists are what a desk notices first.
- **My notes:**

## 6.5.32 — Totals in the history (جمع در تاریخچه)

- **One query object, two consumers.** The list and its totals must agree on which rows count, or the figure under the table lies. The filtered `IQueryable` moved out of the handlers into `SaleRows` and `PaymentRows`; the list pages it, the totals sum it. Because an `IQueryable` is a description of SQL, not data, sharing it costs nothing: each handler adds its own `Skip/Take` or `SUM` and EF writes one statement each.
- **An interface for a shared filter.** `ListSalesQuery` and `SalesTotalsQuery` both implement `ISalesFilter`, so `SaleRows.Matching(ISalesFilter)` takes either without a mapping step. The records stay separate so the totals endpoint's OpenAPI shows no `page` parameter it would ignore.
- **Validator rules shared with `Include`.** `SalesFilterValidator` is an `AbstractValidator<ISalesFilter>`; each request's validator calls `Include(new SalesFilterValidator())`. That works because `IValidator<in T>` is contravariant: a validator of the interface is a validator of every type implementing it. The error property names stay `To`, `Source`, `Paid`, as before.
- **Summing in the database with `GroupBy(x => 1)`.** Several sums in one `SELECT` come from grouping on a constant and projecting `group.Sum(...)` for each figure. No row means no group, so `FirstOrDefaultAsync` returns `null` and the handler answers zeros. Three separate `SumAsync` calls would have run the union three times.
- **A conditional inside `Sum`.** `Sum(s => s.NetPaid < s.Amount ? s.Amount - s.NetPaid : 0m)` becomes `SUM(CASE WHEN ... END)`. Clamping per row matters: summing `Amount − NetPaid` across rows would let one overpaid sale hide another's debt.
- **A separate endpoint when the audience differs.** The payments list is Staff-or-Owner; its totals are Owner-only. Putting them on the list's response would have meant a field that is sometimes `null` depending on who asks. `/api/payments/totals` with `OwnerOnly` says the rule in the policy, where it is enforced and tested.
- **Leave the page out of the cache key.** The totals' query key holds every filter except `page`, so turning a page reuses the cached totals instead of asking again.
- **My notes:**

## Birth date as three dropdowns (تاریخ تولد با سه فهرست، 1405/07/12)

- **Fit the control to how far back the date is.** A calendar works for dates near today, like a payment date. A birth date is usually 20 to 50 years back, and a calendar makes you page back through hundreds of months. Three short lists (day, month, year) reach any date in three choices. That is why mobile banking apps use them.
- **A native `<select>` cannot be made shorter.** The browser decides how tall the open list of a native `<select>` is, and on a desktop the day and year lists filled the screen. So each box is a small custom dropdown: a button with `role="combobox"` and a `role="listbox"` underneath with `max-h-52 overflow-y-auto`, so it shows about six rows and scrolls. No package was needed.
- **Keyboard and screen readers have to be rebuilt by hand.** A native select gives arrow keys, Enter, Escape and type-ahead for free. The custom one follows the WAI-ARIA "select-only combobox" pattern: focus stays on the button, `aria-activedescendant` points at the highlighted row, and typing «1370» jumps to ۱۳۷۰. That is the trade-off of a custom control: more code to get what the browser already did.
- **`onMouseDown` + `preventDefault` keeps focus where it is.** Clicking a row would normally blur the button and close the list before the click lands. Cancelling the list's mousedown keeps focus on the button, so its blur still means "done". The calendar field uses the same trick.
- **One value, three choices, and "half chosen" means empty.** The field still sends one ISO date. Until day, month and year are all chosen it sends `""`, so the form's existing "required" rule rejects a half-chosen date. Nothing new had to be added to the schema.
- **Keep local choices apart from the committed value.** The three choices live in local state and are kept while the form's value is still `""`. They are reset only when the form supplies a different value (an edit form loading), using the same `committed` comparison `JalaliDateField` uses.
- **Dependent options are clamped, not cleared.** The day list follows the month, and Esfand follows the leap year (`jalaliToIso(year, 12, 30) !== null`). If 31 Farvardin is chosen and the month becomes Mehr, the day becomes 30 instead of being cleared, so the user does not have to choose the day again.
- **A group with a label is one field to a screen reader.** `role="group"` with `aria-labelledby` names the three boxes «تاریخ تولد» as a set, and `aria-describedby` points at the error, the same wiring every other field here has.
- **My notes:**

## 6.5.33 — Remove the guest debt list (حذف بدهی مهمان‌ها)

- **Removing a feature is a vertical slice too.** Because the code is organized by feature, the page went as a few folders (`Application/GuestDebts`, `features/guestDebts`, its endpoints file and its tests) plus one line each where it was wired in: `Program.cs`, `DependencyInjection.cs`, the router, the menu and three `invalidateQueries` calls. A type-organized codebase would have left pieces in every "Handlers" and "DTOs" folder.
- **Change the rule, not only the screen.** The page existed because auto-checkout closed a guest visit that still owed money, and that money needed somewhere to be paid. Deleting the page alone would have left those debts with no place to settle them. The fix moved upstream: an owing visit stays open, so its locker and box show the debt like any other open visit.
- **A background job takes the same lock as the desk.** `AutoCheckoutHandler` now opens a transaction and calls `LockAttendanceAsync` before reading `GuestPurchases`, the lock check-out and every guest purchase take. Without it, a cafe order saved between the job's read and its close would land on a visit the job had just closed as "nothing owed".
- **Regenerate types against the code you changed.** `gen:api` reuses any API already on :5134, which here was an older build, so the old endpoint stayed in `schema.d.ts`. A second copy of the new build on a spare port gave the right document without stopping the developer's own API.
- **My notes:**

## 6.5.34 — Member list by latest visit, with tags and a sessions column (ترتیب آخرین ورود، برچسب‌ها، ستون جلسات)

- **Sorting on a value from another table.** The list selects each member with a correlated subquery (`Max(CheckedInAt)` over their visits), orders by it, and only then projects to the response. The order is decided in SQL, before `Skip`/`Take`, so page 2 continues where page 1 stopped. Sorting a page in memory would only reorder the 20 rows it happened to fetch.
- **Nulls in a descending order.** Postgres puts `NULL` first in `ORDER BY … DESC`, so members who never came would have topped the list. `OrderBy(last == null)` first makes "never came" explicit instead of depending on the database's default.
- **A partial index that matches the query.** `(member_id, checked_in_at) WHERE cancelled_at IS NULL` holds only the visits the subquery reads, already in order, so each member's latest visit is one index lookup. A migration that only adds an index refuses no existing row.
- **Pick the rule's home by who else needs it.** At first "plan ended" lived in the Domain (`SubscriptionSchedule.HasEndedPlan`), checked on the rows of a page. Then it became a filter, and a filter must run in SQL before the paging, or page 2 would not continue where page 1 stopped. Two copies of one rule (C# for the tag, SQL for the filter) can drift, so the tag moved into `MemberListRows`, one query that both filters on it and shows it. A member never gets both tags: the same query compares which happened later. The trade-off: it is tested by integration tests against Postgres rather than by fast unit tests. Which plan the bar shows stays in the Domain (`CurrentPlan`), because nothing filters on it.
- **Batch per page, not per row.** The tags and the bar come from one query each for the whole page (`pageIds.Contains(...)`), the same pattern as debt and frozen, so 20 rows cost a fixed number of queries.
- **My notes:**

## 9.1 — Financial reports API (گزارش مالی)

- **One read, every breakdown.** Each range is read with one payments query and one expenses query, and the totals by source, method, staff member, category and day are all added up from those same rows in C#. Separate `SUM` queries per breakdown would be shorter to write, but two queries can disagree about which rows counted; one list cannot. The trade-off is sending rows instead of sums: a year of one gym's payments is a few tens of thousands of small rows, which is cheap.
- **A business day is a time-zone question.** A payment at 23:30 in Tehran is 20:00 UTC of the same date, but one at 00:10 is the next day. The range becomes two UTC moments with `IGymCalendar.StartOfDayUtc` (served by the index on `paid_at`), and each moment is turned into its day with `TimeZoneInfo.ConvertTime`, like the chart under the map. SQL `AT TIME ZONE` would also work, but it needs the provider's functions in Application, which only knows EF Core.
- **Cash basis next to sales.** Revenue is money received by `PaidAt` (what reached the drawer or the account); sales are what was sold in the range, by the sale's own day. With open accounts (حساب باز) the two differ by exactly the new debt, so the dashboard shows both, and neither replaces the other.
- **Reuse the query, not the endpoint.** The sales figure and the receivables come from `SaleRows`, the history's own union of subscriptions, charges and cafe orders. A small private record implements `ISalesFilter` with no member and no kind. So "what is owed" means the same thing in the history and on the dashboard, and a test checks that the two match.
- **A fixed id for a row the code depends on.** Cafe gross profit needs the «خرید بوفه» category. Looking it up by name would break the day the Owner renames it, so the id the migration seeded is now `ExpenseCategory.CafePurchasingId` in Domain, and the seed uses that constant instead of repeating the Guid.
- **Nullable query parameters for a clear error.** `From` and `To` are `DateOnly?` even though both are required. With non-nullable parameters, a missing date fails in the model binder with a generic 400. As nullable, the request reaches the validator, which answers `Reports.DateRangeRequired` on the right field, and the frontend can show a Persian message for it.
- **Fixed lists stay fixed.** `BySource` always has all six sources and `ByMethod` all three methods, zeros included, in a set order. A chart or a card row can then be drawn without checking whether a key exists. `ByStaff` and `ExpensesByCategory` list only who or what appears, because those lists grow with the gym.
- **Comparing with the previous range.** The previous range is the same number of days, ending the day before `from`. It is computed on the server, so every client compares the same way.
- **My notes:**

## 9.2 — Operational reports API (گزارش‌های عملیاتی و نیاز به اقدام)

- **A shared base validator for a shared rule.** Four reports take the same range, so the range rules moved from the financial report's validator into `ReportRangeValidator<TQuery>`, which works with any query that implements `IReportRangeQuery`. Each report's validator is now one line that derives from it. The rule and its error codes exist in one place. Copying it four times would have let the copies drift apart.
- **A calculated status has to be written out as SQL.** `Subscription.GetStatus(today)` is C#, so the database cannot run it inside a `WHERE`. The reports write the same conditions (not cancelled, not frozen, started, not ended, a session left) as LINQ the database can count. This is a second copy of the rule, so the tests check every edge (3 vs 4 sessions, 5 vs 6 days, an exhausted plan, a frozen one) against the dates the rule gives.
- **Pin the clock for date rules, use the real one for wiring.** "No visit for 10 days" and "sold within 30 days of the end" depend only on today, so `OperationalReportsTests` builds the handlers with a `FakeTimeProvider` and writes rows with exact dates. `OperationalReportsEndpointTests` uses the real API and clock and checks only the wiring: roles, validation, a real check-in, a real cafe order.
- **Days on the server, months in the browser.** Jalali months are a display concern, and the server stores Gregorian dates only. So the renewal and new-member figures come back day by day, and the dashboard adds the days up into Jalali months. The API stays calendar-neutral, and changing the chart's grouping later needs no server change.
- **Leave out what is not decided yet.** A plan that ended 10 days ago and has not been renewed might still be. Counting it as "not renewed" would make the latest month look worse every time. It is reported as "waiting" and left out of the rate until its 30 days are over.
- **Group a union by a nullable key.** Old debts group `SaleRows` by the new `MemberId` column. Walk-ins and guests share the `null` key, so they come back as one row, which becomes the "without a member" figure beside the list. The list plus that figure equals the receivables' oldest age, and a test checks it.
- **A query keyword can't be a variable name.** Inside LINQ query syntax, a local named `from` makes the compiler read `>= from &&` as the start of a new `from` clause. The handler names its range `firstDay`/`lastDay` there.
- **My notes:**

## 9.3 — Dashboard UI (داشبورد)

- **Pure functions under the page.** Preset ranges (`range.ts`), the percent change, the renewal rate and Jalali-month grouping (`figures.ts`) are plain functions with their own unit tests. The page only wires them to queries. Edge cases like a leap Esfand or a month boundary are tested in milliseconds, without rendering anything.
- **The URL holds the range.** `?from=&to=` is read with `useSearchParams`, as in the history. A reload or a shared link opens the same figures, and the default (this month) leaves the URL clean. The button that looks pressed is worked out from the range (`presetOf`), so state and URL can't disagree.
- **Check on the page what the API would refuse.** `rangeError` gives the API's own codes (`Reports.*`), and the queries stay disabled (`enabled: false`) until the range is valid. The Owner sees the Persian message at once, and no request is sent that is known to fail.
- **`keepPreviousData` for a smoother switch.** When the range changes, the old figures stay on screen until the new ones arrive, instead of the page going blank.
- **SVG and RTL don't mix by themselves.** SVG text anchors depend on text direction, so inside an RTL page Recharts' axis labels slid over the bars. The fix is to draw the chart LTR, reverse the axes so time still runs right to left, and start each label with an invisible right-to-left mark so «۶ میلیون» keeps its word order. Where a chart needed no axis (bar lists), plain HTML was simpler and right by default.
- **Color is checked, not eyeballed.** The two series colors were run through a colorblind-safety validator for both themes and stored as `--chart-1` / `--chart-2` tokens. A change arrow always comes with a word, so meaning never depends on color alone.
- **Look at it in a browser.** All jsdom tests passed while the labels overlapped on screen. jsdom draws charts at zero size, so the tests check the figures around the charts, and the geometry had to be checked by eye.
- **My notes:**

## 9.4 — Cheque reminders (یادآور چک)

- **A status read from the fields, not stored.** A cheque is pending, passed or cancelled depending on whether `PassedAt` or `CancelledAt` is set. A separate status column could disagree with those two, so there isn't one. The enum (`ChequeStatus`) is worked out in Application for the response and the filter. The database guarantees the two moments are never both set (`ck_cheques_not_passed_and_cancelled`).
- **Final states make the rules short.** Passed and cancelled both end the cheque. One private check (`CheckPending`) guards edit, pass and cancel, and a mistake afterwards is a fresh cheque. The same idea keeps a voided expense final: a row that can still change after it "ended" makes the history arguable.
- **Rules that need today stay out of check constraints.** "Not passed before its date" depends on the gym's today, which moves, while a check constraint has to hold for the row forever. The entity enforces it with `today` passed in. The database keeps the rules that never change: amount > 0, a reason with every cancel, a user with every mark.
- **One converter on the type for query and response.** `[JsonConverter(typeof(JsonStringEnumConverter<ChequeStatus>))]` sits on the enum itself. The response then sends `"Pending"`, the query string takes `status=Pending`, and the OpenAPI document (and so the generated TypeScript type) describes it as names in both places.
- **Invalidate what shows the same data.** Passing a cheque changes the register and the dashboard's «نیاز به اقدام». The cheque mutations invalidate both query keys, so going back to the dashboard never shows a cheque that was already passed.
- **Confirm in the page, not with `window.confirm`.** «پاس شد» opens a row under the cheque that says it's final and links to the expenses page, instead of using a browser dialog. The confirmation can be tested, it can say more than yes/no, and it doesn't block the page.
- **My notes:**

## 9.4 follow-up — Cheques and instalments (چک و قسط)

- **One entity with a `Kind` instead of two copies.** A cheque and an instalment share every field, the register, the totals and the reminder; only two rules differ (a cheque is not paid before its date, an instalment says «قسط n از N»). `Payable` holds both with `Kind`, and the two differences are an `if` on the kind. Two entities would mean two tables, two lists and two reminders to keep in step.
- **Renaming while it is cheap.** `Cheque` became `Payable` because an entity named after one kind would mislead once it held two. 9.4 was committed but not released, so the rename cost a new migration and nothing on the server. After a release, a rename costs a data migration.
- **An entity method that returns another entity.** `payable.MarkPaid(...)` returns the `Expense` it creates, and the handler adds both and saves once. One `SaveChanges` is one transaction, so there is never a paid record without its expense. `Expense.RecordForPayable` is `internal`: only the Domain project can create an expense linked to a payment.
- **A partial unique index.** `expenses(payable_id) WHERE voided_at IS NULL` allows many voided expenses for one payment (paid, reverted, paid again) but only one standing. It also settles two «پرداخت شد» clicks racing: the second insert fails on the index even if it got past the code.
- **NULL passes a check constraint.** In Postgres a check that evaluates to NULL counts as satisfied. `installment_number >= 1` on a NULL number is NULL, so the instalment branch needs explicit `IS NOT NULL`s, or an instalment without numbers would slip through.
- **A linked record locks its partner.** The expense written by a payment refuses edit and void (`Expenses.LinkedToPayable`); the only way to change it is to send the payment back to pending, which voids it with the same reason. One owner for the change keeps the register and the expenses from disagreeing.
- **`useWatch` instead of `form.watch`.** The React Compiler cannot memoise a component that calls `watch()`; `useWatch({ control, name })` subscribes to one field as a hook, so the form can show «قسط n از N» only for an instalment without the lint warning.
- **My notes:**

## 9.3 follow-up — Plans sold on the dashboard (تعداد پلن فروخته‌شده)

- **A count and an amount can follow different clocks.** The bar's length is money received (by `PaidAt`); the count on it is plans sold (by the sale's own day). A plan sold yesterday and paid today is today's money and yesterday's sale. Both are right, so the count is written on the bar in words rather than drawn as a second bar on the same scale.
- **Count with the same rule you sum with.** The counts come from the same `SaleRows` query that gives «فروش», grouped by source instead of summed. Only the single-visit split needed its own small query, because the union knows "a plan", not "a single visit", and it repeats the union's rule (sold in the range, not cancelled).
- **Display order belongs to the screen.** Moving the cafe above فروشگاه was a frontend list (`revenueSourceOrder`). The API keeps its fixed order, because other readers and tests rely on it.
- **A second API on a spare port.** A running `Gym.Api` locked the normal build folder. `dotnet test --artifacts-path <folder>` built everything elsewhere, and the API built there was run on port 5199 just to generate `schema.d.ts`. The developer's own API was left alone.
- **My notes:**

## Follow-up — Every date chosen like a birth date (همهٔ تاریخ‌ها مثل تاریخ تولد)

- **One component, settings for the differences.** The birth date and every other date had the same three boxes and differed only in the years offered and whether the date can be cleared. Both are now thin wrappers around one private `DropdownDateField` that takes those two things as props. A fix to the boxes lands in every date field at once.
- **A range that moves on its own.** The business years run from ۱۴۰۴ to "this Jalali year + 3", worked out from `gymToday()` on each render, so no one has to edit a constant every Nowruz. The test pins the clock with `vi.setSystemTime` to check the exact list.
- **Removing a dependency is a cleanup too.** Once nothing typed a date, the calendar library, its companion package, its dark-theme CSS and three conversion helpers had no callers. Leaving them would mean code to maintain and a build that ships unused bytes. Their useful tests (Nowruz, the 30th of Esfand) moved to the functions still in use.
- **Test helpers follow the UI's contract, not its markup.** Page tests choose a date with `chooseDate(label, "1405/08/15")` and read one with `dateShown(label)`. When the widget changes again, only `test/jalaliDate.ts` changes, not every page test.
- **My notes:**

## Follow-up — The date filters keep the calendar (تقویم در فیلترها)

- **Consistency is a default, not a law.** Three dropdowns suit a date you set once (a cheque's date). A filter is changed again and again, and there typing `۱۴۰۵۰۶۱۰` or clicking a day beats three lists. So the line runs between *entering* a date (a form) and *searching* by one (a filter), not between pages. The rule now names the exception and says why, so nobody "fixes" it back later.
- **Git as the source for a revert.** The removed component came back with `git show <commit>~1:<path>` and `git checkout <commit>~1 -- <files>`, exactly as it was tested and released, instead of being rewritten from memory.
- **A check CI runs belongs in the local routine.** `npm run lint` does not check formatting; CI's `format:check` does, so 13 unformatted files kept the frontend job red while every test passed. Running the same command locally before a commit catches it at the cheap moment.
- **My notes:**

## Follow-up — The header alert for cheques and instalments (هشدار چک و قسط در هدر)

- **A small endpoint for a screen that is always on.** The header is on every page, so its query runs often. Reusing `needs-attention` would recompute every member list each time to read one of them. A dedicated `due-soon` query reads one indexed table and nothing else.
- **The server counts the days.** `daysLeft` is worked out from the gym's own today (`IGymCalendar`), not from the browser's clock, so a PC with the wrong date or time zone cannot move a payment in or out of the alert.
- **One query key family, one invalidation.** The key is `["payables", "due-soon"]`, under `payableKeys.all`. Every payable change already invalidates `["payables"]`, so marking a cheque paid clears it from the header with no extra code.
- **Polling where it is cheap.** The app turns off refetch-on-focus by default; this one query turns it back on and adds `refetchInterval`, because a payment can come into the 5-day window while the page sits open, and the query is tiny.
- **Default handlers in the test router.** `signedInHandlers(owner)` now answers `due-soon` with an empty list, because every Owner page now asks for it. Tests that care override it; tests that check `unexpected` stay green.
- **My notes:**

## 9.3 follow-up — A livelier dashboard (داشبورد زنده‌تر)

- **Colour as a token, not a hex in a component.** Every new hue is a `--tone-*` variable with a light and a dark value in `index.css`. A component only names the tone (`tone="green"`), so the dark theme and any later palette change touch one file.
- **One custom property, a few utilities.** A card sets `--tone` in its `style`, and four Tailwind `@utility` rules (`tone-soft`, `tone-ink`, `tone-solid`, `tone-bar`) read it. Ten hues need four utilities, not forty classes.
- **`color-mix()` makes the shades.** The soft background is the tone at 14% over transparent; the text is the tone mixed with the text colour, so it darkens on white and lightens on the dark theme by itself. Mixing *towards a dark colour* in oklch can drift the hue (an orange went purple), so the bar fades through transparency in sRGB instead.
- **Restyle without breaking the tests.** The tests find a card by its `<dt>`. Keeping `dt`/`dd` as the card's direct children (the icon sits inside the `dt`, positioned absolutely) meant 47 dashboard tests passed unchanged: they test meaning, not markup.
- **Decoration is hidden from screen readers.** Icons, the age bar and the initials are `aria-hidden`; the words beside them already say the same thing, and colour never carries a meaning alone.
- **An SVG gradient needs a safe id.** Recharts bars take `fill="url(#id)"`; React's `useId` can contain characters that break a `url(#…)`, so `svgId` keeps only letters, digits, `-` and `_`.
- **A negative amount in Persian.** `Intl.NumberFormat("fa-IR")` writes −5 as LEFT-TO-RIGHT MARK + MINUS SIGN + digits; the mark keeps the sign on the number's left inside a right-to-left line. `formatMoney` works on strings (no floats), so it copies that sign rather than formatting a number, and drops it on `-0.00`.
- **Narrow a figure where it is computed, not where it is shown.** «فروش» without فروشگاه and آنالیز is filtered in the report's query, so the card, its comparison with the range before and the line under «درآمد خالص» all agree. Subtracting on the page would need per-source sales the API does not send, and two places to keep in step.
- **Assets bundled, not linked.** The logo lives in `src/assets/brand` and is `import`ed, so Vite fingerprints it (`pasargad-logo-CpylpiM1.png`) and the browser can cache them forever. The logo was cut from a photo with `System.Drawing`: brightness became the alpha, so white lines on a dark wall became white lines on transparency.
- **A label is not an API name.** «سود ناخالص بوفه» became «سود بوفه» on the page only; the API keeps `cafeGrossProfit`. Renaming the field would change the contract, the generated types and every test for a word the Owner reads, so the screen's word and the code's word are allowed to differ, with the doc comment linking them.
- **Reuse a rule's shape, not just its code.** The conversion rate asks the renewal rate's question about a different event, so it takes the same parts: a 30-day window, "waiting" for those whose window is still open, and rate = hits ÷ (total − waiting). The developer recognises the rule, the frontend reuses `renewalRate`'s formula, and the tests check the same edges (day 30 in, day 31 out).
- **Generating types from a second API.** The API on :5134 was the developer's, built before the change. The new build was run on :5199 from `--artifacts-path` and `openapi-typescript` pointed at it; the diff was only the three new fields, a quick check that nothing else had drifted.
- **Ask what a number means before drawing it.** «فروش» counts sales whether paid or not, and an unpaid sale has no method, so "sales by card, transfer, cash" had two honest readings: what was paid on these sales, or all money received by method. They give different figures that the Owner would read as the same thing. One question settled it before any code.
- **Sold and received are two clocks.** A sale belongs to the day it was sold; its money to the day it was paid. The drawer follows the second clock only, so the till check needs «دریافتی» (by `PaidAt`, old debts in, credit out), while «فروش» and the plan cards follow the first. Mixing them showed 180,000 of «تک‌جلسه‌ای» on a day with no single visit sold: a sale from 9 Mehr paid on the 14th.
- **Write a figure for the person who reads it.** «۳ از ۴ پلن تمام‌شده؛ ۱ در انتظار» was exact and still meaningless to the Owner: it named the inputs of a formula. A sentence saying what the number answers, and the three counts it is made of with everyday labels, explain the same thing without the formula.
- **A stale process looks like a bug.** «پرداخت‌شده» and «نسیه» both read ۰ on the plan cards while the code was right: the API had been started before the commit that added `soldPaid` and `soldOwed`, so the fields were missing and the page fell back to `?? 0`. The clue was that both were zero; a real zero paid would have shown the whole amount as owed. Compare the process's start time with the commit before reading code.
- **Reuse a figure the API already sends.** «دریافتی بوفه» needed no endpoint change: the cafe's received money was already in `bySource`, behind the revenue-by-source chart. A new card is sometimes only a new view of the same row.
- **Remove a figure all the way down.** «سود بوفه» could have been hidden on the page alone, but then the API would keep computing and sending a number nobody reads, and the next person would wonder where it is shown. Taking it out of the response record let the compiler point at every place that used it, and the regenerated types did the same on the frontend.
- **My notes:**

## 9.3 follow-up — The plain dashboard for the handover (داشبورد ساده برای تحویل)

- **An annotated tag keeps a design without keeping dead code.** `git tag -a dashboard-colour-v1` names the last coloured commit for good, with a message, and `git push origin <tag>` puts it on GitHub. A branch would invite more commits; code kept behind a flag would rot unused and confuse readers. The tag costs nothing and the files come back with `git checkout <tag> -- <path>`.
- **Separate look commits from content commits, and reverting is cheap.** The colour commit said "look only: the same figures, rules and tests", so every chart and list component could be restored whole from the commit before it. Only the two files that later commits changed for content (`StatCard`, `DashboardPage`) needed a hand merge.
- **Tests that check meaning survive a restyle both ways.** The dashboard tests find cards by their `<dt>` and read text, so they passed on the plain look, on the coloured look, and on the plain look again.
- **Some colour is a rule, some is decoration.** A loss in red with its minus sign is in BUSINESS_RULES.md §12, so it stays in the plain look; the accents, icons and banner were decoration and could go. Check the rules before removing colour.
- **A mark that expires by itself.** The «جدید» badge carries its own end date and compares it with `gymToday()`, so nobody has to remember to remove it, and the test pins the clock (`vi.setSystemTime`) on the last day and the day after. ISO dates compare correctly as plain strings, which is why `today <= newUntil` needs no date library.
- **My notes:**

## 10.1 — Notification model and sender (مدل پیامک و فرستنده)

- **Write the row before you pay for the message.** A `Notification` is saved as `Pending` first and sent after. The unique indexes (one per subscription and kind, one birthday per member and Jalali year, one per cheque or instalment) then make "never pay twice" a database fact: a job run twice, or two servers at once, fail on the insert instead of sending again.
- **The event is columns, not a key string.** Each kind fills the ids that name its event (`SubscriptionId`, `MemberId` + `JalaliYear`, `PayableId`) and a check constraint keeps the others empty. Unique indexes and foreign keys can then be built on real columns, which a single `"birthday:{memberId}:1405"` text could not have.
- **Partial unique indexes.** `HasFilter("kind = 'Birthday'")` makes the index cover only the rows it is about, so "one birthday per year" says nothing about the other kinds.
- **Postgres reports one constraint, whichever it tries first.** An unknown kind breaks both the list of kinds and the event check; the test accepts either name instead of depending on the order.
- **An interface shaped by the business, not by the provider.** `ISmsSender` takes a template name and its values and returns one of five outcomes (`Sent`, `RetryableFailure`, `PermanentFailure`, `CreditExhausted`, `Unknown`). The job decides what to do from the outcome alone; Kavenegar's numeric codes stay inside the Kavenegar sender (task 10.4).
- **Expected failures are values, not exceptions.** A busy provider or a refused template is part of sending SMS, so it comes back in `SmsSendResult`. Only a bug throws.
- **Make invalid values unrepresentable.** `SmsTokens` checks Kavenegar's limits (no space, 5 or 8 spaces, 100 characters, `%token` required) in its constructor, so a value that would be refused by the provider cannot even be built, and `Fit` shortens free text to fit before that.
- **A safe default for a setting that costs money.** `Sms:Provider` defaults to `Fake`, and an unknown name stops the app at startup (`ValidateOnStart`): a typo can neither send real SMS nor silently send none.
- **A fake at the boundary.** `FakeSmsSender` is a real implementation that only logs, chosen by configuration, and the test host forces it. NSubstitute stays available for the tests that need a scripted failure (task 10.3).
- **Personal data stays out of logs.** The fake logs the template and the last four digits of the number, never the values (they hold a member's name).
- **A record with a checked property.** A positional `record` can declare its own property for a parameter (`public string Token { get; } = Check(Token, ...)`), which keeps the short syntax and adds validation.
- **My notes:**

## 10.2 — SMS settings (تنظیمات پیامک)

- **One settings row, again.** `SmsSettings` follows `PriceList`: the migration seeds the row with a fixed id, a check constraint on the id keeps a second one out, and `xmin` plus the client's `version` refuse a stale save. A pattern the codebase already has is cheaper to read than a new one.
- **Store flat, hand out grouped.** Each field is its own column, so every check constraint reads like the rule it repeats (`NOT birthday_enabled OR (... IS NOT NULL ...)`). `For(kind)` returns the four columns of a kind as one `SmsKindSettings` record, which is what the page and the daily jobs want to work with.
- **"On means filled" in two places.** The entity refuses to turn on a kind with an empty field (`Sms.SettingsIncomplete`), and the database refuses the same row with a check constraint, so a hand-written `UPDATE` cannot get around it either.
- **One check, three callers.** `CheckThreshold`, `CheckSendTime`, `CheckTemplateName` and `CheckComplete` are static methods on the entity. `Update` uses them, the validator reports each one under its own field (`birthday.threshold`), and the frontend schema repeats the same ranges, so the three can't drift apart.
- **The assembly scan registers every validator.** `AddValidatorsFromAssembly` registered a child `AbstractValidator<SmsKindSettings>` whose constructor took the kind, and the host couldn't start because DI had no `NotificationKind` to give it. A `Custom` rule per kind that adds failures with nested property paths gives the same field errors with nothing to register.
- **A control that can only make valid values.** The send time is two selects: hours ۸ to ۲۲, minutes on the quarter. Choosing an hour fills in :00, and ۲۲ offers only :00, so the form can't build a time the server would refuse. The server still checks it, because the API is not only this page.
- **A switch that locks one way.** A kind's switch is disabled while the kind is off and not filled. One that is already on stays clickable even after a field is emptied, so the Owner can always turn it off; the save then says what is missing.
- **`TimeOnly` and Postgres `time`.** Npgsql maps `TimeOnly` to `time without time zone`, and JSON carries it as `HH:mm:ss`. A send time is a time of day in the gym's zone, not a moment, so it has no date and no offset.
- **My notes:**

## 10.3 — The daily jobs (ارسال روزانهٔ پیامک)

- **Write, send, record: one at a time.** Each message is saved `Pending`, then the request is made, then the outcome is saved. If the app dies in between, the next run finds the row still `Pending` and marks it `Unknown` (`MarkInterrupted`) rather than sending it again: when you cannot know whether you already paid, the safe answer is "do not pay again, let a person decide".
- **The query narrows, the domain decides.** `SmsCandidates` asks the database for the likely rows (with the parts that need other tables: the member is active, has not renewed, has no message yet), then `SmsAudience` has the last word on each. The rule is written once, in the Domain, and unit tested without a database.
- **A window, not a single day.** "At most N days away, today included" means a missed run, a late sale or a raised number still reach people the next day, and the unique indexes make the overlap between days harmless. "Exactly N days before" would lose them for good.
- **Retries in rounds.** A busy provider is retried after everyone else has had their turn, all together, waiting 1 minute and then 5. Retrying one message at a time would let a provider outage hold a run for hours.
- **Check the limit before you wait.** `SmsRetrySchedule.NextDelay` gives up when the next try would land after 22:00, so the run never sleeps only to find it may not send. Adding the delay as a `TimeSpan`, not with `TimeOnly.Add`, stops 23:58 + 5 minutes from wrapping round to "00:03, early".
- **Waiting on an injected clock.** `Task.Delay(delay, timeProvider)` waits on the `TimeProvider`, so a test with `FakeTimeProvider` ends the wait by calling `Advance` — no real minutes in the test suite.
- **Scheduling when the data changes, not at startup.** The runs are Hangfire recurring jobs created or removed when the settings page is saved (`ISmsRunSchedule`). Hangfire stores them in Postgres, so they survive a restart, and startup never has to read a table that might not be migrated yet.
- **One lock for all kinds.** `[DisableConcurrentExecution]` locks on the job method, whatever its arguments, so the four kinds queue behind each other. That is what makes "a `Pending` row at the start of a run is left over" true.
- **A test host must not run real schedules.** The integration tests' host runs a real Hangfire server, so the factory swaps the schedule for `RecordingSmsRunSchedule` (`ConfigureTestServices`). The real schedule is tested on its own and removes the jobs it wrote.
- **The configuration binder appends to lists.** A `TimeSpan[]` option with a default in code would get appsettings' values added after it, not instead of it; the default is empty and the validator insists on one wait per retry.
- **The Jalali calendar is in .NET.** `System.Globalization.PersianCalendar` gives the Jalali year, month and day and leap years, so the server needs no package to find a birthday by the Jalali day or to write `۱۴۰۵/۰۷/۲۰` in an SMS.
- **My notes:**

## 6.5.35 — Cardio-only without a plan (ورود فقط هوازی بدون اشتراک)

- **A "bug" that is a rule.** The code did exactly what BUSINESS_RULES.md said; the rule was wrong for the gym. The fix starts in the rules document, and the old rule is kept there as "replaces …", so the next reader knows it was a decision and not an accident.
- **From `Result<T>` to `T?`.** `PlanForCardioOnly` used to answer "the plan, or why not". Once "no plan" stopped being a refusal, a nullable return says the new truth: `null` is a normal answer, not a failure, so it is no longer an `Error`.
- **Relaxing a check constraint safely.** The database rule "a member's visit has a plan" becomes "… unless it is cardio-only". Loosening a constraint never refuses existing rows, so the migration is safe on the server's real data. Its `Down` tightens it again and would fail once a visit with no plan exists; that is why a rollback leaves the database as it is.
- **Keep one constraint name, change its meaning.** The name `ck_attendances_subscription_with_member` and the C# constant stay, so the existing guest test still finds it; only the SQL changes, and a new test covers the new half.
- **Building past a locked DLL.** A running `dotnet run` locks `bin/Debug`. `-c Release` (and `dotnet ef … --configuration Release`) builds into `bin/Release`, so the API can keep running while you build and test.
- **My notes:**

## 6.5.36 — A third sale at the desk, «متفرقه» (فروش متفرقه)

- **A new enum value can need no migration.** The kind is stored as text (`HasConversion<string>()`), and no check constraint lists the allowed kinds, so `Other` fits the existing column. `dotnet ef migrations has-pending-model-changes` is the proof, not a guess.
- **Don't reuse a name that already means something in the data.** «متفرقه» was فروشگاه's old name, and its rows are stored as `Miscellaneous`. The new kind is `Other`, so old rows never change meaning.
- **When a rule lives in one place, a new case is cheap.** `IsSaleKind`, the sale-source table in `SaleRows` and `SourceOf` in the report are each one line to extend. The single-amount endpoint, debts, settling and guest check-out needed nothing new because they already asked "is this a sale?", not "is this آنالیز?".
- **Say why the code spells it out.** In `CancelCheckInHandler` the kinds are written out again instead of calling `IsSaleKind`, because EF Core cannot turn a C# method into SQL. The comment there is what reminds you to add the new kind in that place too.
- **Naming a helper by what it means.** `IsShopOrAnalysis` became `IsSomeoneElses`: the question is "whose money is this?", not "which two kinds?". The by-method figures keep their own explicit lists, because متفرقه has a card of its own.
- **Regex delimiters matter.** In `perl -pe 's|a\|b|…|'`, `\|` stands for the delimiter, so in the pattern it becomes `|`, which means "or". The empty alternative then matched at the start of the file. Pick a delimiter the text never contains (`s{…}{…}`), or use an exact-string edit.
- **My notes:**

## 10.4 — Kavenegar (اتصال به کاوه‌نگار)

- **A typed HttpClient.** `AddHttpClient<KavenegarSmsSender>` gives the class its own `HttpClient`, with the base address and timeout set once. The factory pools the connections underneath, which a `new HttpClient()` per request would not.
- **Testing HTTP without a network.** An `HttpClient` hands every request to its last `HttpMessageHandler`. Put a hand-written handler there (`StubKavenegar`) and the real sender code runs end to end: the form it posts, the address, and how it reads every kind of answer, with nothing leaving the machine and no mocking package.
- **"Did the request leave?" decides the outcome.** If no connection was made (`HttpRequestError.ConnectionError`, a name that does not resolve, TLS failing), nothing was sent and it is safe to try again. Once the request has left, a timeout or a dropped connection means it may have been sent and paid for, so it becomes `Unknown` and a person decides.
- **Two interfaces for two kinds of call.** Sending costs money and reaches a person; asking about delivery or the credit costs nothing and reaches nobody. `ISmsSender` and `ISmsAccount` keep them apart, so the safety guard wraps only the first.
- **A guard that cannot be forgotten.** The allow-list is not a switch to turn on: it is there in every environment except Production, and an empty list sends nothing. The safe state is the one you get by doing nothing.
- **A decorator.** `AllowListSmsSender` implements `ISmsSender` and wraps the real one: it decides per message whether to pass it on or hand it to the fake sender. Nothing that sends SMS knows it is there.
- **Secrets can leak through logs.** Kavenegar puts the API key in the URL, and the HTTP client factory logs every URL by default. `RemoveAllLoggers()` stops that, and a test that records every log line proves it. The test was run once without the fix to make sure it fails.
- **Validating options with the environment.** `SmsOptionsValidator` takes `IHostEnvironment` from DI, so it can refuse a setting that only makes sense on one machine (an allow-list in Production) when the app starts, not when the first message is sent.
- **A daily job when timing matters only loosely.** Kavenegar remembers delivery for 48 hours, so one check a night (23:30) asks about every message at least once and an unanswered night costs nothing. Polling every few minutes would add load for information nobody acts on.
- **My notes:**

## 10.5 — SMS history and resend (پیامک‌ها و ارسال دوباره)

- **Reusing a state machine instead of copying it.** A resend only moves the row back to `Pending` (`PrepareResend`); the outcome is recorded with the same `MarkSent`, `MarkFailed` and `MarkUnknown` the daily run uses. One set of rules for "how a send went" means the run and the resend can never disagree about it.
- **The unique index shaped the design.** One row per event is what stops a second payment, so a resend cannot write a new row: it changes the old one. The row's `Attempts` keeps the count, and the audit log keeps who resent it.
- **Two guards against a double click.** If the second click arrives while the first is sending, the row is already `Pending` and the domain refuses it. If both read `Failed` at the same moment, `xmin` lets only one save through. Each guard has its own test, because each catches a case the other cannot see.
- **The order of checks is a design choice.** The handler asks "can this message be resent?" before "is it within the sending hours?". The Owner learns what is wrong with the message first, and the endpoint tests for 404 and 409 no longer depend on the time the test suite runs.
- **Don't let a test depend on the wall clock.** The API stamps rows with the real time, so the history tests move `created_at` with SQL after saving, and the resend tests build the handler with a `FakeTimeProvider`. Run at 1 a.m. or 3 p.m., they give the same result.
- **A warning computed from data, not stored.** "Credit used up" is the latest `418` failure compared with the latest message sent. Nothing has to clear it: the next successful send makes it false by itself. A stored flag would need someone to remember to reset it.
- **A converter on the response, not on the Domain enum.** `[property: JsonConverter(...)]` on `SmsMessageResponse` sends the enums by name, and OpenAPI reuses that schema for the list's `kind` and `status` filters. The Domain enums stay free of JSON.
- **A default filter that does not stick.** With no dates in the URL, the page shows the current Jalali month. The month's first day is written into the URL only when the Owner touches a date box, so choosing a kind or a page keeps "this month" and its label.
- **My notes:**

## 10.4 (continued) — From templates to free text (ارسال متن از خط اختصاصی)

- **An interface shaped by the business pays off when the provider changes.** `ISmsSender` was built "template-first", but its callers only cared about the outcome. Switching to `sms/send` changed what one message carries (a text instead of a template and values) and nothing about how a run or a resend records what happened.
- **Store what was sent, not how to rebuild it.** `Notification.Text` keeps the finished text. The history shows it as it was, and a resend sends exactly it, even if the wording in the code changes in a later release.
- **A migration that rewrites data carries the old rows forward.** `SendSmsAsText` adds the new column, fills it with SQL from each row's kind and values, and only then drops the old columns. Dropping first would have lost the values the text is built from.
- **Test a data migration by stopping one step short.** The test migrates a fresh database to the migration before, writes rows the old way, migrates the rest of the way, and compares the result with what the code writes today (`SmsText`). It runs in its own database, so the shared test database is never migrated backwards.
- **Fail at startup, not at the first message.** With Kavenegar chosen and no line number, the options validator stops the app. The developer's own machine hit it at once, which is the point: a missing setting shows up the day it is missing, not the first night a message should have gone out.
- **Let the data choose, not a person.** The two birthday texts used to be two templates, and the Owner had to pick the one that matched the days set. Now `SmsText.ForBirthday` compares the birthday with today, so the text can never disagree with the date.
- **My notes:**

## 10.4 (continued) — Kavenegar's documentation and refunded messages (کدهای کاوه‌نگار و هزینهٔ برگشتی)

- **Check guesses against the source once it is reachable.** The codes had come from memory and from tests against a stub. Reading Kavenegar's own table found two things the stub could never show: `451` (a rate limit, which can pass) and the refund on `13` and `14`.
- **Retry only what can pass and cannot be paid twice.** `451` joins `409` as a retry because Kavenegar refused the request outright: nothing was sent, so a second try costs at most one message. A request that left with no answer is still `Unknown` and is never retried.
- **One enum value per meaning, not per screen.** "Cancelled" (13) used to be folded into "not delivered". It looked the same on screen, but it behaves differently: the cost comes back and it will never arrive. When two cases need different rules, they need different values.
- **A rule in the entity, with the database as a second guard.** `RecordDelivery` sets the cost to 0 for a refunded delivery and refuses to change it afterwards. The check `ck_notifications_refunded_has_no_cost` makes the same promise in Postgres, so a hand-written `UPDATE` cannot break it either.
- **A new check constraint must fit the rows already there.** The migration first sets the cost of any old blocked message to 0, then adds the check. The other order would fail on the server's data (CLAUDE.md: carry existing rows forward, never refuse them).
- **Defaults in Compose keep a release harmless.** `${SMS_PROVIDER:-Fake}` means a server whose `.env` has not been touched stays on the fake sender, so the code that can send for real ships before anyone decides to send. Turning it on is a configuration change, not a release.
- **My notes:**

## 11.1 — The audit screen (گزارش تغییرات)

- **Read-only access through the type.** `IAppDbContext.AuditLogs` is an `IQueryable<AuditLog>`, not a `DbSet`. Application can filter and page it but has no `Add` or `Remove` to call, so "only the interceptor writes the log" is now said by the compiler as well as by the trigger. `AppDbContext` implements it explicitly, with `AsNoTracking()`, so the rows come back untracked too.
- **Explicit interface implementation.** `IQueryable<AuditLog> IAppDbContext.AuditLogs => ...` gives the interface its own version of the property, while code inside Infrastructure still sees the full `DbSet`. One class, two views, each with the power its caller needs.
- **The same rule in two shapes.** `AuditMembers` answers "whose row is this?" once as a database filter (`OfMember`, subqueries that run in Postgres) and once for one page in memory (`ForPageAsync`). Both follow the same links, so the member filter finds exactly the rows that show the member's name.
- **A few queries per page, never one per row.** The member names and the user names are fetched for the whole page at once, grouped by kind of record. Twenty rows cost the same handful of queries as two.
- **jsonb does not keep key order.** Postgres stores a jsonb object's keys sorted its own way, so the order the interceptor wrote them in is gone. The page orders the fields itself, by the order of the labels file.
- **The log stores facts; the screen decides what they mean.** The API returns each value exactly as stored, and the frontend turns it into Toman, a Jalali date or a Persian kind. A wording or format change is a frontend change and never touches the log.
- **One file read by both sides.** The Persian labels live in `auditFields.json`. The page imports it, and a backend test reads it next to the EF Core model, so a new entity or field fails a test instead of showing up in English on the Owner's screen. On its first run it found three Identity tables nobody had thought of.
- **Tests that write the rows themselves.** The table refuses `UPDATE`, so a row cannot be moved to a chosen day after saving, as the SMS tests do. These tests `INSERT` the rows directly, on a day long past, so the rows written by the test's own login fall outside the filter.
- **A default that gives way.** The page opens on today, but choosing a member or one record drops that default, because their history is what the Owner asked for. The default is computed from the URL, never written into it, so the URL only holds what the Owner chose.
- **My notes:**

## 11.2 — Security review (بازبینی امنیتی)

- **Defence in depth: ask what stops the attack when one layer fails.** React already escapes everything it renders, so XSS should not happen. The Content-Security-Policy is there for the day it does: the browser refuses any script the panel did not serve, so an injected one cannot read the access token held in memory.
- **A CSP is only as strict as its weakest exception.** `script-src 'unsafe-inline'` would have made the policy decorative, because an injected `<script>` is exactly an inline script. Moving the theme snippet into `public/theme-init.js` removed the only reason to allow it. `style-src` keeps the exception, because a style cannot run code and Radix's dialog needs it.
- **A header set by the proxy is invisible until production.** The CSP lives in the Caddyfile, so development and the tests never send it. `ContentSecurityPolicyTests` reads the Caddyfile and `index.html` together, and the policy was proven in a real browser against the production images on `https://localhost`: the app works, and an injected inline script is refused (`script-src-elem`).
- **Allow nothing speculative.** `img-src 'self' data:` went in "just in case", the build turned out to have no `data:` images, so it came out. Every exception in a policy is something to defend later.
- **Rate-limit what a stranger can reach.** Refresh and logout check no password but are anonymous, so each request reaches the database for free. They got their own per-IP bucket (60 a minute, one policy, so they share it), separate from login's 10, so a busy desk's tabs never cost anyone a login.
- **Accepted risk is a decision, written down.** `Auth.LockedOut` reveals that a name exists. Hiding it costs either a pretend counter per typed name or misleading real users; the other layers (guessable names refused, device-split lockout, login limit) make it cheap to accept. It is now in BUSINESS_RULES.md §1 and `docs/security-review.md`, so the next reviewer does not rediscover it as a bug.
- **A checklist turns "it looks secure" into evidence.** `docs/security-review.md` walks the OWASP Top 10 (2025) and names the test or setting behind each claim, plus what is still open (alerting, 11.3).
- **Dev-only advisories still get fixed, but rank them right.** `source-map-js` never reaches the bundle (`npm audit --omit=dev` was already clean); `npm audit fix` only touched the lockfile.
- **My notes:**

## 11.3 — Performance and logging review (بازبینی کارایی و لاگ‌ها)

- **Measure with the data you will have, not the data you have.** Production holds a few hundred rows, so every query is fast there. A throwaway Postgres filled with three years of a busy gym (`docs/performance-volume.sql`, 850,000 rows) turned up four screens taking 18 to 23 seconds that nothing else would have shown until the gym was already living with them.
- **`auto_explain` shows the plan the app really gets.** Copying a query into `psql` and running `EXPLAIN` loses its real parameters and its real connection settings. `auto_explain` logs the plan of every statement the app sends, with `log_analyze` adding the actual rows and time of every step, so one pass over the screens shows where the time goes.
- **Read a plan from "Rows Removed by Filter" and "loops".** `Seq Scan on payments … loops=29404 … Rows Removed by Filter: 49734` says: read the whole table, 29,000 times, to keep a handful of rows each time. That is a missing index, here on `payments.cafe_order_id`. Postgres indexes primary keys and unique constraints but never foreign-key columns by itself.
- **N+1 is a count, so test the count.** "Does this list send one query per row?" is answered by counting commands with 1 row and with 25. `QueryCountTests` does that for 44 endpoints with an EF Core `DbCommandInterceptor`; keying the count by a request header leaves Hangfire's background queries out of it.
- **The planner's estimate can cost more than the query.** Postgres's JIT compiles a query to machine code when its *estimated* cost is high. The debt queries are estimated high and run fast, so 410 of their 470 ms went to compiling. JIT is for analytical queries that run for seconds; an app like this one turns it off (`-c jit=off` on the connection).
- **Split code where the users split.** The desk lives on the locker board; the Owner's pages are opened now and then. Only the board and the login come with the app now; the rest load when opened. The gain was smaller than the file sizes suggested (280 to 252 kB gzipped), because the board uses the shared forms too. Measuring the real first download, not the main file, kept the claim honest.
- **Lazy loading has a release-day failure.** New hashed files replace the old ones, and a tab opened in the morning asks for a file that is gone. Vite reports it as `vite:preloadError`; reloading once fetches the new version. Without that, the first click after a release would show an error page.
- **A test suite can depend on a timing nobody wrote down.** 29 page tests called `getBy…` right after rendering, because pages used to render at once. With lazy routes the page arrives a step later, and the failures moved from run to run with the machine's load: the sign of timing, not of logic. The tests were about what a page does, so `renderApp` resolves the lazy routes first and renders the same elements synchronously; the download itself is tested where it really happens, in the browser (`npm run e2e` reloads on `/members`).
- **An end-to-end test is worth most where the unit tests cannot reach.** The jsdom tests mock the API; the e2e test runs the real images behind Caddy, with the CSP, HTTPS cookies and the migration bundle a release uses. Its first run failed on the test's own mistake (a label that also matched the eye button), not on the app's.
- **Middleware order decides what a log line means.** The request log sat inside the exception handler, so it saw the raw exception of a request the browser had cancelled and wrote "500" at Error, though the client was answered 499. Outside the handler it records what the client actually got. Two false errors in four days is little, but an alert built on them would have rung for nothing.
- **Read the framework's defaults for your version.** Moving the request log would have hidden every real 500's stack trace: since .NET 10 the exception handler middleware stays silent about an exception an `IExceptionHandler` handled. The reference pack's own documentation said so; the existing comment, written for .NET 8, said the opposite. `SuppressDiagnosticsCallback = _ => false` turns it back on, with a test reading the app's real options.
- **Deciding what not to log is part of logging.** 79% of production's lines were the board refreshing itself. At Debug, the same 30 MB keeps two months instead of two weeks, and a refresh that fails is still logged.
- **A warning that is noise still gets fixed at its source.** `GroupBy(x => 1)…FirstOrDefault()` returns one group or none, so "first by which order?" has no answer that matters, but `SingleOrDefault` says what is meant and the warning goes away. Suppressing EF's warning would have hidden the next real one.
- **Read production read-only, and prove it.** The server was read over ssh with `logs`, `grep` and `SELECT`s in a session with `default_transaction_read_only=on`, so even a mistyped query could not write. Nothing was saved on the server, not even a temporary file.
- **My notes:**

## 11.4 — Opening hours, dropped (ساعت کاری، حذف شد)

- **A rule nobody breaks still costs something.** Refusing check-in at night guards against something the desk never does: nobody checks a member in while the gym is shut. Building it would have added a setting to keep right, a startup check, an error message, and a way around it for every night of development and every test run on the real clock. Asked what that way around should be, the developer dropped the rule instead.
- **Ask the cost question before building.** The open question in the roadmap ("how does night-time development stay unblocked?") was the one that showed the rule was not worth it. Writing down what a rule would cost the people who work with it is part of deciding it.
- **A dropped decision stays in the documents.** BUSINESS_RULES.md §7 *Opening hours* now says the system has none, why, and that a new rule would be written there first. Deleting the section would leave nothing to stop the next person who asks "why can anyone check in at 3 a.m.?" from building it again.
- **My notes:**

### Menu marks after the 1405/07/18 release
- **One field instead of two special cases.** The «جدید» mark had a fixed text and a date; three new marks needed other words, and one has no end date at all. A small `badge` object (`text`, optional `until`) covers all of them, and the render is one condition: no `until`, or today is not past it.
- **Measure the layout instead of guessing it.** «جدید آزمایشی» passed every test but broke «تنظیمات پیامک» onto two lines in a 224 px menu. jsdom has no layout, so only a real browser shows this; the fix was the developer's choice between a wider menu for every page and a shorter word.

## 6.5.37 — Cancelling a subscription gives the money back (لغو اشتراک با بازگشت پول)

- **Two steps that must both happen should be one step.** Cancel and refund were separate buttons, so the second one could be forgotten, and at the gym it was. Writing the refunds inside the cancel's transaction makes "cancelled but still paid" impossible instead of merely discouraged.
- **Copy the shape that already works.** The cafe's cancel and the charge's void already refunded per payment method. `SubscriptionRefunder` is the same twenty lines for a third kind of item, so all three behave alike and the next reader recognises it.
- **A lock protects a sum, not a row.** "Refund what was paid" reads a sum over many payment rows. Taking the member lock that every payment takes means a payment arriving at the same moment either lands first and is refunded too, or waits and finds the subscription cancelled. The row's `xmin` alone could not see a new payment row.
- **Removing a path can create a gap elsewhere.** With no refund endpoint, a payment onto an already cancelled subscription could never come back, so payment now refuses a cancelled subscription. When you delete a feature, ask what it was quietly covering.
- **Rewrite a test's setup, keep its numbers.** Several report tests used a partial refund just to have a refund in the figures. Splitting it into a second plan that is paid and cancelled kept every expected total, so the tests still check what they checked before.
- **My notes:**

## 12 — Portfolio polish: demo data, screenshots, ADRs, deployment guide (نمایش پروژه)

- **Swap a service in the composition root, for one command only.** `admin seed-demo` needs a clock it can move, a current user it can choose, and an SMS sender that can never send. `Program.cs` replaces exactly those three registrations before `builder.Build()`, and only when the arguments are `admin seed-demo`; every handler the seeder calls is the real one. The same trick the integration tests use with `ConfigureTestServices`, and the test for the seeder uses it too.
- **Injecting `TimeProvider` pays off a second time.** It was there so tests could fix the date. Because nothing reads the system clock directly, a `TimeProvider` subclass that the seeder sets day by day makes ninety days of visits, payments and audit rows, each stamped at its own moment, with no backdating code anywhere.
- **Generated data should go through the rules, not around them.** Inserting rows directly could date them freely, but the data would follow the rules only as well as the seeder copied them. Through the handlers, a plan's days, a queued plan moving up, a guest settling before leaving all happen by themselves, and a rule change that refuses something the seeder does breaks its test instead of producing a demo the app could never reach.
- **A guard you can state is a guard you can test.** "Never on real data" became two checks: the database must be empty, and on Production a setting only the screenshot run passes. `IsAllowedHere` is a plain function, so its four cases are a theory with no host at all.
- **Look at generated data before you trust it.** The first screenshots showed half the members in debt and a month at a loss: every number was legal, the picture was not believable. Paying most debts on the next visit and scaling the prices and expenses fixed it; only looking at the result showed it.
- **Seeded randomness keeps generated data reproducible.** `new Random(1405)` makes the same gym every time it runs on the same day, so a failure can be run again and a picture taken again.
- **An ADR written later says so.** 0005 to 0008 record decisions made weeks before. Each gives the date of the decision and the date it was written, and takes its reasons from where they were first written down; an alternative nobody recorded considering was left out rather than invented.
- **A release checklist is written from the releases.** docs/DEPLOYMENT.md lists the steps the roadmap's release records show were actually taken, in their order, so the document describes practice instead of intention.
- **My notes:**

## 13.2a — One visual language: foundation and frame (یکدست‌سازی ظاهر: پایه و قاب)

- **Design tokens make a redesign one file.** Every colour on screen is a CSS variable in `index.css` with a light and a dark value, so a deeper brand blue, a tinted page background and softer greys changed every screen at once without touching a component, and the dark theme followed for free.
- **Page background apart from card background.** A white card on a white page needs a heavy border to be seen; a slightly tinted page lets a white card stand out with a faint border and a soft shadow. That one change is most of the "modern" look.
- **Shared components are where consistency lives.** Eighteen tables, about thirty loading lines and a dozen empty lists were each written by hand, slightly differently. `Table`, `LoadingState`, `EmptyState` and `PageHeader` make the next page consistent by default instead of by care.
- **A uniform codebase can be changed by script, then checked by the compiler and the tests.** The hand-written tables all used the same classes, so a small transform rewrote them; `tsc`, ESLint and 1018 tests then confirmed nothing else moved. Odd cases (grouped rows that draw a border only under the last line) were found by reading what the script left behind.
- **Tests that look for roles and text survive a restyle.** The tests ask for "the heading named اعضا" or "the link named ورود با کمد", not for a class name, so moving every title into `PageHeader` and every table into `Table` broke none of them.
- **A brand colour must not collide with a meaning.** Green already means free, paid and profit and red means held, debt and loss here, so a green brand would make every primary button look like a status. The brand took the one hue no status uses.
- **Decoration is hidden from screen readers; meaning never rests on colour alone.** The logo has an empty `alt`, the spinner and the alert icons are `aria-hidden`, and the words beside them carry the meaning.
- **Motion respects the user.** The dialog's fade and the spinner run only under `motion-safe:`, so someone who asked their system for less motion gets neither.
- **My notes:**

## 13.2b — The coloured dashboard (داشبورد رنگی)

- **Restoring from a tag is two different jobs.** Files nobody touched since the tag (the banner, the tones, the charts) come back whole with `git checkout <tag> -- <path>`. Files whose content changed since (the page gained «دریافتی متفرقه», the staff table moved to `Table`) are merged by hand: the look from the tag, the content from now. `git log <tag>..HEAD -- <folder>` tells which job each file is.
- **A colour carried in a custom property keeps the utilities few.** A card sets `--tone` once (`toneStyle`), and four utilities (`tone-soft`, `tone-ink`, `tone-solid`, `tone-bar`) read it. Adding the fourteenth hue, rose, was one token per theme and one word in a type, with no new class.
- **A shared token beats a copied value.** The tagged cards had their own Tailwind shadows; swapping them for 13.2a's `shadow-card` and `shadow-raised` makes them sit on the page like every other card, and a later change to the shadows reaches them too.
- **Check screenshots against the DOM.** The browser forced its own dark rendering, so a page whose computed background was light still showed dark. Reading `getComputedStyle` showed the screenshot was lying, not the CSS.
- **My notes:**
## 13.2c — Edit forms' save behaviour (رفتار ذخیره در فرم‌های ویرایش)

- **Extract a pattern once it has a second user.** The SMS page invented "nothing changed" and "outcome beside the button" alone; written there, it was one page's code. With eight more forms needing it, the parts that were really general (`SaveRow`, `StaleAlert`, `useUnchanged`) moved to shared files and the SMS page became their first user.
- **Compare what would be sent, not what is on screen.** Field values differ for the same meaning (`۷۵٬۰۰۰` and `75000`, a phone with or without spaces). Each form already had one place that turns values into a request; comparing two requests (`JSON.stringify`) makes "nothing changed" mean exactly "the server would get what it already has".
- **A hook keeps a value from the first render.** `useUnchanged` stores the opening request with `useState(() => ...)`, whose initialiser runs once, so later renders with edited values never move the baseline. A form rebuilt by its `key` (fresh data after a reload) gets a new baseline for free.
- **Events bubble, so one handler hears every field.** `onChange` on the `<form>` clears the message for any input, select or textarea inside, without touching each field.
- **One component, one priority.** `SaveRow` shows a single outcome, chosen in a fixed order (someone else saved, an error, nothing changed, saved). Writing the order once is what keeps eight forms from disagreeing about it.
- **An opt-in prop protects the other use of a shared form.** The expense, payable, product and member forms also add things, where the roadmap keeps the old messages; `editing` turns the new behaviour on only where it belongs, so no add-form test had to change.
- **A test helper names the place, not the markup.** `saveRowOf("ذخیره")` finds the row through the button's role and name (or «در حال ذخیره…» while saving), so tests say "beside the button" and survive layout changes.
- **My notes:**
## 13.2d — Font, figures and a last look (فونت، اعداد و نگاه آخر)

- **Audit the rendered page, not the source.** Grepping JSX for numbers finds hundreds of candidates, most already formatted somewhere upstream. A few lines of JavaScript in the running app (walk every text node and input value, flag `[0-9]`) visited every route and found the only two that reached the screen in English digits.
- **A form's default value is display too.** `String(threshold)` put `3` in a box the user reads; `toPersianDigits` shows `۳` and the schema's `normalizeDigits` turns it back before sending, the round trip the instalment boxes already made.
- **One rule for a page's own states.** A page that loads its record itself now shows `LoadingState` and a red `Alert` like every list does, so a failure looks like a failure. `PageMessage` stays only where there is no page yet: the router's fallback and the sign-in and role guards.
- **Screenshots from a clean browser.** The developer's Chrome forced its own dark rendering on light pages, so the light theme was checked in the screenshot run's own browser, which has no such setting.
- **My notes:**
## 13.2e — Colour on every page (رنگ در همهٔ صفحه‌ها)

- **One source of truth for "where am I".** The menu's list of groups and items moved out of `AppShell` into `navigation.ts`, and the page's colour and icon are looked up from it (`sectionFor`). Because nothing else says which group a page is in, the menu and the page cannot disagree, and a new page gets its colour by being added to the menu.
- **Longest prefix, whole segments.** `/members/:id/edit` belongs to «اعضا» because `/members` is its longest matching prefix; matching on `item.to + "/"` stops `/sms` from claiming `/sms-settings`, and `/` is special-cased so it does not hold every page. Small rules like these are exactly what unit tests are for.
- **CSS custom properties inherit; React context passes what CSS cannot.** `--tone` set once on `<main>` reaches every card and icon on the page with no prop. The icon is a component, not a colour, so it travels through `PageSectionContext` instead; in React 19 the context itself is the provider (`<PageSectionContext value={…}>`).
- **A default with an opt-out.** Every `Card` draws the strip (`accent` defaults to true), because "every card" was the decision; the two dashboard cards that bring their own colour opt out. The opposite default would have meant touching twenty-odd pages and forgetting one.
- **Pick the CSS technique by what it must not break.** The dashboard's strip is a positioned child inside `overflow: hidden`; on working pages that would clip dropdowns that open inside a card. A background gradient sized to 4px follows the rounded corners for free and clips nothing.
- **An invalid `var()` is a feature.** With no `--tone` (a page outside the menu, «حساب و سیستم», the sign-in page) the gradient is invalid at computed time, so the browser drops it and the card looks as before; `var(--tone, var(--border))` gives the top border a fallback. No JavaScript decides whether to draw.
- **Colour that means something is reserved.** Green, red and amber already mean paid, owed and attention, so no page may use them as decoration; a test checks the menu's tones. The active menu item stays in the brand blue so "you are here" is one colour everywhere.
- **My notes:**

## 13.2f — Level 2 and a modern side menu (سطح ۲ و منوی کناری تازه)

- **A fallback in the utility, not a condition in every component.** `var(--tone, var(--muted-foreground))` inside `tone-soft` and `tone-ink` means `EmptyState` and `StatTile` just use the utilities: coloured on a coloured page, grey in a dialog or «حساب و سیستم», with no prop and no `if`.
- **A gradient border without an extra element.** A transparent 1px border, the panel's colour painted on the `padding-box` and a gradient on the `border-box`: only the border's pixel shows the gradient, and it follows the rounded corners.
- **Light per theme belongs in a token.** The day shadow and the night glow are one `--sidebar-glow` with a value in `:root` and one in `.dark`; the utility never asks which theme is on.
- **Keep accessible names when the look changes.** The payables totals kept their `aria-label`s and the history totals their `section`/`dt`/`dd`, so the tests that read the amounts passed untouched; only one test changed, the one that checked a class (`border-e`) the new design no longer has. That is why tests should not look for class names.
- **Measure a layout promise, do not eyeball it.** "The menu fits a 900px window" was checked in the browser by reading where the last group ends; the first version needed 875px, so the padding was trimmed back to about 860px, what the old frame needed.
- **My notes:**

## 13.2g — The sign-in page and the last loose ends (صفحهٔ ورود و آخرین ناهماهنگی‌ها)

- **The first screen is part of the design too.** The sign-in page sits outside the frame, so none of the frame's work reached it; it now borrows the frame's pieces (the logo in the blue-to-violet square, `shadow-raised`) instead of inventing its own look.
- **Absolutely positioned children are not flex items.** The card's coloured top edge is an `absolute` `<span>`, so the card's `gap-6` does not push it around; `overflow-hidden` is safe here because the sign-in card has no dropdown to clip (on working pages the strip is a background for exactly that reason, 13.2e).
- **One component, one job.** `PageMessage` used to say both "loading" and "not allowed" in the same grey line; now `PageLoading` reuses `LoadingState` and `PageMessage` takes an icon, so each state looks like what it is.
- **Map the failure once, where every screen reads it.** A 502, 503 or 504 means the proxy answered for an API that is not up (a restart during a release). Putting that in `errorMessage` changed the message on every form and page at once, the sign-in page included, with no component touched. A known error code still wins over the status, so a real API error is never hidden.
- **A heading is structure, not size.** The member's name was a big `CardTitle` (a `div`); as `PageHeader`'s title it is the page's `h2`, like every other page, so a screen reader's list of headings and the tests find it the same way.
- **A shared component only helps where it is used all the way down.** 13.2a put the plans table on the shared `Table`, but its rows were drawn by another file with bare `<td>`s, so they never got the cells' padding and three columns ran together. A grep for `<td` outside `components/ui` found it was the only one; a look in the browser is what showed it.
- **My notes:**

## 13.2h — Page by page, from the developer's notes (صفحه به صفحه، از روی یادداشت‌ها)

- **Design from a picture, not from words.** Seven sessions of "add colour here" each made sense alone and still did not read as one design. Notes written on a screenshot of the real page left nothing to guess: each note became one small change, shown back as a new screenshot.
- **Darken a colour without changing it.** Mixing a tone with black (`color-mix`) also took its chroma and turned it grey; mixing with a deep blue moved its hue. CSS relative colour syntax, `oklch(from var(--tone) calc(l * 0.8) c h)`, scales only the lightness, so the banner stays the exact colour of the menu group's dot. The factor is a token per theme, because the dark palette's tones are lighter.
- **A custom utility works with variants too.** `hero-tone` is a Tailwind `@utility`, so `before:hero-tone` draws the same gradient on a pseudo-element; the desk panel's top line and the banner can never drift apart.
- **Decoration that takes no room.** The menu's group lines are `absolute` SVGs inside the title's own line, so they add no height and the whole menu still fits a 900px window; `preserveAspectRatio="none"` with `vector-effect: non-scaling-stroke` lets the path stretch to any width without fattening the stroke.
- **A frame change is an every-page change.** The header's height and the room above the page live in `AppShell`, so making them smaller for the locker page changed every page at once, which is what the developer wanted here.
- **One look, one utility.** The locker door's edge (a faint frame, a thick start edge) became `tone-edge`, setting both `border-color` and `border-inline-start-color`; the menu item, the banner, the desk panel, the search and the buttons all use it, so changing the colour or the strength is one edit, and they cannot drift apart.
- **Utility order decides who wins, not class order.** Tailwind sorts its rules in the stylesheet by property, not by the order classes are written. The input's own `border-input` came after `tone-edge` in the built CSS, so it won; `tone-edge!` (important) fixes that one field. It was checked by building once and reading the CSS, not by guessing.
- **Recolour a one-colour image with a mask.** The logo is white lines on transparency, invisible on a light card. Used as `mask-image` on a `<span>` with `bg-current`, it takes whatever text colour the span has; Chrome 109 on the backup tablet needs the `-webkit-` name too.
- **Remove a feature, do not hide it.** The menu marks were taken out with their type, their data and their dates, and the three tests about them became one that checks no item carries a mark; the SMS page still says «حالت آزمایشی» on its own, so nothing the desk needs was lost.
- **An option on the shared component, not a copy per page.** `Card edge` gives a page the frameless look with one word, so the next pages in 13.2h opt in the same way.
- **`sr-only` does not shrink a table.** A `<table>` ignores `height: 1px` and `overflow: hidden`, so the chart's hidden table still took 685px below the layout. The page grew past the frame, and the sticky menu, which sticks only within its container, was pushed up at the bottom. Found by measuring every element's bottom against the frame's in the browser; fixed by putting the table inside a `<div className="sr-only">`, which does collapse.
- **My notes:**

## 13.2i — Pages in the panel's look (صفحه‌ها به زبان پنل)

- **Name the pattern once it repeats.** The same edge classes were written by hand on the board's buttons, the history's tags and the members' debt; `lib/edges.ts` (`filterEdge`, `stateEdge`, `choiceClass`) now holds them, and the earlier pages were moved onto it with no visible change. Three copies is the point where a shared name pays.
- **A pseudo-element draws decoration on a table cell.** A `<tr>` cannot take a rounded border, so the row's curved edge is a `::before` on the first cell: an `absolute` box with only a start border and start-side radii. `rowSpan` on that cell lets one edge cover a payment and all its items.
- **`absolute` places against the nearest positioned ancestor.** The floating calendar needed a `relative` parent; without one it is placed against the whole page. The same rule caused the second scrollbar: once the page column scrolled instead of the window, the chart's hidden text, with no positioned ancestor, still made the window taller. `relative` on the scrolling column keeps everything inside it.
- **Where the scrollbar goes is the browser's choice.** Chrome puts the window's scrollbar on the right even on a right-to-left page, but a scrolling box inside a right-to-left page gets it on the left. Making the page column the scroller moved it away from the menu without any scrollbar styling.
- **Style a native control progressively.** `appearance: base-select` (Chrome 135+) lets CSS style a `<select>`'s open list through `::picker(select)`; inside `@supports`, an older browser such as the backup tablet's Chrome 109 just keeps its own list, so nothing breaks and no dropdown package is needed. The rules live outside any layer because Tailwind's utilities layer would otherwise win.
- **Check both themes.** The edge colour mixes the tone with the text colour: light text in the dark theme makes it a soft pastel, near-black text in the light theme makes it almost black. A colour formula that reads well in one theme is not proof for the other.
- **A shared component carries a look everywhere it is used.** The till's product buttons and the orders table are also drawn in the locker box and on the member profile, so edging them changed those screens too, in their own page's tone, with no extra code. Before changing a component, a grep for who imports it says what else will change.
- **Mixing in oklch can move the hue.** `color-mix(in oklch, …)` blends hue as an angle too, so mixing orange with the near-white text colour of the dark theme pulled it towards pink (hue 50 to about 11). Matching the menu line to the page meant drawing both with the same mix (`tone-ink`), not trusting that two oranges would look the same.
- **`oklab` mixes without turning.** In `oklab` a colour is a lightness and two axes, not an angle, so a mix with a grey only fades the colour towards it; the hue stays where it was. Changing one word in the stylesheet brought the cafe's edges back from pink to orange on every page.
- **Tests that find things by role survive a redesign.** «فقط پرداخت‌نشده — مهمان» went from a checkbox to a pressed button; the test changed from "the field labelled …" to "the button named …", and nothing else, because it asked what the control is, not how it is drawn.
- **A design rule kept in one file travels.** «مالی»'s pages took the reception's look mostly by importing `filterEdge`, `stateEdge`, `choiceClass`, `toneButton` and `toneAction` from `lib/edges.ts`; there was little to decide page by page, only which state each tag is.
- **Deleting a design is safe when it is kept somewhere findable.** The dashboard's violet banner and its `--hero-*` colours were removed from the code, not left unused, because the tag `dashboard-colour-v1` and `docs/design/dashboard-colour.md` already say how to bring them back. Dead code would only mislead the next reader.
- **My notes:**

## 13.2j — The light theme and the member profile (تم روشن و پروفایل عضو)

- **One variable per theme instead of two formulas.** The edge colour is still one `color-mix`, but how much of the tone it keeps is a token, `--tone-edge-share`: 100% on white, less on the dark page. The light theme changed and the dark one stayed the same to the pixel, which was checked by comparing screenshots before and after.
- **Measure contrast, do not trust the eye.** Green and amber text on white looked "fine" but measured about 3.5:1 and 2.8:1, under the 4.5:1 text needs. A separate `-ink` colour for text, mixed towards the ink, fixed the words without darkening the edges and bars that use the same state colour.
- **A shared component carries a look into places with no page tone.** `toneButton` takes its colour from `--tone`, which the frame sets on the page. A dialog is rendered outside the page (a portal), so there the button would fall back to grey; the sell-plan and settle forms, also opened in the locker box, kept their own button for that reason.
- **A two-column grid that falls back to one.** `grid lg:grid-cols-2` puts the details and the debt beside the subscription on a wide screen, and on a narrow one the same markup stacks them; in a right-to-left page the first child lands on the right without saying so.
- **Narrower columns need `whitespace-nowrap` on amounts.** Once the debt card was half the page wide, «۹۰,۰۰۰ تومان» broke between the number and the word; an amount is one thing to read, so it stays on one line and the label beside it wraps instead.
- **My notes:**

## 13.1a — The frame and the desk on a phone (قاب و میز پذیرش روی گوشی)

- **Desktop-first classes, phone-only changes.** The app was built for a wide screen, so the phone's look is added with `max-lg:` (below 1024px) instead of rewriting every class mobile-first. Everything from `lg` up is then untouched by construction, which is what the developer asked for; it was also checked by measuring the same elements at 1920px before and after (`git stash`, measure, `git stash pop`).
- **CSS for size, a hook for place.** Hiding, shrinking and wrapping are `max-lg:` classes. Putting the desk panel *after* the map is a different place in the document, which CSS can only fake (`order`, `display: contents`); `useIsPhone()` (a `useSyncExternalStore` over `matchMedia`) renders it in the right place once, so there is never a second copy for screen readers or tests to find.
- **Not rendering beats hiding.** The hourly chart is not drawn on a phone rather than `hidden`, so its data is never fetched either; the test checks that no request was made.
- **A drawer is a dialog.** Radix's dialog already moves focus in, traps it, closes on Escape and on a tap outside, and gives focus back; a drawer is that dialog placed at the side with a slide-in animation. No new package.
- **`100vh` is not the visible height on a phone.** Mobile browsers measure it with the address bar hidden, so the bottom of a full-height layout sits under the bar; `100dvh` follows the bar.
- **`display: contents` lets a box's children join the row around it.** On a phone the banner's figures box dissolves, so its search can stand beside the title and its counts take the next row, while on the computer the same markup is one box.
- **Container queries need the container outside.** `cqw` and `@max-[…]` look at the nearest *ancestor* container, so the map got an outer `@container` box and the door size is switched on the box inside it. Variants stack: `max-lg:@max-[50.5rem]:` is "on a phone, and the map narrower than its widest wall".
- **A test can pretend to be a phone.** jsdom applies no CSS and has no `matchMedia`; the setup gives it one that never matches (the computer), and `pretendPhone()` makes it match for one test. Only what the code decides is testable there; what CSS decides is checked in the end-to-end run at 390×844.
- **My notes:**

## 13.1b — Tables become cards on a phone (جدول‌ها روی گوشی کارت می‌شوند)

- **One rule in the shared component instead of a phone copy of every list.** All eighteen tables already used `components/ui/table.tsx`, so the cards are `max-lg:` classes there: the table and its rows become blocks, the headings hide, each row is a framed card. Writing a card component per table would have meant a second rendering of the same data to keep in step forever; a table that one day needs a different shape on a phone can still get its own.
- **A heading has to travel with its cell.** Once the heading row is hidden, a bare «۲۵» means nothing, so `TableCell` takes a `label` that is drawn before the value by CSS (`content: attr(data-label)`). Because it is generated content, not text in the page, the computer never shows it and tests that look for «کمد» still find exactly one.
- **Rows that belong together say so.** A payment's lines, a cafe order's items and an open edit panel are separate `<tr>`s, which would have become separate cards. `joins` (`below`, `above`, `both`) removes the frame and the gap between them on a phone only, so one handover stays one card.
- **`:empty` cleans up for free.** A cell that renders nothing (no debt, no badge) would leave a label with no value; `max-lg:empty:hidden` drops it from the card without any code deciding it.
- **Specificity decides between a variant and a descendant selector.** The body's `[&_tr:last-child]:border-0` is `.x tr:last-child`, stronger than a row's own `max-lg:border`, so the last card lost its frame. Narrowing that rule to `lg:` keeps the computer the same and lets the phone draw the frame.
- **A grid track needs a minimum.** A grid with no set columns gives its one column `auto`, which grows to the widest child; a chart then widened the whole dashboard on a phone. `grid-cols-1` is `minmax(0, 1fr)`, which holds the column to the screen.
- **Test the rule, not the look.** jsdom draws no CSS, so the unit test checks the promise instead: every class a label or a join adds starts with `max-lg:`. How the cards look is checked at 390×844 in the end-to-end run and by eye.
- **Measure the scrolling box, not the window.** The frame scrolls inside its own `h-dvh` column, so `document.documentElement.scrollWidth` stays 390 even when the page is wider; the end-to-end check now measures `main`'s parent as well.
- **A file served empty.** Vite read a source file in the instant a script was rewriting it and cached an empty module, so the page threw "not defined" for a constant that was in the file. Touching the file made Vite read it again.
- **My notes:**

## 13.1c — Forms and dialogs on a phone (فرم‌ها و پنجره‌ها روی گوشی)

- **One switch on the shared dialog, not a phone copy of each box.** `DialogContent` takes `fullScreenOnPhone`, which adds only `max-lg:` classes: the box fills the screen and becomes a flex column. Ten dialogs changed by passing one prop; the computer's card is untouched by construction. Which boxes get it is a product decision (forms yes, short confirmations no), so it is a prop and not the default.
- **`sticky` keeps the buttons in reach without moving them in the DOM.** A row with `position: sticky; bottom: 0` stays at the bottom of the scrolling box while its parent is still on screen, then settles in its own place. That is why it works for a direct child of the dialog or the last row of a form, but not for a row buried in a short block. `margin-top: auto` in the flex column pushes it to the bottom when the form is short.
- **A variant can depend on an ancestor: `in-*`.** The button row's classes are `max-lg:in-data-phone-full:…`, "on a phone, and inside something marked `data-phone-full`". So `SaveRow`, also used on pages, carries them everywhere and they only do something inside a full-screen dialog. A data attribute set by the component is the switch, and no React context is needed.
- **`transform` (even a zero one) changes what `fixed` means.** An element with `position: fixed` is placed against the screen, unless an ancestor has a transform, translate or scale; then that ancestor is its frame and it scrolls with it. The full-screen dialog sets `translate: none`, so its ✕ can be `fixed` in the corner while the form scrolls.
- **`!` to win a fight between two variants.** `sm:max-w-3xl` (from 640px) and `max-lg:max-w-none` (below 1024px) both match at 800px, and the one later in the stylesheet wins. `max-lg:max-w-none!` makes the phone's rule `!important`, which the order cannot beat.
- **A file of components should export only components.** React's fast refresh can only hot-swap a module that exports components; the lint rule `react-refresh/only-export-components` caught a class-name constant in `dialog.tsx`, so it moved to `dialogActions.ts`.
- **An effect that runs once reads the media query once.** "Scroll the form into view as it opens" needs the screen size at that moment only, so it calls `isPhoneNow()` instead of the `useIsPhone()` hook. A hook value would have to be listed in the effect's dependencies, and the effect would run again when the phone turns.
- **jsdom lacks what a test needs, so the test supplies it.** jsdom has no `scrollIntoView`; the test puts a `vi.fn()` on `Element.prototype`, then checks `mock.contexts` (the `this` of each call) to see *which* element was scrolled.
- **Compare boxes aligned, not by position.** Adding one wrapper element renumbers every element after it, so a positional diff of 1920px measurements showed a hundred "changes". A longest-common-subsequence diff shows the one added element and proves everything else kept its box.
- **My notes:**

## 13.1 follow-up — Three small things on the computer (سه ناهماهنگی کوچک روی کامپیوتر)

- **Build a format from its parts when the separator matters.** `Intl.DateTimeFormat` decides the punctuation between the date and the time itself, and for `fa-IR` ICU writes a Latin comma. `formatToParts` returns the year, month, day, hour and minute as separate pieces, so the app joins them with «،» and no browser or Node version can change it.
- **Same name, same job.** Two buttons called «بستن» in one box, one closing the box and one closing only a receipt inside it, leave the desk guessing; a screen reader announces them identically too. Renaming the smaller one is cheaper and clearer than explaining it.
- **Wrap `register` instead of controlling the field.** `withPersianDigits` keeps the box uncontrolled (React Hook Form still reads it through its ref) and only rewrites `event.target.value` before passing the event on. A `Controller` with its own state would have worked too, at the cost of a re-render per key and more code in five forms.
- **Setting `value` moves the caret.** Assigning to an input's `value` puts the caret at the end, so a digit typed in the middle would make it jump. A Persian digit is one character like an English one, so the old `selectionStart`/`selectionEnd` are still right and `setSelectionRange` puts them back.
- **My notes:**

## UX review fixes — Twelve things found by using the app (ایرادهای بررسی UI و UX)

- **A review by doing, not by looking.** Timing one check-in step by step found what screenshots could not: the box asked to confirm before saying the plan was used up, and the buttons of three steps sat under one spot of the mouse. Measuring (contrast ratios, font sizes, clicks) turns "looks fine" into numbers to fix.
- **`event.detail` counts the clicks.** A click event carries how many clicks in a row it is (1, 2, 3); Enter and Space give 0. Dropping clicks above 1 stops a double click from carrying into the next step without slowing a deliberate click, and without disabling buttons, which would have broken every test that clicks right away.
- **`select` in TanStack Query.** One fetch can serve several views: `useMemberSubscription` fetches the member's plans once and `select` picks one by id. A query that is turned off (`enabled: false`) stays `pending`, so "is it loading?" is `isLoading`, not `isPending`.
- **Contrast is a ratio you can compute.** WCAG asks 4.5:1 for normal text. Mixing a light colour towards the text colour (`color-mix` in oklab) keeps its hue while making it readable on white; the dark theme needs no mix.
- **One number, one meaning.** «۴ از ۱۲» meant used on one screen and remaining on another. Changing the shared `SessionsBar` fixed most screens at once, which is why it was shared.
- **Follow-up: one formatter for one wording.** Going back to *used* («۴ از ۱۲») touched three screens, each with its own template string. `formatSessionsUsed` in `lib/format.ts` now owns the wording, so the next change happens in one place. The orange stays tied to what is *left* (§7's threshold), not to the number shown.

## 13.3 — The public site, first page (صفحه‌ی اول سایت)

- **Ask a second designer, then check its facts.** The prompt to another AI gave three directions and a pick, and also invented services, square metres and a font setting that does not exist (`ss01` does not make Vazirmatn's digits Persian). Ideas can come from anywhere; facts on a public page come only from the gym.
- **One grade makes any photo belong.** Every picture is greyed, darkened and washed with bronze in CSS (`.photo`). The placeholders and the gym's own phone photos later will look like one set, and replacing a photo is replacing a file, not redesigning a section.
- **A number is left-to-right even inside Persian.** Splitting «۳۶۵» into one box per digit made the browser lay the boxes out right to left as «۵۶۳». `direction: ltr; unicode-bidi: isolate` on the row of digits fixes it. Only a real browser showed it; reading the code did not.
- **Use the platform's own element before writing one.** The services list is `<details>`/`<summary>`: it opens and closes, works with the keyboard and screen readers and without JavaScript. CSS animates it where the browser can (`::details-content`, `interpolate-size`), and elsewhere it simply opens.
- **Effects add, never hold up.** The page is complete without site.js; the script only adds the torchlight, the reels and "open now". Reduced motion turns every animation off, and the torchlight only runs while the name is on screen and the tab is visible.
- **A Content-Security-Policy follows the page.** The placeholder had no script, so its policy said `script-src 'none'`. The new page has one script file, so it is `'self'`, still without `'unsafe-inline'`: the script is a file, never inline.
- **My notes:**

### 13.3, second pass — the slider and the smoke
- **Depth is layers moving at different speeds.** The effect the developer liked on another site is a photo between a back and a front layer of smoke, each shifted by the pointer by a different amount. The same `--px`/`--py` (-1 to 1) drive every layer in CSS; only the multiplier changes.
- **Draw it instead of downloading it.** The smoke is a canvas: three puff images made once from many small gradients, then a few dozen of them drifting, turning and fading. No picture to license, a few kilobytes of code, and the colour is one number to change (it is bronze to match the page).
- **Animate only what is seen.** The light, the smoke and the slider run only while the hero is on screen and the tab is visible (`whileVisible`). A loop that keeps running below the fold costs battery on every phone for nothing.
- **The site someone liked can be the site we are not building.** The reference was WordPress with a slider plugin and twenty-six scripts. Looking at how it was made (its layers and class names) showed the idea worth keeping, and that it needs one small file, not a plugin.
- **A schematic says so.** The plan's outline and floors come from the gym; the zones' places do not. The page says «نقشه شماتیک است» rather than presenting a guess as a drawing.
- **My notes:**

### 13.3, third pass — the walk through the hall
- **Ask for a drawing, not a description.** A plan described in words would have been a guess; a quick drawing in Paint, photographed or pasted, gave the real rooms, walls and doors in one go.
- **A sticky stage turns scroll into a timeline.** A tall box with a `position: sticky` screen inside it: while the page scrolls through the box, the screen stays put and the scroll distance becomes progress from 0 to 1. Everything (line, walker, photo, name) is computed from that one number, so scrolling back plays it backwards for free.
- **Draw a line by hiding it.** `stroke-dasharray` equal to the path's length and `stroke-dashoffset` from that length down to 0 draws the line as it goes; `getPointAtLength` puts the walker at its tip.
- **Pauses make it readable.** Between two stops the walker only moves in the middle half of the scroll (`smoothstep` on 0.25–0.75), so each room rests on screen for a while instead of sliding past.
- **The user decides what "cool" costs.** The zoom onto each room looked good but lost the whole plan; someone at the CrossFit corner could no longer see the massage room. The camera went, the whole plan stays.
- **A click means "the nearest".** A big room with several stops takes the click's position, turns it into plan units (`getScreenCTM().inverse()`) and goes to the closest spot, so clicking where you look does what you expect.
- **Placeholder photos carry no one's name.** One photo showed another gym's sign; it was replaced, because on this gym's page it would read as theirs.
- **My notes:**

### 13.3, phone fixes — the photos, the plan, the cards and the menu
- **A tall crop of a wide photo is still a strip.** Most originals are 3:2, so cutting them for a 9:19.5 phone screen keeps about a third of the width wherever the cut is. What a tall cut adds is choosing *which* third: the subject instead of the middle. A wide photo framed whole was the other way; the developer kept the full-screen stage.
- **`<picture>` picks the file, CSS still draws it.** A `<source media="(max-width: 899px)">` gives the phone its own file; the `<img>` inside keeps every style, and `picture { display: contents }` keeps it out of the layout.
- **Ask the image server for the crop.** Unsplash's images go through imgix, which crops on request (`w`, `h`, `fit=crop`, `crop=entropy` or a focal point `fp-x`), so no image tool was needed; `fm=json` tells an original's size first.
- **A backdrop-filter traps `position: fixed`.** A fixed box inside an element with a filter or backdrop-filter is placed relative to that element, not the screen; on a phone the top bar trades its blur for a darker glass, so the drawer and its shade are laid out on the screen.
- **A past decision is a hint for the next one.** The phone's plan was first a camera on half of it, the same kind of zoom the third pass had removed; the developer again wanted the whole plan. Bigger names on the whole plan did what the zoom was for.
- **Paint order decides who gets the tap.** The shade and the drawer had the same `z-index`, so the later one in the page (the shade) lay on top and swallowed the taps on the links. A browser test that taps, not only a screenshot, found it.
- **`background-clip: text` draws only inside the box.** The plus beside «پاسارگاد» stuck out of the 34rem box on a computer and was cut in half; `width: fit-content` lets the box grow with the word. The plus also has its own colour: the word's moving light leaves its far end dark.
- **Examples beat descriptions for photos.** The developer's five examples showed the feel wanted (dark, heavy, close) better than words; two of them turned out to be on Unsplash, and their photographer's other shots gave a set that sits together.
- **No Cache-Control is not "no cache".** A file without the header gets a guessed freshness (about a tenth of its age since Last-Modified), so a phone kept yesterday's slides for hours under the same names. `no-cache` means "ask first": a 304 when nothing changed, the new file when it did.
- **A new address reaches old copies.** `no-cache` only helps from now on; a copy already guessed fresh is used without asking. Putting the file's fingerprint in its address (`slide-1.webp?v=b45d33dca8`) makes a changed file a different URL, so every browser fetches it, and unchanged files keep their cache. Done at image build, it cannot be forgotten.
- **Measure "unchanged".** The computer's page was compared pixel by pixel with the last commit, with motion reduced and the smoke's randomness seeded. The clock still made a few pixels differ, so the old page was compared with itself too: the same rows, so they are noise.
- **My notes:**

## 10.7 — Daily report to the Owner (گزارش روزانه)

- **Reuse a handler instead of repeating its rule.** The report has to say what the dashboard says, so `DailyReportCandidate` calls `GetFinancialReportHandler` and `GetAttendanceReportHandler` for a range of one day. The trade-off: the financial report also works out the day before (a few rows wasted), but the rule of «دریافتی» lives in one place and the SMS can never drift from the dashboard. A second query would be lighter and could quietly disagree a year later.
- **A per-kind window instead of a global constant.** `SmsSettings.IsWithinSendingHours(kind, time)` and `LatestSendTimeFor(kind)` let one kind run until midnight while the others keep 22:00. The retry schedule takes the kind too, so the same rule holds for the run, the retries and the resend without three separate exceptions.
- **A fixed value can still fit a shape built for chosen ones.** The report has no number and no chosen time, yet `For(DailyReport)` returns `SmsKindSettings(enabled, null, 22:45)`, so the Hangfire schedule and the run need no special case. The settings page gets the time from the API, so the page never repeats it.
- **Rounding is a decision, not a detail.** «سه صفر را حذف کن» means rounding: `decimal.Round(x / 1000, MidpointRounding.AwayFromZero)`. Each figure rounded on its own may not add up to the rounded total; the rule says so instead of hiding it. It also turned three SMS parts into two.
- **A uniqueness key for an event that has no row of its own.** A subscription or a cheque gives a message its id; a day does not. `report_date` with a partial unique index (`WHERE kind = 'DailyReport'`) makes "one report per day" a database fact, and the event check constraint keeps the column empty for every other kind.
- **A trigger that sounds natural can be the wrong one.** "Send it after the last check-out" needs the system to know which check-out is the last, and it cannot: the gym empties in the afternoon, a forgotten check-out never empties it, and the auto-checkout is at midnight. A fixed time is less clever and always right.
- **A specific error code when two fields share a rule.** Both numbers follow the members' phone rules, so the normalizer answers with the same codes for either. The report's number is mapped to `Sms.DailyReportPhoneInvalid` in the handler, so the page can show it under the right box.
- **My notes:**

## 10.8 — Birthday: one text and a free visit (تولد و ورود رایگان)

- **A nullable value instead of a flag.** `Attendance.BirthdayYear` says two things at once: whether the visit was free (`IsBirthdayVisit`) and for which birthday. A plain bool could not be part of a unique index that means "one free visit per member and year"; the year can.
- **A partial unique index that forgets cancelled rows.** `WHERE birthday_year IS NOT NULL AND cancelled_at IS NULL` lets a cancelled birthday visit step aside, so the member's next visit that day is the free one, while two live free visits in one year are refused by the database even if the code had a bug.
- **Name the question, not the cases.** `CancelCheckInHandler` used to ask "is it cardio-only?" before giving a session back; with a third kind of visit that uses no session, the entity now answers `ConsumedSession` itself. The next kind added will change one property, not every caller.
- **Check without changing.** The free visit still needs a plan usable today, so the handler calls `subscription.EnsureActive(today)` instead of `ConsumeSession(today)`: the same refusals (expired, used up, not started) without the side effect.
- **Pure rule in Domain, other rows in the handler.** `BirthdayVisit.FreeYear` knows the calendar and the subscription and is unit tested with no database; "did they already have one this year?" reads other attendances, so the handler asks it, under the member lock, and the index backs it up.
- **A migration that changes data must still carry it forward.** The range went from 0–7 to 1–7, so the migration turns a saved 0 into 1 *before* adding the new check constraint; adding the constraint first would refuse the Owner's row and stop the release.
- **Tests on the real clock need dates that never collide.** The test members had a fixed birth date, so once a year their check-ins would have been free and every session count would fail. Their birth date is now half a year away from the day the tests run.
- **My notes:**

## 10.9 — Subscription receipt (رسید خرید اشتراک)

- **A background job per event instead of a daily run.** The receipt belongs to a payment, not to a day, so the payment hands the subscription to Hangfire (`Enqueue`, or `Schedule` for 10:00) and the desk is answered at once. Hangfire keeps the job in its own tables, so a receipt waiting for the morning outlives a restart. The trade-off: one more moving part than a daily run, but no "which payments since yesterday?" query and no flag on the subscription.
- **After the commit, never inside it.** The job must find the payment when it runs, and a payment rolled back must not leave a receipt behind. Hangfire writes to its own connection, so the call comes after `CommitAsync`; the rare loss (the app stops between the two) is accepted because these messages are information.
- **A side effect must not fail the main action.** The money is saved before the receipt is asked for; if the job runner refuses it, the error is logged and the payment still answers 201. Throwing there would tell the desk "failed" for money that was taken.
- **Decide twice: when asked and when run.** The payment checks the switch (so turning it on later reaches no one), and the job checks again (the switch, a cancel, a deactivated member), because it may run hours later.
- **Serialized jobs make "Pending" mean "left over".** `[DisableConcurrentExecution]` runs one receipt at a time, so a `Pending` row found by a job can only be from a job that stopped. Hangfire runs a stopped job again after a restart; it then marks the row `Unknown` instead of paying twice. That also makes a few automatic retries safe.
- **Extract the shared step, not the whole flow.** The daily run and the receipt both make one request and record its outcome the same way, so that became `SmsRequest.SendAsync`. The rounds of retries stayed in each: the run retries a list after everyone else, the receipt retries one message.
- **A test double for anything that runs later.** The test host has a real Hangfire server; a receipt enqueued by one test would run during another. `RecordingSubscriptionReceiptScheduler` only remembers what it was asked, and the tests run the handler themselves on a `FakeTimeProvider`.
- **Measure the text, do not estimate it.** The first wording came to 130 and 146 characters, three SMS parts for a queued plan; a test that checks the length found it, and the developer took two words out.
- **My notes:**

## 10.10 — Welcome (خوش‌آمد)

- **"First" needs an order, and a tie needs a tie-breaker.** A plan is the first when no live plan was sold *before* it, so a plan sold later never takes the title away. Two sales a millisecond apart could both be committed before either asks "am I first?"; ordering by `CreatedAt` and then by id makes exactly one of them first, whatever the timing.
- **Two unique indexes for two different promises.** The index on (subscription, kind) keeps one welcome per plan; a filtered index on the member (`WHERE kind = 'Welcome'`) keeps one per member, so a first plan cancelled after its welcome does not earn the next plan a second one. A partial unique index can promise something only for some rows of a shared table.
- **One place for a shared side effect.** Assign and renew both go through `SubscriptionSeller.SellMembershipAsync`, so the welcome is asked for there once; check-in sells inside its own transaction and asks after its own commit. Putting it in each endpoint would have meant three copies, and the next way of selling a plan would have forgotten it.
- **A second job of the same shape, kept separate.** The welcome copies the receipt's flow (scheduler interface, Hangfire job, handler) instead of a generic "message job". Each stays readable on its own and each has its own one-at-a-time lock; the shared part (`SmsRequest`) was already extracted in 10.9.
- **Reflection in a test, not a setter in the entity.** `CreatedAt` is stamped by the database interceptor and has no public setter; the domain test sets it by reflection, so the entity does not grow a method only tests would call.
- **My notes:**

## 10.11 — Debt reminder (یادآوری بدهی)

- **"Once per thing" when the thing has no id.** A debt is not a row: it is calculated (§5). The reminder names it by the member and the day of its oldest unpaid sale (`debt_since`), and a partial unique index on those two (`WHERE kind = 'DebtReminder'`) makes "one reminder per debt" a database fact, the way `report_date` names a day for the daily report.
- **The rule compares moments, the index compares days.** "Has this debt been reminded of?" is "was the latest reminder written after the oldest unpaid sale?", two `timestamptz` values; the index only has to refuse a second row for the same debt. Each does the part it is good at: the domain rule is unit tested without a database, the index stops a second run from paying twice.
- **Make the vague rule exact before writing it.** "Once until the debt is zero" sounds clear, but a member who always carries a little new debt would never be reminded again. Writing it as "until everything owed at the last reminder is paid" fixed that, and it was put to the developer with the plan instead of being decided quietly.
- **Reuse the report's query so the numbers never disagree.** `DebtReminderCandidate` reads each member's debt from `SaleRows`, the query behind «مطالبات» and «بدهی‌های قدیمی». A new sum written for the SMS could drift from what the desk and the reports show; reusing one query makes that impossible.
- **A setting the shared shape does not fit gets its own record.** The four kinds share `SmsKindSettings(Enabled, Threshold, SendTime)`. The debt reminder fits that shape plus a minimum amount, so the entity keeps `For(DebtReminder)` in the shared shape (the scheduler needs no special case) and the page gets its own `DebtReminderSettings` with the amount and field names (`daysAfter`, `minAmount`) that say what they are.
- **Money travels as text.** The minimum amount goes from `MoneyField` to the API as a string (`"200000.5"`), never a JavaScript number, so no amount is rounded on its way; the check `decimal.Round(x, 2) == x` refuses rather than rounds a third decimal.
- **Moving time in an integration test.** The sales are made through the API on today's clock, then `created_at` is moved back with SQL, and the reminder's own `created_at` too, so "a debt that began after the last reminder" can be tested without waiting 30 days.
- **My notes:**

## 10.12 — Absence SMS (پیامک غیبت)

- **One rule, two readers.** "How long has this member been away?" was written inline in the dashboard's «دیگر نمی‌آید». The SMS needs the same answer, so it moved into the Domain as `Absence.Since` and `DaysAway`, and both the board and the SMS call it. Two copies of a rule drift apart; one copy cannot disagree with itself.
- **Name the event by the day it began.** An absence has no row of its own, like a debt. It is named by the member and the day it counts from (`absent_since`: the last visit, or the plan's start), and a partial unique index on those two (`WHERE kind = 'Absence'`) makes "once per absence" a database fact. Coming again moves that day, so the next absence is a new name and earns its own SMS.
- **"Later than the last one" instead of "not the same one".** The rule sends only when today's absence began after the day the latest SMS counted from. A cancelled check-in can bring an old absence back; comparing "later" rather than "different" keeps it from being paid for a second time.
- **A new kind that fits the shared shape costs little.** The absence SMS is a switch, a number and a time, exactly `SmsKindSettings`, so the validator's `CheckKind`, the entity's `Check`, the scheduler's loop over the kinds and the page's `KindFieldset` all took it with one line each. The debt reminder needed its own record because it did not fit; this one did.
- **Pinned clock, rows written with the dates each case needs.** The integration tests write plans and visits straight into the tables with dates relative to a fixed day, and run the job on a `FakeTimeProvider` at 11:00 that day, or on a later day for "came again and stopped again". The real calendar never decides whether a test passes.
- **My notes:**

## 10.13 — Broadcast (پیامک گروهی)

- **Extract the shared part when the second caller arrives.** The daily runs already knew how to write a message `Pending`, send it, retry later and stop when the credit runs out. The broadcast needs exactly that, so the loop moved out of `SendDailySmsHandler` into `SmsBatchSender`, and both call it. Copying it would have given two retry policies that drift apart; extracting it before there was a second caller would have been guessing at its shape.
- **Measure the limit with the worst case.** Each recipient's message is «{name} عزیز، » + the Owner's text + «لغو11», so its length depends on the name. Checking the text with the longest first name among the chosen members (`SmsBroadcast.CheckLength`) guarantees nobody's message is longer than 3 parts, with one check instead of one per member.
- **One rule, counted the same on both sides.** `SmsParts` (70 characters in one part, 67 in each part of a longer one, counted in UTF-16 code units) exists in C# and in TypeScript with the same test cases, so the counter under the text box and the server's refusal never disagree.
- **"One at a time" as a partial unique index.** `ix_sms_broadcasts_one_sending` is unique on the rows `WHERE status = 'Sending'`, so two tabs pressing «ارسال» together cannot start two broadcasts: the database refuses the second one, whatever the code checked before.
- **A long job in the background, with a state the Owner can see.** The request only saves the broadcast and enqueues a Hangfire job, and answers at once; the job writes the messages. If it stops (credit, hours, a switch, an error) the row says `Stopped` with its reason, and «ادامه ارسال» enqueues it again. Because messages are unique per broadcast and member, continuing only reaches those who have none yet.
- **Counts are read, not stored.** How many were sent, failed or cost what is a query over the broadcast's messages (`BroadcastCounts`), not columns on `sms_broadcasts`, so the broadcast page can never disagree with «پیامک‌ها».
- **A long job checks its conditions as it goes, not only at the start.** The first version read the switches and the hours once, before the first message, so a broadcast started at 21:58 kept texting after 22:00 and the Owner's switch could not stop it. The batch now asks the caller "may I go on?" before each message (`mayGoOn`); the daily runs pass nothing and behave as before. The settings are read untracked each time, because a tracked entity would keep returning the value it was loaded with.
- **A lock needs a way out.** "One broadcast at a time" is a row in `Sending`; if the server dies between saving it and queueing its job, nothing would ever clear it and every later broadcast would be refused. Two small pieces close that: a hosted service (`BackgroundService`) that, at start, hands any broadcast still sending to its job again, and a Hangfire state filter (`IElectStateFilter`) that stops the broadcast when its job moves to Failed. Whenever you build a lock, ask "who releases it if the holder dies?"
- **An estimate that says it is one.** Kavenegar gives no price before sending, so the cost shown before confirming is the latest charged message's price per part times the parts, labelled «حدود». Showing a precise-looking number that is really a guess would mislead the Owner.
- **My notes:**

## 10.14 — The SMS credit in the header (اعتبار پیامک)

- **Ask the source when you cannot see every change.** Keeping a running figure (last credit minus each message's cost) looks cheaper than asking Kavenegar, but the account is charged on Kavenegar's own site and blocked messages are paid back later, so such a figure drifts. A free, read-only question to the one place that knows is simpler and always right.
- **One cache entry, several readers.** The header and the SMS pages use the same query key, so a resend that refreshes the credit on «پیامک‌ها» refreshes the header too, and two of them on screen make one request.
- **Remember the last good answer in the query itself.** `queryFn` reads the previous cache entry (`queryClient.getQueryData`) and carries `lastKnownToman` forward when Kavenegar returns nothing; when the request fails, TanStack Query keeps the previous data anyway. Both kinds of silence end up as "the old figure, in grey".
- **Polling with `refetchInterval`.** A query asks again on a timer while its component is on screen; tests skip the wait with fake timers and `advanceTimersByTimeAsync`.
- **My notes:**

## 10.15 — The SMS settings page: a card per kind with its message

- **One source for a text that two places show.** The page needs the exact SMS each kind sends. Copying the wording into the frontend would work on the day it is written and drift the first time `SmsText` changes. Instead the API builds a sample with the same `SmsText` methods the runs call (`GET /api/sms/samples`), so what the Owner sees and what the members get cannot disagree.
- **Sample data that is obviously sample data.** The preview uses a made-up member and figures and says so under the bubble («نام و عددها نمونه‌اند»). Showing a real member's message would raise "why him?" and leak data onto a settings page.
- **A button inside a form submits it unless told otherwise.** The broadcast card sits inside the settings `<form>`, so its «بررسی و ارسال» and «ادامه ارسال» buttons are `type="button"`; a plain `<button>` there would save the settings instead. A test checks the attribute, since nothing on the screen would show the mistake until a save happened by surprise.
- **Remove a list, keep what only the list did.** The list of sent broadcasts was dropped as a copy of «پیامک‌ها», but it was also the only place to continue a stopped broadcast. The card keeps just that: the latest broadcast, while it is sending or stopped. Before deleting a screen, ask what action lives only there.
- **Data the page already has goes down as a prop.** `BroadcastForm` used to ask for the SMS settings itself; on the settings page that was a second request for what the page had just loaded. It now takes `off` from the page, and a test that counts the requests caught the duplicate.
- **Name things for screen readers, not only for eyes.** Each card is a `fieldset` named by its title through `aria-labelledby`, and the preview a `figure` named by its caption. The tests find "the preview inside the خوش‌آمد card" by those names, which is also how a screen reader announces them.
- **My notes:**

## 10.16 — Send again what Kavenegar cancelled

- **Read the logs before guessing.** «نامعلوم» looked like a Kavenegar problem. The log line said `NameResolutionError`: the server could not turn `api.kavenegar.com` into an address. Asking Kavenegar from the developer's PC (it answered) and from the server (`curl` gave `000`) split "the provider is down" from "we cannot reach it" in two commands.
- **DNS is a dependency too.** The server asked only Google's resolvers, which sit outside Iran and sometimes do not answer from inside it. A second, nearby resolver (the data centre's own, then Shecan) beside the first removes that single point of failure. A drop-in file in `/etc/systemd/resolved.conf.d/` changes it without touching the system's own files, and deleting the file undoes it.
- **Docker containers ask the host's resolver.** With `ExtServers: [host(127.0.0.53)]` in the container's `/etc/resolv.conf`, Docker's embedded DNS forwards to systemd-resolved on the host, so fixing the host fixed the API.
- **A fix that looked done was not the whole problem.** DNS explained the credit, but the history showed many messages «ارسال شد» and then «کاوه‌نگار لغو کرد»: accepted, then cancelled by the provider. The logs counted them as sent, which they were. Look at what the user sees, not only at what the code counted.
- **Safe to repeat decides what may be automatic.** A cancelled message never reached the phone and its cost was given back, so sending it again cannot charge twice or arrive twice. A `Failed` or `Unknown` one might have done either, so it stays the Owner's choice. The rule for "retry by itself" follows from which outcomes are safe to repeat.
- **Bounded retries, spaced out.** At most five tries, at least 30 minutes apart, the same day only. Without a limit a provider that cancels everything would be asked forever; without spacing every try would land inside the same bad stretch.
- **Reuse the row, clear what belonged to the last try.** The unique indexes allow one message per event, so a resend cannot be a new row. It is the same row back to `Pending`, with the old provider id, cost, moment and delivery cleared; the database's own checks (a pending message has no delivery) would refuse anything else.
- **Two jobs that touch the same rows will meet.** The nightly delivery check and the 15-minute one both run at 23:30. With `xmin`, one of them gets `DbUpdateConcurrencyException`; catching it, clearing the change tracker and asking again next time is enough, because the provider still knows the answer.
- **Extract when the second caller arrives (again).** Recording a resend's outcome moved out of `ResendSmsHandler` into `SmsResendOutcome` the moment the automatic resend needed the same switch. One place decides what each answer from Kavenegar means.
- **My notes:**

## 10.17 — Three changes to the SMS settings

- **When one number becomes several, give it its own type.** «جلسات رو به اتمام» used to fit the shared `SmsKindSettings` (a switch, a number, a time). With three rows it does not, so it became `LowSessionsSettings`, with its own checks and `ThresholdFor(totalSessions)`. Stretching the shared record to fit one kind would have made every other kind carry fields it never uses.
- **A migration that changes meaning carries the old value forward.** The old single number became the first row's (`RenameColumn`, so EF keeps the data instead of dropping and adding), and an `UPDATE` copies it into the other two, capped at the new limit, before the new check constraints are added. A test migrates a database up to the migration before, puts the old values in, and checks what comes out.
- **`LEAST` ignores NULLs in Postgres.** `LEAST(NULL, 4)` is 4, not NULL, so the carry-forward `UPDATE` only touches a row whose number was filled (`WHERE … IS NOT NULL`).
- **A computed property is part of the JSON.** `HighestThreshold` as a property went out in the API response and into the generated TypeScript types; as a method it stays a domain helper. What the API sends should be decided, not a side effect of how the record is written.
- **Seed data is part of the model.** The plan sizes 8 and 15 went into `HasData`, so a fresh database and the migrated one start the same, and the test fixture that puts the seeded row back after each test had to learn them too.
- **One component, different limits, by props.** The time picker takes the hours to offer and the hour that has only :00; the kinds pass nothing and keep 8–22, the daily report passes 8–23 with every quarter. One place still decides how an hour and a minute make a time.
- **My notes:**

## 10.18 — New wording for three SMS kinds, and a test that failed on the 1st

- **A rule's threshold and a message's figure are different numbers.** The settings' *N* decides who gets the absence SMS; the text says how long *this* member has really been away (`Absence.DaysAway`). Writing *N* into the text would be wrong for everyone already away longer when the kind is turned on, and «بیشتر از N» wrong on the very day it is exactly *N*.
- **Count the parts before changing a text.** A Persian SMS is 70 characters in one part and 67 in each part of a longer one, and every part is paid for. The new absence and welcome texts went from one part to two, so the change doubled their cost; that was the developer's decision to make, not a detail of the code.
- **History keeps its text.** Tests that store an old wording as a sent message (resend, persistence, migrations) were left alone: a message already sent stays as it reached the phone. Only the tests of what the code writes today changed.
- **A test that reads the real clock can fail on one day a month.** On ۱۴۰۵/۰۸/۰۱ "this month" and "today" were the same day, and `presetOf` picked the first match, «امروز». The fix was a rule (the page's default wins a tie), with tests pinned to a 1st of the month and to 1 Farvardin, so the case is checked every day, not only on the day it happens.
- **Intermittent is not the same as random.** The void test failed only under the whole suite: its notice appears after a dialog closes and the visit is read again, which can take more than the default second on a busy machine. A longer wait for that one notice, as other slow notices already have, keeps it honest without hiding a real failure.
- **My notes:**

## 13 merge — The new look meets the SMS work (ظاهر جدید و کارهای پیامک)

- **Merge the long-lived branch in both directions, the busy side first.** `main` was merged into the branch, conflicts solved and tested there, and only then the branch into `main`, so `main` never holds a half-solved merge and the final merge into it is a plain fast step.
- **Pick a side per file, then replay the other side's intent.** Where one side rewrote a file (the SMS settings page in 10.15, the tables in 13.2a), taking that side whole and re-applying the other side's few changes by hand is safer than editing conflict markers line by line: `git diff <merge-base> <branch> -- file` shows exactly what to replay.
- **Binary files cannot merge; regenerate them.** The README screenshots conflicted on both sides; neither version was right after the merge, so the script that makes them (`npm run screenshots`) made new ones.
- **`git merge-tree --write-tree` previews a merge without touching the working tree.** It listed every conflicting file before anything was changed, which made the plan honest.
- **A header is a fixed budget on a phone.** Adding one box (the SMS credit) to a full row squeezed its neighbour (`min-w-0`) to an icon; measuring each child's width at 390px found it, and the new box gave up its words on a phone (`max-lg:sr-only`) instead of the alert losing its own.
- **`sr-only` keeps the words for a screen reader.** Hiding the amount visually with `max-lg:sr-only` rather than `max-lg:hidden` keeps the link's accessible name, so the tests that find it by «اعتبار پیامک» still pass and nothing is lost to someone listening.
- **A stale compiler server can report a rule `.editorconfig` turned off.** After the shell's path changed case (`d:` to `D:`), `dotnet build` raised CA1716 again; `dotnet build-server shutdown` cleared the server's cached settings and the build was clean.
- **My notes:**

## 14.5 — The panel out of search results (پنل بیرون از نتایج جستجو)

- **`robots.txt` controls crawling; `noindex` controls listing.** They answer different questions. A `Disallow: /` stops a crawler from fetching the page, so it never reads the page's `noindex`, and a panel linked from somewhere else can still appear in the results as a bare address. To keep a page out of the index, let it be crawled and say `noindex`.
- **`X-Robots-Tag` is `noindex` as a header.** It covers every response, scripts and images included, where a `<meta name="robots">` covers only the HTML page. The meta stays as a second copy that travels with the file if another proxy ever serves it.
- **An SPA fallback answers every path.** `try_files {path} /index.html` made `/robots.txt` return the app's HTML with a 200. Nothing broke, but a crawler read a page of HTML as its rules. A real file in `web/public` is copied to the build's root and wins over the fallback.
- **`canonical` tells a search engine which of several addresses is the page.** www and the .com redirect already, but the canonical link also covers the same page under a query string (a shared link with `?utm_source=…`) and copies of it served from elsewhere.
- **Config that only production reads still deserves a test.** Like the CSP tests of 11.2, `SearchIndexingTests` reads the repository's files, because nothing in development would show a `Disallow` slipping in until Google had acted on it.
- **My notes:**

## 15.0 — Members and trainers on the site: the decision (اعضا و مربیان در سایت)

- **A founding rule changes through a new ADR, not an edit.** "No member logins" was written into CLAUDE.md, §1 and ADR 0003; ADR 0010 records why it changed, so the old reasoning stays readable next to the new one.
- **Two authentication schemes are a wall, not a label.** A role check (`RequireRole("Owner")`) is one line someone can get wrong; a separate issuer, audience and signing key for site tokens means a member's token is not even read by the staff scheme, so a wrong policy fails closed.
- **A one-time code endpoint is public and costs money.** Every request may send a paid SMS, so the limits per phone and per IP run before the SMS provider is called, and the code is kept only as a hash, like a refresh token.
- **Files belong on disk, their facts in the database.** Photos in `bytea` would make every `pg_dump` and restore gigabytes larger for data that is never queried; a volume plus a metadata row keeps the dump small, and the backup has to learn to take the files.
- **EXIF can leak where a photo was taken.** Re-encoding an upload drops it along with anything else hidden in the file.
- **A PWA is a website that installs.** A manifest gives it a name and an icon on the home screen, and a service worker lets it update itself and keep working offline, with no app store, which matters in Iran.
- **Offline writes need their own time.** A mark made in the gym without signal reaches the server later, so it carries the moment it was made rather than the moment it arrived.
- **A static QR plus a redirect you own never goes stale.** The poster encodes `pasargadgymplus.ir/qr`, and Caddy decides where that leads; an online "dynamic QR" puts someone else's server, and their trial period, between the poster and the gym.
- **My notes:**

## 13.4 — The panel on the phone's home screen (پنل روی صفحه گوشی)

- **A shortcut and an installed app look alike until you open them.** Without a manifest, Chrome's «نصب» still puts an icon on the home screen, but it is a bookmark with Chrome's badge that opens a tab; with one, Android builds a real app (its own window, its name in the app list, no address bar).
- **The manifest is the app's identity card.** `name`, `short_name`, `start_url`, `scope`, `display: standalone` and the icons are what the phone reads; `id` keeps it the same app if `start_url` ever changes.
- **A maskable icon leaves room for the phone's mask.** Android cuts icons into circles or rounded squares; an icon marked `maskable` keeps its logo inside the central safe circle and fills the rest with colour, so nothing is cut off.
- **An iPhone reads its own tags.** It ignores the manifest's icons and wants `apple-touch-icon` (180px, no transparency) and `apple-mobile-web-app-title`.
- **`theme-color` is the status bar.** One `<meta>` tag colours the phone's bar in the installed app; changing its `content` from script makes it follow the theme.
- **No service worker can be the safe choice.** A service worker is what makes a web app work offline, and also what can keep serving yesterday's files after a release; a panel of money and live check-ins wants neither, and Chrome installs without one.
- **A file server only guesses a type from the extension.** Caddy knows no `.webmanifest`, so the header is set explicitly, and the file server keeps a `Content-Type` that is already set.
- **Ask the browser itself.** `Page.getInstallabilityErrors` over the DevTools protocol is Chrome's own verdict on whether a page can install, which an end-to-end test can assert instead of guessing from the files.
- **On Android the install goes through Google.** Chrome sends the address to a Google server that builds a WebAPK; when that server cannot be reached (from Iran), Chrome falls back without a word to a shortcut with its badge. The manifest was right all along: the icon and the name were ours. A VPN for the install alone fixes it, and the app then runs without one.
- **My notes:**

## 14.2 — The streets around the gym in 3D (نقشه‌ی سه‌بعدی نشانی)

- **Isometric view is one formula.** A point on the map `(x, y)` at height `z` lands on the screen at `((x − y)·cos30°, (x + y)/2 − z)`; every house, street and the shed go through it, so the picture is data (streets and blocks traced from Neshan) and code draws it.
- **Painter's order instead of a 3D engine.** SVG has no depth, so what is further back is drawn first: houses sorted by their front corner, and the trees split into "behind the gym" and "in front of it". Shapes that never overlap need nothing smarter.
- **Draw what a map service would charge for, yourself.** A hand-made scene needs no API key, no third-party tiles that may be blocked in Iran, and no new package; it also matches the site's colours, which a real map never would.
- **`preserveAspectRatio="xMidYMid slice"` crops like `object-fit: cover`.** The same drawing fills the computer's wide box and the phone's tall one, with the middle (the gym and the crossing) always in view.
- **`pathLength` makes a dash animation size-free.** With `pathLength="100"` and dashes every 50, moving the offset by 50 loops without a jump, whatever the path's real length.
- **`transform-box: fill-box` lets CSS grow an SVG shape from its own base.** Without it, `transform-origin` is measured from the whole SVG, and the shed would rise from the picture's corner.
- **My notes:**

## 6.5.38 — A plan has at most 30 sessions (سقف ۳۰ جلسه)

- **One constant, many readers.** `Subscription.MaxSessionCount` feeds the entity, both validators, the error text, the SMS rows' limits and the check constraints, so lowering it from 140 to 30 moved all of them; only the frontend's copy and the Persian messages are written twice.
- **Look at the live rows before tightening a constraint.** A check constraint is checked against every existing row when it is added, so one plan of 123 sessions on the server would have failed the migration and the release. A read-only query (`default_transaction_read_only=on`) found it first.
- **Make room in the constraint, don't rewrite history.** The 123 was a cancelled mistake, but a sale is a financial record: instead of deleting it, the check says "5 to 30, or cancelled and at most the old 140". Every live plan obeys the new rule, and the old row stays true to what happened.
- **A check constraint runs on UPDATE too.** `NOT VALID` only skips the check of old rows once; the next check-in that touches such a row is checked again. That is why the exception is written into the condition itself, not left to `NOT VALID`.
- **A migration test pins the server's shape.** Migrating an empty database to the migration before, inserting the server's kind of row, then migrating to the end proves the release will not stop on that row.
- **My notes:**

## 10.19 — Did the absence SMS work? (اثر پیامک غیبت)

- **A report can be built from rows that were written for another reason.** Every absence SMS already kept its member, its moment and its cost so it could be sent and resent; joined with the check-ins, that answers "did they come back?" with no new table and no migration, and the messages sent before the report existed count too.
- **Compare moments, not days, when order matters.** A member who came at 9:00 and got the SMS at 18:00 the same day did not answer it. Asking for the first check-in *after the moment it was sent* gets that right; asking by day would not.
- **"Waiting" keeps a young range honest.** A message sent yesterday has had no chance yet; counting it as "did not come back" would make this week always look worst. It is left out of the rate, the same rule as the renewal rate.
- **After is not because.** The figure counts who came after the message; some would have come anyway. Knowing the real effect needs a control group (members deliberately not texted), a business decision, so the card states what it measures in plain words instead of claiming more.
- **A rule's inputs can be plain values.** `AbsenceSmsEffect.Counts(status, delivery)` takes two values rather than a `Notification`, so the handler can read small projections from the database and still ask the Domain, and the unit tests need no entity.
- **Exclude by what was known at the start, not by the result.** A message whose plan ended inside the window had no fair chance, so it is "not measurable". Deciding that from the plan's end date on the day of sending, whatever the member then did, keeps the rate honest; dropping only the members who did not come would have pushed it up.
- **Timing is evidence when there is no control group.** If a reminder works, returns bunch up in the first day or two after it; returns spread evenly look like habit. Showing "how many days after" gives the Owner that signal without holding anyone back.
- **A figure that depends on time needs a time frame that fits it.** Inside the dashboard's range the effect was nearly empty on every month's 1st, since the messages of the last days of the month before were not "this month". A rate that is about habits over weeks reads better over everything since the start, with a month-by-month breakdown for the trend.
- **Delete what nothing uses.** Once the range card was gone, the range query, its validator, a shared reader and a second endpoint were dead code; keeping them "in case" would leave two ways to ask the same thing and tests guarding nothing.
- **My notes:**

## 10.20 — Welcome back (خوش برگشتی)

- **Name an index when two share the same columns.** The absence SMS and the welcome back both need "one per member and absence" on `(member_id, absent_since)`, each filtered to its own kind. EF Core keys an unnamed index by its columns, so the second `HasIndex` quietly replaced the first and the migration dropped the absence SMS's index. `HasIndex(columns, name)` keeps two indexes on the same columns apart; always read the migration's `Up` before trusting it.
- **"First since" is a query, not a flag.** Whether a check-in is the member's first after the absence SMS is answered by asking for the earliest visit after the message's moment and comparing it with this one. Nothing new is stored, so a cancelled check-in, a cardio-only visit and a visit made before the feature existed all come out right by themselves.
- **Rotation from what is already there.** The text a member gets is the count of welcome backs they already have, modulo six. A counter column would have to be kept in step; counting the rows cannot go wrong, and it is deterministic, so a test can say which text comes next (random choice could repeat and cannot be asserted).
- **A delayed job decides again when it runs.** The check-in only asks for a message half an hour later; when the job runs, it reads everything again (switch, cancelled visit, deactivated member, a new first visit), because thirty minutes is long enough for any of them to change.
- **A message that is only about "now" can expire.** Unlike the welcome, which waits for 10:00, a welcome back the server could not send by midnight is dropped: "glad you came back" the next morning would be wrong. The rule lives in one place, `SmsSettings.WelcomeBackAt`, and the job checks the day again.
- **My notes:**

## 15.1a — The site's one-time code (کد یک‌بارمصرف)

- **Store what makes the secret, not the secret.** Each code row keeps a random seed; the code is HMAC-SHA256 of the phone and the seed under a key that lives only in the server's settings. A stolen backup gives seeds and no codes, yet the same seed always gives the same code, which is what lets «ارسال دوباره» send the same code again.
- **HMAC versus a plain hash.** A 5-digit code has only 100 000 values, so a plain hash of it is reversed by trying them all in a second. A keyed hash cannot be tried without the key.
- **An advisory lock locks a number, not a row.** `pg_advisory_xact_lock(15, hashtext(phone))` serializes one phone's requests even before its first row exists, and Postgres releases it at commit or rollback by itself. `SELECT … FOR UPDATE` could not, because there is nothing yet to select.
- **A paid call inside the lock.** Kavenegar is called while the phone is locked, so a second press waits and then sees the code the first one sent. The price is a connection held up to 30 seconds; at a gym's traffic that is nothing, and it is the only way two presses cannot pay twice.
- **"No answer" is not "not sent".** A request that left and got no reply may have been delivered and billed, so it is kept and counted like a sent one; only a refusal, or a request that never left, is forgotten.
- **Limits that cost money go before the call.** Per-IP in the rate limiter (cheap, in memory), per-phone and per-day by counting rows in the database; all three answer before Kavenegar is asked.
- **A record prints its properties.** `VerificationCodeMessage` overrides `ToString`, because the default would write the code into any log that formats the message.
- **My notes:**

## 15.1b — Site accounts and the site's own sign-in (حساب سایت و ورود جدا)

- **Two authentication schemes in one API.** `AddJwtBearer("Bearer")` and `AddJwtBearer("Site")`, each with its own issuer, audience and key. A token is only ever checked by the scheme a policy names, so a site token read by the staff's scheme simply fails, and the other way round.
- **A policy names its scheme.** `AddAuthenticationSchemes(AuthSchemes.Staff)` on every staff policy and on the fallback makes "which key signed this token" part of the policy itself, instead of relying on the default scheme. A role written wrong on a site token could then still never open a staff endpoint.
- **A test that walks every endpoint.** `SchemeSeparationTests` reads `EndpointDataSource`, fills the route values and calls each endpoint with the other kind of token. An endpoint added next year is covered by a test written today.
- **A ticket is a token with another audience.** The sign-up ticket is signed like an access token, but for `gym-site-app-sign-up`, so the bearer handler refuses it and the sign-up refuses an access token. One key, two purposes that can never be swapped.
- **Leave out `sub` on purpose.** The audit interceptor reads `sub` as a staff user's id; the site's tokens carry `site_account` instead, so what a member does is recorded as «سیستم» without any special case in the interceptor.
- **Key a record by the source of truth.** The account first had its own copy of the phone; a number the desk changes would then still open the account for the number's new owner. Finding the member by phone and the account by the member keeps one phone in the whole system.
- **A shared base class for security rules.** Staff and site refresh tokens live in two tables (ADR 0010) but rotate by one set of rules in `RotatingRefreshToken`; EF Core maps a base class that is not an entity as columns of each subclass, so the old table did not change.
- **My notes:**

## 15.2a — Trainers, and accounts that are a member's, a trainer's or both (مربیان)

- **Stop, don't delete, and keep the periods.** Being a trainer is a list of periods with a start and an end. "Is a trainer now" is "has an open period", and a partial unique index (`WHERE ended_on IS NULL`) makes "one open period" a fact the database keeps, so two «شروع دوباره» at once cannot both win.
- **A child added to a tracked parent needs a key EF Core does not generate.** The ids are made in C#. If EF Core believes it generates a key, an entity it finds through a navigation with the key already set looks "already saved", and the insert goes out as an update that touches no row. `ValueGeneratedNever()` on `TrainerPeriod.Id` tells it to insert.
- **Two indexes on one column need names.** The open-period index and the foreign key's own index are both on `trainer_id`; naming the first (`HasIndex(..., "OneOpenPeriod")`) keeps EF Core from merging them into one, the 10.20 lesson again.
- **Links that follow the source of truth.** The account still has no phone. Each sign-in finds the member and the trainer by the phone and sets the account's links to them; the Owner changing a trainer's phone clears the link. Who an account is, is always who the phone belongs to now, and another member's account can never open for the trainer.
- **Roles in the token, read again at every refresh.** The access token carries `site_role` claims, so a policy can check them without the database; because a refresh reads the roles again, a stopped trainer loses them within the token's 15 minutes. «me» reads the database every time, so the app knows at once.
- **A unique value can move between rows in one save.** Clearing the trainer on one account and setting it on another in the same `SaveChanges` works because EF Core orders the update that frees the value before the one that takes it.
- **Lock what the other side locks.** A sign-in holds its phone's advisory lock until it commits. An edit that changes that phone takes the same lock before it ends the old phone's sessions, so it waits for a sign-in in flight and then sees, and ends, the session it made; without the lock, that session would outlive the change by 60 days.
- **Count from the rows the rule counts.** The panel's "today of 300" reads `SignInCodeSend`, the same rows the 300 is checked against, so the screen and the limit can never disagree.
- **My notes:**

## 15.2b — The panel's screens for trainers (مربیان)

- **One unit for one kind of number across the API.** Every SMS amount the API sends is in Toman; the code SMS's cost went out in Kavenegar's Rial. Dividing by ten in the browser would have been an ad hoc money rule in one screen, so the response was changed instead, while the branch was still unreleased and nothing else read it.
- **Mount a dialog's form only while it is open.** `{open && <TrainerFormContent />}` inside the `Dialog` gives every opening a fresh `useForm` with the trainer's saved values, with no `reset()` to remember when another trainer's box opens it.
- **A hint is not a rule.** The "phone changed" note compares the last ten digits, so `+98912…` and a typed `۰۹۱۲…` are the same number. It only decides whether a sentence shows; what the phone really is, is still the server's answer.
- **One state for "which dialog".** `editing: Trainer | "new" | null` says closed, adding or editing in one value, so the page can never be adding and editing at once.
- **My notes:**

## 15.3a — The site app's screens (اپ سایت: ورود و ثبت‌نام)

- **Two Vite apps in one folder.** A second config (`vite.site.config.ts`) with its own `root`, output folder and dev port builds a second app from the same `src/`. Sharing is by import, not by copying, and a test reads every file's imports to keep the two from reaching into each other.
- **An HTML entry inside its root.** A page's `<script src>` is fetched by the browser relative to the page's address, so `../src/...` works in a build (resolved on disk) but not in the dev server. A one-line `site/main.ts` inside the root, importing the real code, works in both.
- **Tailwind scans from a base.** Tailwind 4 looks for class names starting from Vite's root; with the site's root in `site/` it missed every class in `src/`. `source("..")` on the import names the base explicitly, and comparing the panel's CSS hash before and after proved the panel did not change.
- **Bundle size is a design input.** One shared file (`FormField.tsx`) pulled the date pickers into the sign-in page. Splitting the plain field into its own module, and checking two fields with React Hook Form's rules instead of Zod, took the first download from 640 kB to 476 kB without hiding the warning.
- **Submit on the last digit.** The code is sent from the input's change event when its fifth digit arrives, so a typed code, the iPhone's offer above the keyboard and Android's WebOTP all go the same way; no `watch` and no effect that has to silence the hooks' lint.
- **`useEffectEvent` for a callback an effect calls later.** The WebOTP wait starts once per code; when the SMS arrives it calls the newest version of the form's functions without restarting the wait.
- **A message for the next screen in the session store.** «مربی‌گری شما تمام شده است» must be read after the session ends, on a screen that only exists when signed out; `signOut(notice)` carries it there, so no URL or storage holds it.
- **My notes:**

## 15.3b — The app on the server, installable, the QR (اپ روی سرور، نصب و QR)

- **One API, two hosts.** The app calls `/api/site` on its own host, so the API's `AllowedHosts` lists both names (`DOMAIN;SITE_DOMAIN`), and Caddy proxies only `/api/site/*` there and answers 404 for `/api/site/*` on the panel's host. The policies already keep the two sign-ins apart; the proxy makes the wrong door not exist at all (defence in depth).
- **A service worker is a programmable proxy in the browser.** It sits between the page and the network for its origin: here it serves the hashed files from its own copy, asks the server first for everything else, and never touches `/api`, so data is never stale.
- **The file list is the version.** A Vite plugin writes the build's hashed file names into `sw.js`; any changed file changes `sw.js`, and the browser installs a new worker by itself when it sees a byte-different script. `skipWaiting` + `clients.claim` make it take over at once; the old caches are deleted on `activate`.
- **`beforeinstallprompt` must be caught early.** Chrome fires it once, often before React has drawn anything, so it is stored in a small module store from `main.tsx` and read with `useSyncExternalStore`, like the session.
- **A redirect's status is a promise.** A 301 is cached by browsers forever, so `/qr` uses 302: the printed code can point somewhere else later without reprinting.
- **High error correction pays for the logo.** QR level H can lose about 30% of its modules; the logo covers about 5%. Decoding the finished picture with a reader is the check, not the theory.
- **Validate before you overwrite.** `release.sh` copies the new compose file under another name and runs `docker compose config` on the server first: a required variable missing from `.env` is caught before it can break the backup and the rollback.
- **A browser test meets the page's own CSP.** `waitForFunction("…")` compiles its string inside the page, which `script-src 'self'` refuses as eval; `evaluate` goes through the DevTools protocol and is not affected. And Chrome refuses a service worker over a certificate error even when Playwright ignores HTTPS errors, so that one test launches Chrome with `--ignore-certificate-errors`.
- **One transaction for "check, then act".** The code was used up in its own transaction before the account was made, so a crash in between burnt a paid SMS. Saving the use without committing, and committing it with the account, means a failure takes the use back; a wrong code still commits at once so its try counts.
- **A dev-server middleware for a static folder.** `configureServer` adds a handler to Vite's server, so the public page is served beside the app on one port; `normalize` plus a prefix check keeps `..` from reading outside the folder.
- **My notes:**

## 15.4a — A member and their trainer (شاگرد و مربی)

- **A request and a link are two tables, not one with a status.** The request is the conversation (waiting, accepted, declined, taken back); the link is the fact that holds afterwards (who trained whom, from when to when). Keeping them apart lets each carry its own partial unique index: one waiting request per member, one open link per member.
- **A partial unique index holds a rule about *some* rows.** `UNIQUE (member_id) WHERE ended_on IS NULL` lets a member have any number of ended links but only one open one. EF Core cannot evaluate the filter, so a change that ends one row and opens another saves twice inside one transaction: the end first, then the new row.
- **One coarse lock is sometimes the simple, correct choice.** Locking member rows, then trainer rows, in a fixed order would let more run at once but leaves an order to get wrong (and a deadlock to find). A gym of about 300 members changes trainer a few times a week, so one transaction-scoped advisory lock (`pg_advisory_xact_lock(154, 0)`) serializes every coaching change, the Owner's «توقف» included, and each one reads only after taking it.
- **Don't trust the token's roles for a state change.** The access token says "member" or "trainer" for up to 15 minutes; the policy uses it as a cheap first gate, and each handler reads the member or trainer from the database for the real answer.
- **Order before you project.** EF Core can translate `OrderBy(x => x.Member.FullName)` on entities, but not an `OrderBy` on a property of a record built by a constructor in `Select`; that ran fine in the member's queries (no order) and failed with a 500 in the trainer's.
- **An idempotent second press.** Asking for the trainer you already asked returns the same answer instead of an error, so a double tap or a retried request on a bad connection is harmless.
- **My notes:**

## 15.4b — The app's screens for a member and their trainer (صفحه‌های مربی و شاگرد)

- **The answer of a change replaces the cache.** Every coaching POST returns the whole «مربی من» (or requests and students) as it is after the change, so `setQueryData` shows it at once with no second GET and no hand-made "optimistic" guess.
- **A refused change means the world moved.** A 409 such as `Coaching.RequestNoLongerPending` is not the person's mistake: the member took the request back first. The screen shows the message and reads the list and «me» again, so what is left on screen is what is true now.
- **Ask first only where it cannot be taken back.** Ending a link asks; picking a trainer and declining do not, because «لغو» and asking again undo them. A confirmation on every button teaches people to press «بله» without reading.
- **A confirmation that closes when the server answers.** `mutate(…, { onSettled: close })` keeps the box open with «در حال ثبت…» while the request travels, and closes it on success or failure, so a slow phone cannot send the same end twice.
- **`tel:` turns a phone into an action.** The trainer's list shows `۰۹۱۲ ۱۲۳ ۴۵۶۷` inside `dir="ltr"` (so the groups keep their order in a right-to-left line) and links it to `tel:+989121234567`, which opens the dialler.
- **Two people in one end-to-end test.** Playwright's `browser.newContext()` is a second phone with its own cookies, so the member and the trainer each hold their own site session in one test.
- **My notes:**

## 15.4c — The trainer's SMS (پیامک انتخاب مربی)

- **A new kind follows the shape of the nearest old one.** The welcome is "at once, or 10:00 after 22:00, checked again when it runs"; the trainer's SMS is the same story, so it got the same four pieces: a queue class called after the commit, a scheduler interface, a Hangfire job with `DisableConcurrentExecution`, and a handler that writes the row before sending.
- **Decide again when the job runs.** A job scheduled at 23:00 runs at 10:00; by then the request may be gone. The handler reads the request, the trainer and the member afresh and sends nothing when the SMS is no longer true, so a delay can never send a wrong message.
- **A unique index makes "once a day" a fact, not a hope.** `UNIQUE (member_id, trainer_id, report_date) WHERE kind = 'TrainerRequest'`: two jobs racing, a retry after a crash, or a second request that day all hit the same row, and only one SMS is paid for.
- **A check constraint can compare two booleans.** `(kind = 'TrainerRequest') = (trainer_id IS NOT NULL)` says "this column is filled exactly for this kind" in one line, and rows written before the column existed pass it untouched, so the migration needs no data change.
- **Reusing a column is fine when its meaning is "the day of the event".** `report_date` already meant "the day this message is about" for the daily report; the request's day is the same idea, so no new column was needed for it, and its comment says so.
- **A list shows who received the message, not who it was about.** The trainer's SMS names the member (for the index), but the history must say it went to the trainer; one helper (`SmsRecipientNames`) answers "who" for every kind, so the list and the resend agree.
- **My notes:**

## 15.5a — The member's own records on the site (سوابق عضو در اپ)

- **Reuse the handler, not the response.** Each site handler calls the panel's own handler (`GetMemberDebtHandler`, `ListMemberAttendanceHandler`, ...) with the member's id, so "what counts as debt" or "which visits are listed" is written once. The answer is then copied into a site record of its own: a panel field added later (a staff name, say) does not reach the member unless someone adds it to the site record on purpose.
- **Leave a field out by not having it.** The safest way to keep `cancelReason` or `receivedByUserId` from a member is a response type without them, not a serializer setting that hides them. The tests read the raw JSON and check the reason's words are not there at all.
- **The token decides whose records, the URL never does.** No path takes a member id (`/api/site/me/visits`, not `/api/site/members/{id}/visits`), so there is no id to change to someone else's; a test still fills another member's records and checks none come back.
- **One small mapping helper for every page.** `SitePages.Map` turns a `PagedResponse<Panel>` into a `PagedResponse<Site>` and keeps the pager's numbers, so four list handlers stay four lines each.
- **Ask the domain, not the browser, for "the plan now".** The panel's card picks its plan in TypeScript from the history; the site asks `SubscriptionSchedule.CurrentPlan`, the rule the member list already uses, so the new app does not need a third copy of the rule.
- **A separate output folder lets a build run beside a running app.** `dotnet build --artifacts-path <folder>` writes every project's `bin` and `obj` there, so a locally running `Gym.Api.exe` holding `bin/Debug` does not stop the build or the tests.
- **My notes:**

## 15.5b — The member's own records, the screens (صفحه‌های سوابق عضو)

- **A boundary can be kept on purpose, at the cost of a copy.** The panel's Persian labels (`planLabel`, the status words) could have moved to `lib/` and been shared; the developer chose to keep the panel and the site wholly apart, so the site has `site/records/labels.ts`. A copy means two places to change a word, but no change to the panel can ever reach a member's app by accident, and `boundary.test.ts` keeps it that way.
- **Read a tab only when it is opened.** Each history hook takes `enabled`; a member who never opens «بوفه» never asks the server for it. TanStack Query keeps a tab's pages in its cache, so going back to a tab is instant.
- **`keepPreviousData` keeps the pager still.** While page 2 loads, the query hands back page 1 instead of `undefined`, so the list does not flash a spinner and the pager does not jump.
- **One explicit fetcher per path, not a union of paths.** openapi-fetch types each path's answer exactly; passing `"/visits" | "/plans"` to one `GET` would lose that and need a cast. Four one-line fetchers handed to one generic `useHistory` keep the types and the shared logic.
- **Phone-first rows instead of tables.** A table of six columns does not fit 360 pixels; each row is a title with its tags, a muted line of detail, and the amount at the end, which reads top-to-bottom on a phone.
- **A test fixture for "everything empty".** `emptyHome` answers every request the home makes with nothing, so a test about one card spreads it and overrides only its own answer; a new card added to the home later needs one line there, not a change in every test.
- **My notes:**

## 13.5 — Today's summary on the Owner's phone (خلاصهٔ امروز)

- **Pull, not push.** The panel never hears from the server by itself: every screen asks (polls). The locker map asks every 15 seconds; this page asks only when it is opened, when the phone comes back to it and on a button. Push (SignalR, WebSockets) would need a package, a connection held open and proxy settings, and a locked phone's browser cuts it anyway.
- **A hidden page is a stopped page.** Browsers mark a page `hidden` when the screen locks or another app comes forward (`visibilitychange`); TanStack Query pauses its timers then and, with `refetchOnWindowFocus`, asks again when the page is visible. That is the whole "only while I am looking" behaviour, with no code of our own.
- **A query option can differ from the app's default.** `queryClient.ts` turns `refetchOnWindowFocus` off for the desk; this one query turns it back on, where coming back is exactly when the Owner wants fresh figures.
- **Compose handlers instead of repeating rules.** The new handler asks the dashboard's financial and attendance handlers for a range of one day, as the daily SMS does. Which payments count as «دریافتی» is written once, so three screens cannot drift apart.
- **`GroupBy(x => 1)` counts several things in one query.** Grouping on a constant gives one group holding every row, and each `Count(...)` with its own condition becomes one column of a single SELECT; no rows means no group, hence the `?? 0`.
- **`dataUpdatedAt` says how old the figures are.** A page that does not refresh by itself should say when its numbers are from, and keep them, saying so, when a refresh fails.
- **A redirect is kinder than a refusal for a shared link.** The manifest is one file for every phone, so Staff get the Owner's shortcut too; `RequireRole`'s `otherwise` sends them to the locker map with `<Navigate replace>`, so Back does not return them to the page they could not see.
- **Show a mock-up before the code.** A static HTML page in the app's colours and font, rendered at 390px with Playwright, let the developer decide the layout and the refresh before anything was built.
- **My notes:**

## 15.6a — The trainer's sessions (سانس‌های مربی)

- **Store what people did, work out the rest.** The trainer saves a weekly pattern from a date and the dates they changed on their own; each date's sessions are computed when read (`TimetableRules.SessionsOn`). Making rows for twelve weeks ahead would have needed a nightly job to add each new day, and every pattern change would have rewritten hundreds of rows, each one an audit-log entry the Owner would have to scroll past.
- **A change "from a date" is a new version, not an edit.** `WeekPattern` has `StartsOn`; the pattern in force on a day is the one that started last on or before it. Earlier patterns stay, so the past keeps the sessions it really had, which 15.7's attendance will need.
- **An exception to a rule is its own row.** A date changed by hand is a `TimetableDay`; it wins over the pattern for that date and survives later patterns. "Give it back to the pattern" is just deleting that row: a timetable is not a financial record, so a real delete is allowed.
- **A value record makes "the same session" exact.** `PlannedSession(Start, End, Capacity)` is a C# `record`, compared by its parts, so "a started session stays as it was" is `next.Contains(session)`, with no hand-written comparison.
- **A row lock serialises one person's edits.** `LockTrainerAsync` is `SELECT ... FOR UPDATE` on the trainer's row: a save from a second phone waits for the first and then replaces it, instead of both inserting a pattern for the same date. It locks only this trainer, unlike the gym-wide coaching lock.
- **Name columns around SQL's reserved words.** `end` is reserved in SQL, so the columns are `start_time`/`end_time` while the C# properties stay `Start`/`End`; every check constraint can then be written without quoting.
- **A shared helper for two configurations.** Both session tables need the same three checks (capacity 1 to 50, end after start, 5-minute steps); `TimetableSessionColumns.AddChecks` writes them once, named per table.
- **Dropdowns that can only make valid values.** The time is an hour box and a minute box on 5-minute steps, and capacity is a list from 1 to 50, so the phone never shows a keyboard and no typed digits need converting; the rules that need the whole day (end after start, duplicates) are left to the API's error codes.
- **My notes:**

## 15.6b-1 — Students in sessions, the backend (شاگردان در سانس‌ها)

- **The same idea twice: store the decisions, compute the dates.** A fixed schedule is one row with its weekly slots; a date the student leaves is a `SessionSkip`; a date they move to is a `SessionBooking`. Who is in which session on which date comes from `BookingRules.Places`, so eight weeks of three sessions is one row, not twenty-four.
- **A pure function is easy to test.** `Places`, `Fit` and `Impact` take plain lists and return plain lists, with no database and no clock; the Domain tests build a schedule, call them and check the answer in microseconds.
- **Some rules a database cannot hold.** The capacity ceiling counts places that are computed, not rows, so no check constraint can say it. The handlers count under the trainer's row lock instead, so two moves at the same moment run one after the other and the second sees the first.
- **An exclusion constraint for "one at a time".** `EXCLUDE USING gist (link_id WITH =, daterange(starts_on, ends_on, '[]') WITH &&)` lets no two schedules of one link share a date. It is per link, not per member, so a link that ended does not block the member's next trainer.
- **"Check, then save" by doing the save and rolling it back.** `/schedule/check` runs the same code as the save inside a transaction, counts the room, and never commits. The warning can then never disagree with what the save would do.
- **Something that ends by being left out.** When a link ends, nothing rewrites the schedule's row; `Places` stops reading after the link's last day. Fewer writes means fewer places for two copies of the truth to drift apart.
- **An endpoint that reads but takes a body is a POST.** `/pattern/check` needs the whole new pattern to answer, and a GET has no body, so it is a POST that changes nothing.
- **Build beside a running app: `UseArtifactsOutput` as environment variables.** `dotnet ef` has no `--artifacts-path`, but MSBuild reads environment variables as properties, so `UseArtifactsOutput=true ArtifactsPath=...` sends its build there too.
- **My notes:**

## 15.6b-2 — Students in sessions, the screens (شاگردان در سانس‌ها)

- **Check first, then save, in the browser too.** Each timetable change calls its `check` endpoint, and saves at once when no student is touched; otherwise the save waits as a function in state (`HeldChange`) until the trainer answers the warning. The check and the save are sent the same body, so what the warning describes is what gets saved.
- **Lock the form while a warning is open.** If the trainer could keep editing under the warning, «ذخیره با این حال» would save the version that was checked, not the one on the screen. The editors are disabled until the trainer answers.
- **A warning in place of the buttons, not a second dialog.** The day's editor is already a dialog; the warning takes the place of its buttons. A dialog over a dialog moves the focus twice and is easy to lose on a phone.
- **Invalidate the neighbours after a change.** A change answers with what it changed, which replaces that cached read (`setQueryData`); the other reads that depend on it (the timetable's student counts, the student's dates, the day's students) are marked stale with one key prefix, `["site", "bookings"]`, and read again.
- **Show nothing while a card does not yet know if it applies.** «سانس‌های من» is only for a member with a trainer; it renders nothing until the answer comes, so a member without one never sees an empty card flash.
- **Toggle buttons say their state.** Each weekly session in the schedule form is a button with `aria-pressed`, which a screen reader reads as "pressed" and a test finds with `getByRole("button", { pressed: true })`.
- **My notes:**

## 15.6b-3 — A change from now, «لغو شد» and «می‌آیم» (تغییر در لحظه)

- **Store why, not only who.** A skipped date already kept who made it (`BookedBy`), but «می‌آیم» must bring back only a date the member *left*, not one they moved (that would put them in two sessions). So `SessionSkip` now keeps a `SkipReason` too, and a check constraint ties the two together in the database (a leave or a move is the member's, a removal or a pass-over the trainer's).
- **Carry old rows forward in the migration.** The new column can't be filled by a default alone: the migration works out each existing row's reason with one `UPDATE` (a member's skip saved in the same save as their booking was a move) before the check constraint is added, so no row is refused.
- **A change "from now" when the model counts in days.** A fixed schedule is a range of dates, and the database allows one per link at a time, so two schedules can't share today. The old one ends yesterday, the new one starts today, and today's sessions that have already started, which the old one gave, are kept: still in the new schedule where it has them, else as a single booking by the trainer (`BookingRules.HandOver`, a pure function, so the Domain tests cover every case without a clock or a database).
- **A flag for what a record is, not where it came from.** A booking used to mean "moved"; now a kept session is a booking too. `IsMoved` became "a booking the member made", so the trainer's kept sessions don't show «جابه‌جا شده».
- **Undo without asking.** «نمی‌آیم» asks first because it gives the place away; «می‌آیم» does not ask, because a wrong tap is undone the same way.
- **My notes:**

## 15.6a-2 — «کپی به روزهای دیگر» (کپی سانس‌های یک روز)

- **Make the hard part once, then copy.** A trainer with the same day five times a week used to build each one by hand. Copying one finished day to the others keeps every freedom of the editor (any length, overlaps, capacities) and removes the repetition; a step-by-step wizard was weighed first and dropped, because rebuilding a pattern from a few answers moves every session's times and breaks the students' fixed schedules.
- **A convenience that only touches the draft.** The copy changes the editor's state, nothing else; the same check, warning and save run when the trainer presses «ذخیره الگو». No new endpoint, no new rule, so no backend test changes.
- **New keys for copies.** Each copied session gets a fresh `key` (`toDraft`), because React tells list items apart by key: two days holding the same keys would still work, but a fresh key per draft keeps "one draft, one identity" true.
- **Replace, not add.** Adding a day's sessions on top of another's quickly makes the same session twice, which the API refuses anyway; replacing is what "copy" means, and the box says so under the days.
- **My notes:**

## 15.6b-4 — Students to reschedule (شاگردانی که برنامهٔ تازه می‌خواهند)

- **Answer the next question in the same response.** The warning's check already knew which students a change touches; it now also says which of them were there by their fixed schedule (`TouchedSession.OnSchedule`) and returns their names. The screen asks nothing more of the API after the save.
- **Why not move students automatically.** When a session's times change, nothing says which new session is "the same" one (16:00 to 18:00 became 16:30 to 18:30, or 17:00 to 19:00?). A guess could put a student where they never agreed to come, so the trainer decides, with the list in front of them.
- **State that lives only in the page.** The list sits in `PatternCard`'s state: cheap, and enough to try the idea. The trade-off is that it is gone once the trainer leaves the page; keeping it would need the server to remember it.
- **Look at the screen, not only the tests.** The tests passed, but the screenshot showed the notice above the screen: the long editor had left the page scrolled down. `scrollIntoView` on first render fixed it; jsdom has no such method, hence the `?.()` call.
- **My notes:**

## 15.6b-5 — Errors where they are, and sessions that are gone (خطا سر جای خودش)

- **Say where, not only what.** One message for a whole week («پایان سانس باید بعد از شروع باشد») leaves the trainer searching twenty boxes. The page now runs the same simple checks as the API before sending (`sessionProblems`) and marks the box itself; the message by the save button only says how many, because that button may be far below.
- **Validate in both places, for different reasons.** The browser checks for the trainer's comfort; the API checks because it is the only one that can be trusted (another app, an old tab). The rules are written once in §15 and the two must agree.
- **Show errors after the first try, then live.** Red boxes while the trainer is still typing would nag; after «ذخیره» they appear and then follow every change, so a fixed box turns back at once.
- **A list built from two sources must say which is which.** «برنامهٔ ثابت» offered the pattern's sessions and the student's own; after a pattern change the student's old ones looked like real choices and were already on, so the save was refused. Each choice now knows whether the pattern still has it.
- **My notes:**

## 15.6e — VIP sessions (سانس VIP)

- **A new column on a table with real rows.** `is_vip` is added `NOT NULL DEFAULT false`, so every session already saved on the server becomes a normal one in the same statement; nothing is refused and nothing has to be filled by hand. A column without a default could not be `NOT NULL` on a table that has rows.
- **An optional field keeps old pages working.** `IsVip = false` in the command records means a request without it still saves: a phone holding the page from before the release does not get an error. The answers always carry it, so the new page can rely on it.
- **A value's equality decides what "unchanged" means.** `PlannedSession` is a record, compared by all its parts. Adding `IsVip` to it made "a started session stays as it was" cover the label for free, while the warning to the trainer (`Impact`) compares only times and capacity, so marking a session VIP warns no one. Choosing where a new field takes part in equality is a rule decision, not a detail.
- **One small component for one look.** `VipBadge` is used in six places; if the developer wants another colour, it changes once.
- **My notes:**

## 15.6c — A cancelled session (لغو سانس)

- **Keep an event when "now" cannot answer the question.** «لغو شد» was always worked out from the timetable as it is. Whether the student has seen a cancellation, and which save one SMS belongs to, cannot be worked out later, so the save writes a `SessionCancellation` row. Derive what you can; store only what would otherwise be lost.
- **Compare before and after, in one place.** All three saves (one date, «برگرداندن به الگو», the pattern) read the timetable before the change, save, read it again, and hand both to the same `BookingRules.Impact` the warning uses. One helper, `TimetableCancellations.RecordAsync`, so the warning and what is recorded can never disagree.
- **A change id groups what one action did.** Every row of one save shares a `ChangeId`, and the notification's unique index is (member, change): one SMS per student per save, held by the database even if the job runs twice.
- **Queue after the commit, check again when it runs.** The job may run at 08:00 for a save at 23:00. By then the session may be back, started, or seen in the app; the job reads everything again rather than trusting what was true at the save.
- **"Seen up to" instead of a list of ids.** «دیدم» sends back the `latest` moment the page read; everything saved up to it is seen. A cancellation saved while the card was open stays, and duplicates of one session are covered without the page knowing about them.
- **Generated code needs a safe source.** `gen:api` would start the API against the developer's database with the real SMS key; the types were made from a temporary API on another port, a fresh scratch database (every SMS off), and the fake SMS sender.
- **My notes:**

## 15.6f — Four weeks, 07:00 to 22:00, on the quarter hour (چهار هفته و ساعت‌های سانس)

- **What is shown is not what is allowed.** «روزهای پیش رو» now sends 28 days (`DaysShown`), but the timetable still reaches 84 (`DaysAhead`): an 8-week program has to fit, so its last weeks stay valid without being on the screen. Two constants, because they answer two questions.
- **A rule lives in three places that must agree.** 07:00 to 22:00 and the quarter hour are checked in the Domain (`TimetableRules.CheckDay`), held by the database (`ck_*_within_hours`, `*_on_step`), and offered by the boxes (hours 07 to 22, minutes 00/15/30/45). The boxes are comfort; the Domain is the rule; the database is the last guard against any other way in.
- **A changed check constraint is a migration.** The step is part of the constraint's SQL, so `MinuteStep` 15 drops and adds six constraints in `LimitSessionHours`. It would refuse old rows at 13:05; it is safe here only because these tables are not on the server yet. Once they hold real rows, such a change would first have to carry those rows forward.
- **When a test needs "a session that has started".** It used 00:00, which is always in the past. With 07:00 the earliest, the two tests run on a host whose `IGymCalendar` reads 07:30 or later. Only the calendar is replaced, not `TimeProvider`, so tokens and sign-in codes still match the real clock.
- **My notes:**

## After Release 1 — Logos, a name, a colour (لوگوها، یک نام، یک رنگ)

- **A flag the server derives beats one the screen guesses.** The locker map only sees lockers, not subscriptions, so `occupiedOnSingleVisit` is worked out in the same SQL projection as `occupiedOnCardioOnly` (a correlated `Any` over the subscriptions), rather than the page fetching every holder's plan to find out.
- **Order decides overlapping states.** A visit can be cardio-only and hold a single visit at once; `lockerState` checks guest, then cardio, then single visit, so each door has exactly one colour, and the API says `false` on a cardio-only visit so the two never disagree.
- **A colour is a token, not a hex in a class.** `--single-visit` and `--door-single-visit` are defined once for light and once for dark in `index.css` and exposed to Tailwind under `@theme`; every door, swatch and ring reads them, so a later change is one place.
- **Generated images can be reproducible without a package.** The icons are drawn on a `<canvas>` in the installed Chrome through Playwright: the logo stamped around a small circle to make its lines bolder, tinted with `source-in`, then scaled. The script lives outside the repo; the PNGs are what ship.
- **A maskable icon is sized by its diagonal.** Android may cut the icon to a circle of 80% of the side, so the logo's box must fit inside it: its height is `2 × 0.42 × side / √(1 + aspect²)`, smaller than the plain icon's.
- **A filter that shares the row's test cannot disagree with it.** `frozenOnly` uses exactly the condition `IsFrozen` already used on each row (frozen and not cancelled), so a member shown by the filter is always one the row calls frozen.
- **Measure a phone layout, don't eyeball it.** A seventh button looked fine at 390px but went 10px off a 360px screen; reading each button's box with Playwright found it, and `max-lg:` classes fixed only the phone.
- **A gradient's stop is its reach.** `linear-gradient(to right, tint, door 60%)` puts the colour on the left and ends it at 60% of the width; `color-mix(in oklch, tint 60%, door)` softens the tint itself. A tint that is already pale (the free green) vanishes when softened again, so it keeps its strength.
- **A redirect you own pays off the day the plan changes.** The poster's code holds `/qr`, not the app's address, so sending it to the public page for the business card was one line in Caddy, and nothing printed had to be printed again.
- **Google does not count QR scans.** Ranking comes from links from other sites, the page's own content and, for "a gym near me", the Google Maps listing; a member opening the page from a code is a visit, not a signal. The page is for strangers, so the card's code goes there for the reader's sake, not for the ranking.
- **`target="_blank"` from an installed app opens the browser.** Inside an installed PWA, a link that leaves in place would replace the app's screen; opening it in a new tab leaves the app where it was. `rel="noopener"` keeps the new page from reaching back into the app's window.
- **`asChild` styles a link as a button.** shadcn's `Button asChild` hands its classes to the `<a>` inside (Radix `Slot`), so the link looks like the other buttons and stays a link to screen readers and to the tests' `getByRole("link")`.
- **My notes:**

## Samsung Internet (مرورگر سامسونگ)

- **A browser's dark mode can repaint a page that is already dark, and the page may not be able to stop it.** `<meta name="color-scheme">` and a `prefers-color-scheme: dark` rule are the standard way to say "I have my own dark", and Chrome's automatic dark respects them; Samsung Internet's dark mode ignored both on the developer's phone. A guess about another company's browser is only tested on that browser.
- **An install is only as trusted as whoever builds the package.** An installed web app on Android is a small real app (a WebAPK). Chrome's are built and signed by Google, so Play Protect trusts them; Samsung Internet's are built by Samsung for an older Android, and Play Protect blocks them. The site cannot change that, only send people to Chrome.
- **`intent://` opens a page in a named Android app.** `intent://host/path#Intent;scheme=https;package=com.android.chrome;end` asks Android to open that address in Chrome; it is how one browser hands a page to another.
- **The user agent is the last resort, and the right one here.** Feature checks find what a browser can do, not who built its install; `SamsungBrowser` in the user agent is the only sign that the install would be blocked.
- **An installed app's icon is copied at install time.** Changing the icon on the server reaches an installed app only when its browser checks the manifest again, every few days, or when it is reinstalled.
- **My notes:**

## Held doors red again (قرمز دوباره)

- **`color-mix` in oklch walks around the hue wheel; in oklab it goes straight.** oklch describes a colour by lightness, chroma and hue (an angle), so mixing two colours also mixes their angles, the short way round: from red (20°) to the dark blue-grey ground (268°) the short way runs through magenta, and a red tint came out violet. oklab describes the same colours as points on two axes, so a mix is the point between them and only fades toward the ground. Use oklch to pick colours, oklab to blend a colour into a background.
- **A grey is not hue-free.** The dark ground has almost no chroma, but its hue still counts in an oklch mix; nearly invisible in the colour itself, it decided which way the mix turned.
- **My notes:**

## 15.7a — Attendance for the trainer, the backend (پیگیری حضور)

- **Derive what you can instead of storing it.** Attendance is worked out on each read from the desk's check-ins and the students' places; no table holds it, so a check-in cancelled at the desk changes the trainer's screen at once and there is nothing to keep in step.
- **A pure rule is easy to test at its edges.** `PresenceRules.Mark` takes the session's times, that day's visits and the clock, and returns a state; the boundary minutes (12:29, 12:30, 13:15, 13:16, 14:30) are one-line `InlineData` cases with no database.
- **Convert moments to the gym's clock once, at the edge.** Check-ins are UTC `timestamptz`; `PresenceReading` turns each into the gym's date and time of day with `TimeZoneInfo.ConvertTime`, and everything after it compares `TimeOnly` values.
- **When the API's clock is the real one, call the handler with a fake one.** The timetable can only be built from tomorrow, so the tests build it through the API, write check-ins as the desk would, then construct the handler with a `GymCalendar` over a `FakeTimeProvider` set to that later day.
- **A database rule shows up in test setup too.** One open visit per member (a partial unique index) refused the second check-in of a test until the first was checked out: the invariant holds even for test data.
- **My notes:**

## 15.7b — Attendance for the trainer, the screens (صفحه‌های حضور)

- **`refetchInterval` makes a page live without a socket.** TanStack Query asks again every 60 seconds while «حضور امروز» is mounted; the home's card uses the same query key with no interval, so both read one cache and the page's refresh updates the card too.
- **Say how old the figures are.** `dataUpdatedAt` is shown under the page, and when a refresh fails the last answer stays on screen with a line saying from what time it is.
- **One query key family for related reads.** The attendance keys sit under the bookings' key, so a change of a schedule or of the timetable (which invalidates that family) reads attendance again without naming it.
- **Mock the API at the browser's edge for screenshots.** Playwright's `page.route` answered `/api/...` while the real dev server served the real app; a route pattern like `**/api/**` also caught a source file whose path held `/api/`, so the filter checks the pathname's start.
- **My notes:**

## The tour's photos, whole and filling the screen (عکس کامل، صفحه‌ی پر)

- **Fill the room a whole photo leaves with its own mirror.** The photo is shown with `object-fit: contain`, so it is never cut; behind it the same file is tiled at its own whole size and the layer flipped about the centre (`scale: -1 1`), which puts a mirrored copy against each edge. Blurred and a little darker, the hall seems to carry on past the photo.
- **`background-origin: content-box` measures the tiles on one box and paints them on a bigger one.** The blurred layer reaches 3rem past the stage so the blur has no faded rim; with padding of the same size, `contain` still sizes each tile to the stage itself.
- **Container units find a picture inside its box.** With `container-type: size` on the frame, `100cqw` and `100cqh` are its width and height, so `min(100cqw, 100cqh * var(--ar))` is the drawn photo's width; site.js gives `--ar` from the image's natural size, since photos differ in shape.
- **A mask fades without cutting.** Two `linear-gradient` masks, one per axis, combined with `mask-composite: intersect`, make the photo's edges transparent from a little inside, so it melts into its mirror; a side with no mirror room gets a fade of zero and stays sharp.
- **My notes:**

## 14.2 — Finding the gym, the links (مسیریابی و اینستاگرام)

- **A link that leaves the page is an `<a>`, not a `<button>`.** A button runs code on this page; an `<a href>` goes somewhere, so the browser lets people long-press, copy or open it in a new tab, and a phone can hand a Neshan or Instagram address to the installed app.
- **`target="_blank"` with `rel="noopener"`.** The map opens in a new tab so the gym's page stays behind it; `noopener` stops the new page from reaching back to ours through `window.opener`.
- **A short share link is a pointer, not the place.** `nshn.ir/…` and `balad.ir/p/…` name the gym's place on each service; moving the pin on Balad later changes what the link shows, not the link, so the site needs no change.
- **My notes:**

## 15.4d — Coaching news in the app, and the public page's trainer button (خبر مربی)

- **"Seen" can live on the row the news is about.** Instead of a notifications table, the request keeps when its answer was seen and the link when its end was seen; the news is a query over rows that already exist, and nothing has to be written when the trainer acts.
- **A migration that adds a feature must decide about old rows.** The server already holds answered requests and ended links; without `UPDATE … SET answer_seen_at = now()`, every member would wake up to old news after the release. Data migrations go in `migrationBuilder.Sql` beside the schema change.
- **«دیدم» sends what was shown, not "everything".** The card posts the ids it displayed, so news that arrived between reading and pressing stays to be seen. The cancellations card does the same with a moment (`upTo`); ids fit here because the items are few and each has its own row.
- **Ignoring other people's ids is quieter than refusing them.** The handler filters by the caller's own member or trainer id; an id that is not theirs simply changes nothing, and the answer gives no hint whether it exists.
- **An enum needs `JsonStringEnumConverter` to reach the frontend as text.** Without it `Kind` came out as `0, 1, 2`; the attribute on the record's property makes the JSON and the generated TypeScript type say `"Accepted" | "Declined" | …`.
- **Remember the way, not just the place.** `RequireSiteSession` writes the page a signed-out person was opening into `sessionStorage`, the sign-in and sign-up screens send them there when the session appears, and the protected page clears it once shown. Only the app's own paths are kept (`/…`, never `//host`), so the stored value can never send someone to another site.
- **A render may run twice; only repeat-safe work belongs in it.** Remembering the page while rendering is safe (writing the same value twice changes nothing), and so is reading the target; clearing is not, so it waits for a `useEffect` after the page is shown. Cleared during render, React's strict mode could lose the value before the redirect used it.
- **My notes:**

## 15.7c — The app's pages downloaded when first opened (جدا بارگذاری)

- **A lazy route is a page in its own file.** `lazy: () => import("./TimetablePage")` makes Vite cut the page into a separate script that the router downloads the first time the page is opened; the first opening of the app no longer waits for it.
- **Weigh before cutting.** The source map says which file and package produced each byte of the bundle; the pages themselves were 2–8 kB each, and the real weight was a calendar package that two pages pulled in through `FormField.tsx`. Making those two pages lazy moved 85 kB at once.
- **A warning that disappears is not a goal reached.** Vite warns per file. After the cut, the shared code became its own 212 kB file next to a 345 kB one, so the warning went while the first download was still 552 kB. Measure what `index.html` actually loads (its script and the files it imports), not the warning.
- **Some weight cannot move.** React, the router and the query library are needed by every screen; about 370 kB of the first download is the foundation, and only what a person may never use (the sign-in screen for someone signed in, the panel's error messages) is still worth moving.
- **Lazy files need a plan for releases and offline.** A tab opened before a release may ask for a file that no longer exists (`installStaleChunkReload` reloads once), and the installed app's service worker keeps every file of the build, the lazy ones too, so nothing is missing offline.
- **My notes:**

## 15.7d — More in the attendance (ساعت خروج، زودتر آمد، روزهای قبل، خارج از سانس)

- **A rule's answer can carry its evidence.** `PresenceMark` used to hold only the check-in time; now it holds the `DayVisit` that counted and how many minutes early or late it was, so the handler reads the check-out and the minutes from the same visit the rule chose, and two places can never disagree.
- **Keep the rule's input apart from what is shown.** `DayVisit.LeftAt` (a check-out on that same day, `null` otherwise) is what `CountsFor` reasons about; `CheckedOutAt` and `AutoClosed` are only for the screen. Mixing them would have made the nightly auto-checkout's midnight look like a real exit and change who counts as "still inside at the start".
- **`init` properties extend a record without breaking its callers.** Adding `CheckedOutAt { get; init; }` to `DayVisit` left every `new DayVisit(in, left)` in the tests compiling; the new values are set with `{ CheckedOutAt = … }` only where they exist.
- **Generalise a handler instead of copying it.** «امروز» became "a day": `Handle(account, DateOnly? date)`, where `null` means today. One handler serves `/today` and `/days/{date}`, and `/today` stays so an installed app still on the old page keeps working after the release.
- **Counts belong to the server when they carry a rule.** Which states count as present, and that leave and cancelled count nowhere, is business logic; `DayTotals` is worked out in the handler and tested there, so the home card and the day page can never disagree.
- **The address can hold a page's state.** The day page keeps its date in `?date=` (`useSearchParams`), so a reload or a shared link opens the same day; `replace: true` stops each «روز قبل» from filling the back button's history.
- **Search a small list in the browser.** The trainer's students are already loaded, so a filter over them answers at once with no request; the digits are normalised (`۰۹۱۲` = `0912`) and the leading `0` or `+98` dropped, so a phone matches however it is typed.
- **A new state beats a flag on an old one.** «بعد از سانس آمد» first lived as `Absent` plus a `CameAfter` flag, so every count and card had to remember the flag; as its own `SessionPresence.CameAfter` it is simply not `Absent`, and the absent card, the counts and the badge colour follow by themselves. A new enum value is added at the end (`= 7`), so the numbers of the old ones never change.
- **A git worktree lets two sessions share one repository.** Another session had this folder on its own branch; `git worktree add` gave 15.7d a second folder with its own branch, so neither session switched branches under the other.
- **My notes:**

## 15.7f — The counts open their students (فیلتر با جعبه‌های شمارش)

- **One component, three behaviours.** `DayTotalsBoxes` draws the same boxes as plain text, as links (`linkTo`, on the home) or as toggles (`onSelect`, on the day page); the caller decides, so the counts look the same everywhere.
- **A toggle says it is pressed.** `aria-pressed` tells a screen reader (and the tests) which box is on; the colour alone would tell only those who can see it.
- **Filter the data, not the markup.** The page builds a filtered copy of the sessions (`inFilter` over each student's state) and draws that, so an empty session disappears and "no one" is a simple length check.
- **The address carries the filter between pages.** The home's box links to `/today?show=late`; the day page reads `show` with `useSearchParams`, and keeps it when moving to another day, so the same idea works for a link, a reload and the back button.
- **My notes:**

## 15.7g — «پایان» off the home (دکمهٔ پایان به برنامهٔ ثابت)

- **Put a button that cannot be undone where it is hard to hit.** A list of students is pressed many times a day; ending a coaching link is rare and final, so it moved one page deeper, alone in its own card at the foot, still asking first. Distance is a second guard beside the question.
- **Leave a page whose subject is gone.** After «پایان مربی‌گری» the student is no longer the trainer's, so `useNavigate` goes back to the home with `replace: true`: the back button does not return to a page that would only show an error.
- **My notes:**

## 15.7h — The coaching period (دورهٔ مربی‌گری)

- **A history table beats a column you overwrite.** The period could have been one `ends_on` on the link, pushed later at each renewal; a row per period (`coaching_periods`) keeps who renewed when and for how long, and the last day is simply the largest `ends_on`.
- **A child collection keeps the rule in the parent.** `TrainerLink.Periods` is loaded with the link (`Include`), and `link.Renew(days, today)` decides where the next period starts; the handler only saves. Without the collection, the "start after the last day" rule would sit in a handler.
- **`ValueGeneratedNever` for ids made in C#.** A period added to a link that is already saved has its id set before EF Core sees it; without this line EF Core would read a set key as "already in the database" and send an UPDATE that touches no row.
- **An exclusion constraint guards ranges, not just values.** `EXCLUDE USING gist (link_id WITH =, daterange(starts_on, ends_on, '[]') WITH &&)` refuses two periods of one link that share a day, which a unique index cannot express; EF Core cannot declare it, so it is written by hand in the migration.
- **"No row yet" is a state, so carry old data forward.** Links made before 15.7h get no period in the migration, and `null` means "the trainer has not said": nothing is invented for real students, nothing is refused, and the screens ask the trainer instead.
- **A lifted comparison with `null` is false.** `endsOn > periodEndsOn` with `periodEndsOn` a `DateOnly?` is false when it is `null`, so one line checks the period and lets a link without one through.
- **An optional request body keeps old apps working.** `AcceptTrainerRequestCommand?` in the endpoint lets an installed app still on the old page post with no body and get the 30 days; a required body would answer it 400 the morning after the release.
- **Two locks, always in the same order.** The renewal takes the coaching lock (so the link cannot end meanwhile) and then the trainer's lock (so «ذخیره برنامه» reads the period before or after, never half). As long as no handler takes them the other way round, two requests cannot wait for each other forever (a deadlock).
- **My notes:**

## 15.7i — Leave by request (مرخصی با درخواست)

- **A deadline need not be a job.** "Not answered by the start is declined" is read, not written: `LeaveRequest.StateOn(today, time)` says declined for a request still `Pending` once its session started. Nothing runs at the start, nothing can fail to run, and the row keeps what really happened (nobody answered).
- **A request is a row of its own, the effect stays where it was.** The request lives in `leave_requests`; accepting it does what «نمی‌آیم» did (a skip, or removing a moved date), so the places, the room count and «می‌آیم» kept working unchanged.
- **A partial unique index states "one live at a time".** `UNIQUE (member, date, times) WHERE status IN ('Pending', 'Accepted')` lets declined and cancelled requests pile up as history, but never two live ones for one place.
- **Wrap a rule instead of changing it.** `MarkOnLeave` calls the existing `Mark` and only decides what a leave turns into: on time or late with `HadLeave`, else «مرخصی». The attendance rules themselves did not change, so their tests still hold.
- **`with` on a record copies it with one change.** `mark with { HadLeave = true }` keeps the visit and the minutes and sets the flag, without a second constructor.
- **Keep an old address, change what it means, on purpose.** An installed app still on the old page posts «نمی‌آیم» to `/me/sessions/leave`; now that address asks for leave, so the old button does the safe thing (a request) rather than freeing a place on its own.
- **My notes:**

## 16.1 — Site users and the phone search (کاربران سایت، جست‌وجو با ۴ رقم آخر)

- **Store the fact, derive the state.** Only where a member came from is a column (`registered_at_desk`); "a site user" is that plus "never a plan, never a visit", read from those tables each time (`SiteUserRule`). A stored "is site user" flag would need every sale and check-in, today's and future ones, to remember to clear it; a derived one cannot be forgotten.
- **A rule as an `Expression<Func<T, bool>>`.** `SiteUserRule.IsSiteUser(db)` is a lambda EF Core translates to `NOT EXISTS (...)` inside whatever query uses it, so the member list, the broadcast and the new page all draw the same line in SQL, the way `MemberDebt.OwesSomething` already did.
- **A data migration carries the existing rows.** `AddColumn` with `defaultValue: true` fills every existing member, an `UPDATE` marks the site sign-ups, and the default is dropped so a forgotten value fails instead of silently becoming true. The SQL is a public constant so a test can run it on rows made the way the server's were.
- **A boolean default in the EF model is a trap.** With `HasDefaultValue(true)` EF Core leaves out a `false` it thinks is "not set" (the CLR default), and the database writes `true`: a site sign-up would quietly become a desk member. The default lives only in the migration.
- **Old migration tests write with that day's columns.** A test that migrates to an older version and then saves through today's model fails as soon as the model gains a column; raw SQL with the columns of that day keeps it honest.
- **`LIKE '%4567'` is "ends with".** The trigram index already on the phone column serves it; the four digits are compared as typed because E.164 keeps every digit after the country code.
- **`useWatch` instead of `form.watch`.** The React Compiler cannot memoize a component that calls `watch()`; the `useWatch` hook subscribes to one field and keeps the form memoizable (the lint warning `react-hooks/incompatible-library`).
- **My notes:**

## 16.2 — The shop admin and their panel (مدیر فروشگاه)

- **A policy names its roles, so a new role passes nothing by default.** `OwnerOnly` and `StaffOrOwner` list their roles, so adding `Shop` opened no gym endpoint; the shop got policies of its own (`ShopAdmin` to change, `ShopOrOwner` to read). Had any policy said "any signed-in user", the new role would have walked straight in.
- **Tighten the fallback too.** The fallback policy is what an endpoint without a policy gets. It used to admit any signed-in staff user; now it names Owner and Staff, so even a forgotten policy refuses the shop admin. Defence in depth: two independent locks for one rule.
- **Prove a negative by walking every endpoint.** `ShopAdminTests` reads all endpoints from `EndpointDataSource` and calls each one with a shop-admin token, expecting 403. An endpoint added next year is covered without anyone remembering to add it to the test.
- **One row, enforced by the database.** `shop_settings` is seeded by the migration and a check constraint pins the id (`id = '…'`), so a second row cannot exist even by hand; Respawn deletes it between tests, so the fixture puts it back, as it does for the SMS settings.
- **A pattern shared by C# and SQL.** `ShopContactRules.HandlePattern` is a public constant used by the regex in the entity and by `col ~ '…'` in the check constraint, so the code and the database cannot drift apart.
- **`Result<T>` refuses `null`.** An optional value that may be "nothing" is better kept as a plain `string?` checked before, than wrapped in `Result<string?>`, which throws on a null success.
- **Enums as strings, one property at a time.** `[property: JsonConverter(typeof(JsonStringEnumConverter<StaffRole>))]` makes `role` travel as `"Shop"` rather than `1`, and the generated TypeScript type becomes `"Staff" | "Shop"`.
- **Read the role from the token to avoid a flash.** The access token already carries the roles, so `GymArea` sends a shop admin to the shop before «me» answers; the unverified read is only for the screen, the API checks the signature on every request.
- **A unique index on an Identity table.** Identity allows many roles per user; `HasIndex(r => r.UserId).IsUnique()` on `IdentityUserRole<Guid>` narrows that to one in the database, written in `AppDbContext` because Identity's tables have no configuration class of their own. An index added over existing rows fails if they break it, so the server is checked with a read-only query first.
- **My notes:**

## 15.7j — «حضور من», the member's own attendance

- **One reading, two doors.** The trainer's «حضور» and the member's «حضور من» call the same `AttendanceReading.ReadAsync`; each handler only checks who may ask and what it may see (a student of mine, or myself). A test compares the two answers, so they cannot drift apart later.
- **Leave out by not asking, not by hiding.** The member's response has no `Outside` and no `MemberId` at all (`MyAttendanceResponse`), rather than the trainer's response with fields set to empty: what is not in the payload cannot leak through the browser's network tab.
- **Extract a component when a second page needs it.** `AttendanceMonth` and `MonthNavigator` came out of the trainer's page the moment the member's page needed the same view; before that, one page with the code inline was the simpler choice.
- **My notes:**

## 15.7e — Notes on sessions (یادداشت سانس)

- **Where a value lives decides what it drags along.** The standing note is a property of the session (beside `IsVip`), so every editor, copy and "a started session stays as it was" check carries it for free. The date's note could not live in the day's row: writing it would make the date "changed by hand" and cut it off from later patterns. So it is a row of its own, named by the session's date and times, as a booking is.
- **Normalize in the value's constructor.** `PlannedSession`'s `Note` property is initialized from the positional parameter through `SessionNoteText.Normalize`, so "  x " and "x" are the same session and a blank note is `null` everywhere, records' equality included. A get-only property means `with` cannot slip an untrimmed note past it.
- **A check constraint mirrors the Domain's normal form.** `note = btrim(note, ...)` and `note <> ''` hold in Postgres what `Normalize` does in C#, so a hand-written UPDATE cannot store a note the app would never write.
- **Read related data with the data it belongs to.** The date notes load inside `TrainerTimetable.DatesAsync`, so every response that already reads the timetable (four of them) gets `DateNoteOf(date, session)` without a new query in each handler.
- **Ask the Domain first, then the database.** `SetSessionNoteHandler` lets `SessionNote` refuse an ended session or a date out of range before checking that the session exists, so the trainer hears the real reason, not "no such session".
- **My notes:**

## 16.3 — Categories, products and photos (دسته‌بندی، کالا و گالری)

- **An aggregate owns its children.** Variants and photos change only through `ShopProduct` (`Update`, `AddPhoto`, `RemovePhoto`, `ReorderPhotos`), so the rules across them (how many, labels unique, positions without gaps) live in one class; EF Core reaches the lists through the private fields (`UsePropertyAccessMode(Field)`).
- **A child with its own Guid needs `ValueGeneratedNever`.** A photo added to a product already in the database is found through the product's list; with a key EF Core thinks it generates, a set key reads as "already saved" and the insert goes out as an UPDATE that changes 0 rows.
- **Deferred constraints.** `UNIQUE (product_id, position) DEFERRABLE INITIALLY DEFERRED` is checked at the commit, not row by row, so swapping two photos passes; EF Core cannot describe one, so the migration writes it by hand, and its violation arrives from the commit as a bare `PostgresException`, which `AppDbContext` translates like the others.
- **Files and rows cannot share a transaction.** The file goes first and is removed if the row fails; the row is deleted first and the file after. Whatever breaks in between leaves an unused file, never a row pointing at nothing.
- **Re-encode, don't trust.** The photo is decoded and only its pixels written again (WebP), so EXIF (the GPS position of a phone photo) cannot survive; the format is read from the bytes, not the file name, and the size from the header before any pixel is decoded, so a small file claiming a huge canvas is refused.
- **EXIF orientation.** Phones save the pixels sideways and write "turn a quarter" in EXIF; once EXIF is gone the turn must be applied to the pixels, with a canvas transform per orientation.
- **A package's licence can change between minor versions.** ImageSharp 3.1 was free, 3.2 stops the build without a key, and 3.1 has an advisory; SkiaSharp (MIT) replaced it. Read the licence and the advisories of the exact version.
- **Docker named volumes copy the owner of the image's folder.** `mkdir` + `chown` to the app user before `USER` in the Dockerfile lets a non-root API write to a fresh volume.
- **jsdom's `FormData` is not Node's.** A multipart upload cannot leave a Vitest test through Node's `Request`; the test stands one in, and the real multipart is proved by the API's tests and the browser walk.
- **My notes:**

## 16.4 — The shop on the site (ویترین)

- **A public read gets its own response shape.** `ShowcaseProductItem` has `InStock`, not the stock number, and no `Version` or `IsVisible`. Reusing the shop admin's record and "not showing" a field in the page would still send it to every visitor; what a stranger may know is decided by what the record holds, and a test reads the raw JSON to prove it.
- **Filter in the query, and answer a hidden thing like a missing one.** `Where(p => p.IsVisible)` runs in Postgres, so a hidden product never leaves the server; its page returns the same 404 as an unknown id, so the difference tells nothing.
- **Anonymous endpoints need a rate limit, sized for the real crowd.** `AllowAnonymous()` means anyone can call it as fast as the network allows. The limit is per address, and one mobile carrier address can be many phones, so it is generous (600 a minute): it stops a flood, not visitors.
- **A reverse proxy decides what of the API a host can reach.** In Caddy the public host has `handle /api/site/shop/*` (proxied) and `handle /api/*` (404): Caddy picks the more specific path, so nothing else of the API exists on that address. The API itself is one process; the hosts are views of it.
- **`AllowedHosts` and `header_up Host`.** ASP.NET Core refuses a request whose `Host` is not in `AllowedHosts` (400). Rather than add a third host on the server, Caddy sends the shop's requests on under the app's name; the visitor's address still arrives in `X-Forwarded-For`.
- **One Vite build, two pages (multi-page app).** `rollupOptions.input` with two HTML files gives `index.html` and `shop/index.html` sharing one `assets/` folder; each page loads only its own chunks. A router `basename` (`/shop`) lets the routes be written from `/`.
- **A single-page app needs a fallback for deep links.** `/shop/product/123` is not a file; the server must answer it with the page (`try_files {path} /shop/index.html` in Caddy, a small middleware in Vite's dev server), and the page's script must be named from the root (`/shop/main.ts`), not beside the address.
- **Theme by tokens, not by restyling.** The shop wears the public page's dark stone by overriding the CSS variables under `:root.shop`; `Alert`, `LoadingState` and every `bg-card` follow without a change.
- **Progressive enhancement.** The public page works with no API: the six shelves are in the HTML, and `site.js` swaps in the real products only when the answer arrives. Names go in with `textContent`, never `innerHTML`, because the shop admin types them.
- **Two parsers, one path: request smuggling by normalisation.** A reverse proxy and the server behind it must agree on what a path means. Caddy decodes `%2F` before matching and Kestrel does not, so one address can be "allowed" to the proxy and "forbidden" to the rule it was meant to enforce. The fix is to refuse what the two would read differently (an encoded slash), not to add more rules in the proxy. A browser never sends such a path, so only a raw request can test it.
- **A captured `fetch`.** `createClient` keeps the `fetch` it saw when the module loaded, so a test that stubs `fetch` later is not called; `fetch: (request) => fetch(request)` looks it up at each call.
- **My notes:**

## The «جدید» badge (before the 16.1–16.3 release)

- **Time-limited UI by a date, not a flag.** `NewBadge` compares the gym's today with a fixed "gone from" day, so it disappears a week after the release without a setting, a click or a new deploy; the leftover `newUntil` simply renders nothing.
- **ISO dates compare as text.** `"2026-11-20" < "2026-11-21"` is true as strings, because the format is fixed-width and ordered from year to day; no `Date` object, no time-zone slip.
- **The gym's day, not the browser's UTC.** At 00:30 in Tehran it is still the previous day in UTC; the test pins that moment to prove the badge goes at the gym's midnight.
- **`aria-hidden` for decoration inside a link.** A screen reader would read "کاربران سایت جدید" and every test and e2e that finds the link by its name would break; the badge is a visual hint, so it stays out of the accessible name.
- **My notes:**

## 16.9 The eNamad pages (in progress)

- **A static page next to a static page.** `contact/index.html` and `privacy/index.html` are plain files in `web/public-site`; Caddy's `file_server` answers a folder's address with its `index.html` and redirects `/contact` to `/contact/` by itself. No route, no build, and they keep serving while the API is down.
- **Relative links that work in two places.** The pages name `../site.css` and `../contact/`, so the same files open at `/contact/` on the server and at `/public-site/contact/` in development; an absolute `/site.css` would break the second.
- **Cache-busting by content fingerprint.** The Dockerfile appends `?v=<sha256 prefix>` to every file a page names; a new page has its own spelling of those names (`../site.css`), so the `sed` needs a second pattern, and the e2e checks the fingerprint is there.
- **Facts that must match a document live in one place per medium, and say so.** The eNamad compares the site's address, postal code, landline and email with the applicant's papers; each copy (the public page, the two pages, the shop's React footer) carries a comment that it changes only with those papers, and a test pins the values.
- **A privacy page is a claim about the code.** Each line says only what the system really does (what the sign-up keeps, who sees an order, the one cookie of the app), so a future change to any of those means a change to the page.
- **One template, many static pages.** The three later pages were made from the privacy page by a throwaway script that swapped the title, the canonical address, the comment and the `<main>`; with no build step for the public site, that keeps the bar and the foot identical without adding a templating tool to maintain.
- **Write a promise only if the system keeps it.** The first draft of the terms said "the photos are of the item itself" and "stock is updated daily": nothing in the code guarantees either (the shop admin types both), so they came out. Legal pages are read as commitments.
- **My notes:**

## 15.7k — «ویرایش دوره» and asking before «تمدید»

- **Removing a child from the aggregate's list deletes it.** `CoachingPeriod.LinkId` is a required foreign key, so a period taken out of `TrainerLink._periods` is an orphan, and EF Core turns it into a DELETE on save. The rule lives in `TrainerLink.SetDaysLeft`; the handler never calls `Remove` itself.
- **Respect a check constraint by splitting, not by loosening it.** A period is at most 84 days (`ck_coaching_periods_at_most_84_days`). Moving the last day later than that writes the rest as a new period right after it, so the table's rule stays as strict as before and the history still reads as periods.
- **One helper, two callers.** Cutting the fixed program after a last day moved from `RenewCoachingPeriodHandler` to `CoachingPeriods.CutAfterAsync`, because «ویرایش» that ends the coaching earlier needs exactly the same cut. Two copies would drift apart.
- **The audit log comes free with the change tracker.** `AuditLogInterceptor` writes a row for every insert, update and delete in the same save, so "the change is in the audit log" needed no new code, only a test proving the period rows are there.
- **A confirmation that follows a form is a controlled dialog.** The site's `ConfirmDialog` opens from its own button and says yes in red, for things that cannot be undone. Here the question opens after the days are typed (`asking` state), so a small `PeriodQuestion` takes `open` from the page and says yes in the plain colour.
- **Playwright route patterns can catch your own source files.** In the Vite dev server the sources are served from `/@fs/.../src/site/api/...`, so a `**/api/**` mock answered the app's own modules. Matching `url.pathname.startsWith("/api/")` mocks only the API.

## 6.5.39 — A free plan, given by the Owner (پلن رایگان)

- **Store the meaning, not a symptom.** A free plan has price 0, but so does a plan sold while the session price was 0. The `is_free` flag says what the Owner did; the reports read the flag, never `price = 0`, so a cheap sale is never mistaken for a gift.
- **A second factory instead of a parameter.** `Subscription.CreateFreeMembership` sits beside `CreateMembership`: each says plainly what it makes (one needs a price list, the other a reason), and neither grows an `isFree` switch that every caller must think about.
- **One check constraint for a pair of columns.** `(is_free AND price = 0 AND reason) OR (NOT is_free AND reason IS NULL)` keeps the flag and its reason from ever disagreeing, whoever writes the row; the old rows pass because the new column's default is `false` and their reason is empty.
- **Narrowing a group's policy on one endpoint.** The sales group admits Staff and Owner; `.RequireAuthorization(Policies.OwnerOnly)` on the free endpoint adds a second policy, and ASP.NET Core requires every policy it finds, so Staff get 403 there and nowhere else.
- **"Left out" is a rule per figure, written in the query.** New members, renewals, conversions, plans today and plans sold each got `!plan.IsFree` where they read plans; the reminders kept counting a queued free plan as "the next plan", because there the question is "has the member something after this one", not "did they pay".
- **The latest of a group, by its own aggregate.** «رفته» needs "was the member's latest plan a free one": since a member's plans never overlap, the latest end date belongs to one plan, so comparing `MAX(end_date)` with the latest end date among the free ones answers it inside the same `GROUP BY`.
- **A migration test from the day before.** `AddFreePlansMigrationTests` migrates a fresh database to the previous migration, writes that day's rows in plain SQL, then runs the new one: the proof that the server's real plans come through unchanged.
- **Your own API next to someone else's.** With the developer's API holding the Debug build and port 5134, this task's API ran from the Release build on 5144 against a scratch database with the fake SMS sender, and the types were generated from it: nothing reached the real database or a real phone.

### From the locker box, and the members' tag (1405/08/29)

- **A role rule inside an endpoint both roles may call.** Check-in is front-desk work, so its endpoint admits Staff; only the free plan inside it is the Owner's. A policy cannot see the request body, so the handler asks `ICurrentUser.IsOwner` first and returns `Error.Forbidden`, which the API maps to 403 like a policy would. The trade-off: the rule now lives in code a test must cover (it does), not in the endpoint's declaration.
- **One transaction, one more kind of sale.** The box already sold a single visit or a plan together with the check-in (6.5.7). The free plan became a third `CheckInSaleKind` going through the same `SellAsync`, so "no visit, no plan" holds for it without new code: a refused check-in rolls the free plan back too.
- **A form that does not know what happens next.** `FreePlanForm` used to call the API itself. Now it validates and hands `{sessionCount, reason}` to `onSubmit`: the profile sells it at once, the locker box shows a confirmation first. The same form, two flows, no flag.
- **A tag is a query, so the filter is free.** «پلن رایگان» is `OnFreePlan` in `MemberListRows`, worked out by the database before paging, like «پلن تمام‌شده»: the row shows the property and the filter `Where`s on it, so the two cannot disagree. "The plan the list shows" in SQL is "the first live plan by start date": plans never overlap, so the active or frozen one starts first and a queued one after.
- **A rule in one domain method reaches every caller.** "No absence SMS and no welcome back on a free plan" is one `!plan.IsFree` in `SmsAudience.IsAbsenceDue` and one `visitOnFreePlan` in `EarnsWelcomeBack`. The welcome back is checked when the check-in asks for it and again when the job sends it, and both go through the same method, so neither path can forget the new rule.
- **Measure, don't guess, at phone width.** An eighth filter button looked like it might fit; a Playwright run at 360px said it stuck out 56px. The fix (two lines on a phone) only touches `max-lg:` classes, so the computer's screen stays as it was.
- **Logical sides follow the box's own direction.** The map's zones are `dir="ltr"` so locker 1 stays at the left, as on the wall. Inside them `end-0` is the right (where «بدهکار» hangs) and `start-1` the left (where the free plan's star sits), the opposite of the rest of the right-to-left page. The rule "never `left-`/`right-`" still holds: the direction is said once, on the zone, not on every tag.
- **Size a mark from the size its box already has.** The map sets `--door-size` once; the star reads it, `clamp(0.5rem, var(--door-size) * 0.15, 0.75rem)`, so it is 12px on a 96px door and 8px on a 53px one with no breakpoint. A breakpoint would follow the screen, but a door's width follows the map, which the side menu and the zones also take room from.
- **Measure before choosing a look.** The word «رایگان» looked fine at 1920; Playwright's measured boxes said it ran 28px into «بدهکار» at 1366. Numbers per width made the choice the developer's (a star, no legend line) instead of a guess.
- **My notes:**

## 15.7l — «شاگردان من»: active and inactive

- **Derive a state, do not store it.** "Inactive" is only "the period's last day is before today", which the list already carries (`periodEndsOn`). Working it out on the screen (`isActiveStudent`) means no new column, no nightly job to flip a flag, and a «تمدید» brings the student back the moment the list is read again.
- **One predicate, every place that counts.** The page's title, its two lists and the home's card all call the same `isActiveStudent`, so the numbers cannot disagree; a second copy of "over means inactive" in the card would drift the first time the rule changes.
- **A disclosure is a button with `aria-expanded`.** The closed part is a plain `<button aria-expanded aria-controls>` over a list that renders only when open; a screen reader hears "collapsed/expanded", and the tests find it by role and name («غیرفعال (۲)») instead of by class.
- **Search must not hide what it found.** A match inside a closed part would look like "nothing found", so while a search is typed the part opens by itself (`inactiveOpen || searching`) without changing what the trainer chose to keep open.
- **My notes:**

## 15.7m — The new on-time window

- **A rule worked out, never stored, changes the past for free.** Attendance is read from the desk's check-ins each time (`PresenceRules.Mark`), so moving the window from "up to 15 after" to "15 before to 5 after" needed no migration and no back-fill: last month reads by the new rule the moment the code is out. The trade-off is that nobody can see what the old rule said about a day.
- **A state of its own beats a flag on another state.** "Early" could have stayed `OnTime` with minutes beside it, but then the badge would read «به‌موقع» next to «زودتر از موعد». `SessionPresence.Early` makes the compiler list every place that must decide what early means: TypeScript's `Record<SessionPresence, …>` refused to build until the labels and colours had it.
- **Name the question, not the list.** "Present" was written as `OnTime or Late` in two places; adding Early would have meant finding both. `IsPresent()` is one extension method that the day's counts and «مرخصی داشت» both call.
- **Two constants for two edges.** `OnTimeBeforeMinutes` and `OnTimeAfterMinutes` say which side of the start each number is on, where one `OnTimeMinutes` could only ever describe one side.
- **Test the edges, including seconds.** 12:44 vs 12:45 and 13:05 vs 13:06 pin the window; 13:05:40 proves whole minutes are compared, as the desk shows them.
- **My notes:**

## 15.7n — The SMS of the period's last days (پیامک پایان دوره)

- **Name the event, and let a unique index keep it once.** "Once per last day" is the pair (trainer link, last day) in two new columns of `notifications`, with a partial unique index on it for this kind only. A «تمدید» or «ویرایش» makes a new pair, so the new last day earns its own SMS with no flag to reset; a second run, or two at once, cannot pay twice because the database refuses the row.
- **Postgres cuts identifiers at 63 characters.** The first index name was 65, so Postgres stored a shortened one and the test that checked the constraint's name failed. Keep constraint names short, and test them by name: that is how the cut was caught.
- **A column added to a table that already has rows needs a value for them.** `coaching_period_ending_days` is `NOT NULL`, so the migration's `AddColumn` gives it a default. EF scaffolded `0`, which breaks the 3–14 check; it was hand-edited to `7`, the number the developer chose, so the server's one row is valid at every step.
- **One exception, written where the rule is.** Every SMS number starts empty, except this one, which the trainer's mark reads even when the SMS is off. `CheckThreshold` refuses an empty number for this kind only, so the entity, the validator and the page all say the same thing from one line.
- **The query narrows, the domain decides.** The run asks Postgres for open links whose latest period ends in the window (a `let` with `FirstOrDefault` becomes a lateral join); `SmsAudience.CoachingDaysLeftToText` then applies the rule (the last period longer than *N*) and gives the real days left, unit tested without a database.
- **Count what the message costs.** The accepted text is 137 characters, three SMS parts; a test pins the parts so a wording change that adds a fourth cannot pass unnoticed.
- **Forwarded flags.** With Microsoft.Testing.Platform, `dotnet test -nologo` passes `-nologo` to the test app, which refuses it and reports "Zero tests ran": not a code problem, a flag in the wrong place.
- **My notes:**

## 15.7o — «درخواست تمدید»

- **Keep the context a later rule needs.** A decline is shown "while the last day is the one asked about", so the request stores `PeriodEndsOn` when it is made. Without it, the screen could not tell a decline about this period from one about a period the trainer has since renewed or edited.
- **One request per link, held by the database.** `ux_renewal_requests_one_pending_per_link` is a partial unique index (`WHERE status = 'Pending'`): many old requests per link, never two waiting. The handler also checks under the coaching lock, so a double press returns the one already there instead of an error.
- **Find every door before you lock it.** "Ending the coaching closes the request" meant listing every place a link ends (`TrainerLink.End` is called in four handlers) and closing it in each, through one helper (`RenewalRequests.CloseForEndedLinksAsync`), with one integration test per door.
- **The server decides what the screen offers.** «مربی من» sends `canAskRenewal` and `renewal` worked out by the domain's `RenewalRequest.CanAsk` and `ShowsDecline`, the same code that refuses a request asked too early. The screen only draws them, so the button and the rule cannot disagree.
- **Enums are numbers in JSON unless you say otherwise.** The first test read `"renewal": 1`. This project turns an enum into its name per property (`[property: JsonConverter(typeof(JsonStringEnumConverter<T>))]`), so the generated TypeScript type is `"Pending" | "Declined" | …` and not a bare number.
- **A file of components exports only components.** ESLint's `react-refresh/only-export-components` refused `renewQuestion` beside `PeriodQuestion`, since Vite's fast refresh reloads such a file as a whole. The text helper went to `period.ts` with the other period functions.
- **A modal hides the page behind it, from tests too.** Radix's `Dialog` marks everything outside it `aria-hidden` while it is open, and Playwright's `getByRole` skips hidden elements. So `expect(heading).toBeHidden()` passed the instant «بله، تمدید» was pressed, before the server answered, and the e2e test reloaded the member's page too early ("۷ روز مانده" in place of "۳۷"). Waiting for the dialog to close first, which happens only once the answer is back, makes the next step wait for the server.
- **My notes:**

## 15.7p — The inactive students' card, the profile, every visit in the month

- **One fact, one place.** The first build showed a visit at another hour twice over: as «بعد از سانس آمد» on the session and as a «خارج از سانس» row beside it, which needed a `HashSet<(DateOnly, DayVisit)>` to stop it showing twice. The developer's rule settled it: a day with a session is told by that session alone (early, on time, late, «خارج از سانس», absent), and only a day with no session gets visit rows («روز دیگر»). The set, the tuple and the visit kinds all went. Two overlapping ways of telling the same visit had needed glue code; one needs none.
- **Ask with examples, then build.** "Remove «بعد از سانس»" was read once as "a missed session is absent", when the developer meant "rename it «خارج از سانس» and widen it to the whole day". A small table of cases (came 10:05, only 20:00, only 07:00, not at all, a day with no session) was what made the rule unambiguous; it is now in §15 in the same shape.
- **Replacing an enum member is safe when nothing stores it.** `SessionPresence` is worked out on every read, never saved, so swapping `CameAfter` (7) for `OutsideSession` (9) needed no migration and no data fix. The compiler, and TypeScript's `Record<SessionPresence, …>` after `gen:api`, listed every place to decide. The number 7 is left unused, with a comment, so an old log never means something else.
- **An old address should fail soft.** A bookmark of `/today?show=cameAfter` now names no filter; `parseDayFilter` returns `null` for anything unknown, so the page simply shows everyone.
- **Adding a field to a positional record breaks every `new`, and that is useful.** `AttendanceTotals` gained two numbers with no default values on purpose: the compiler then listed every test that built one, so each had to say what it expects, instead of silently getting zeros. `with { SessionDayVisits = 1 }` then compared the trainer's totals to the member's in one line.
- **One table from badge colour to box colour.** `toneOf(variant)` turns the badge colour a state already has into its box colour, so a box can never disagree with the rows under it; adding «روز دیگر» was one variant, its badge and its box at once.
- **See-through colours take the colour of what is behind them.** `bg-success/15` looked clean on a white card and muddy on the page's tinted background. `color-mix(in oklab, var(--success) 16%, var(--card))` mixes with the card's colour instead, so the box looks the same wherever it sits, light or dark. Tailwind writes it as an arbitrary value, `bg-[color-mix(in_oklab,…)]` (underscores for spaces).
- **Where a helper lives decides what gets downloaded.** `studentsOf` first sat beside the list pages; the home importing it would have pulled those lazy pages into the first download (15.7c). In `period.ts`, which the home already loads, it costs nothing.
- **A static route segment beats a parameter.** `/students/inactive` and `/students/:memberId` both match "inactive"; React Router ranks the static segment higher, so no order or guard is needed.
- **A fast-forward merge needs no second test run.** `main` had not moved since the branch was made, so merging only moved the `main` label onto the tested commit: the same tree, byte for byte. A real merge commit (main changed meanwhile, or 6.5.39 joining) makes a new tree that was never tested together, and needs the full run again.
- **Today's `scp` does not expand `{a,b}` on the server.** Since OpenSSH 9, `scp` speaks SFTP, where no remote shell reads the path, so `host:/dir/{x,y}` is looked up literally and "No such file". Name each remote file as its own argument.
- **My notes:**

## 15.7q — «آمدند، بدون سانس» without the inactive students

- **A rule on a past day needs a date, not "now".** "Inactive" was so far read only for today (the period's last day before today). The day page also shows earlier days, so the rule became `TrainerLink.IsInactiveOn(day)`: a period ended before that day and none holds it. Asking "on which day?" also covered the gap between a period's end and a late «تمدید», which a plain "last day < day" would have got wrong.
- **Load the children when the rule reads them.** `IsInactiveOn` reads `Periods`, which EF Core fills only with `.Include(link => link.Periods)`. Without it the list is empty, the method says "active" for everyone, and no error tells you. The integration test with an inactive student is what catches a missing `Include`; a unit test cannot.
- **A test that pins a "no" pins a decision, too.** The lockers test said the legend must *not* explain the star (the developer, 1405/08/29). When the developer asked for it, that test would have failed the new line, as it should: changing a decision means changing its test on purpose, not by accident.
- **My notes:**

### The free plan's orange door and the one-line legend (6.5.39, 1405/09/05)

- **A colour of its own, not a borrowed one.** The star first took the guest's blue, which a guest's whole door already wears: two meanings, one colour. A token of its own (`--free-plan`, with `--door-free-plan` for the tint) and a Badge variant made the free plan one colour everywhere, and changing it later is one line per theme.
- **A new state is a new key in every `Record<LockerState, …>`.** Adding `freePlan` to the union made TypeScript list every map that must say something about it (door style, change ring, legend swatch, counts). The order of the `if`s in `lockerState` is the rule: guest, then cardio, then single visit, then free plan, so a cardio visit on a free plan stays yellow, as decided.
- **Container query units size things by their box, not the screen.** `container-type: inline-size` on the legend's wrapper makes `1cqw` a hundredth of its width; `min(12px, 1.2cqw)` is full size from 1000px of room and shrinks in step below it. Text, gaps and small doors shrink together, so the line always fits, whatever the sidebar and the window leave. A container cannot measure itself, so the sizes sit on its children (the gaps on the list inside it).
- **Hide visually, keep for screen readers.** `lg:sr-only` takes the title off the screen on the computer but leaves the heading for a screen reader and for every test that finds the page by it; `hidden` would have removed it from both. Its wrapper became `lg:contents`, so no empty box keeps a gap.
- **Say it once.** On an orange door the state already reads «پلن رایگان»; adding it after the name too made a screen reader say it twice, so the label leaves it out there, while the hover (which never names the state) keeps it.
- **My notes:**

## 6.5.40 — The last entry of each day (آخرین ورود)

- **A setting the Owner changes lives in the database, not in configuration.** `Gym:ClosingTime` is in `appsettings.json` because only a release changes it; the last entry changes whenever the Owner wants, from a screen, so it is a one-row table like the prices (`PriceList`): a fixed id with a check constraint so there is never a second row, `xmin` so two saves cannot overwrite each other, and the audit log for free because it is an entity like any other.
- **Read the clock once when a rule needs two parts of it.** The rule needs the day of the week and the time together. Calling `Today()` and then `TimeOfDay()` reads the clock twice, and at midnight they can disagree (Saturday's date with Sunday's 00:00). `IGymCalendar.Now()` returns both from one reading.
- **Put the time behind the interface the tests can replace.** The check reads the time from `IGymCalendar`, not straight from `TimeProvider`. The integration tests then pin a calendar to "21:01 today in Tehran" (as the booking tests already did) while tokens and timestamps keep the real clock, so "after 21:00" is true whenever the suite runs.
- **Ask first, before anything is changed.** The three ways in check the last entry before they read, lock or sell anything. A check-in that carries a sale is then refused with nothing sold, and the order makes that obvious, without depending on a transaction rolling back.
- **The database repeats the rule.** `ck_last_entry_schedules_times` refuses 03:07 or 21:00:30 even from a hand-written `UPDATE`: `BETWEEN TIME '12:00' AND TIME '22:55'`, the seconds checked with `date_trunc('minute', t::interval) = t::interval`, and the five-minute step with `extract(minute FROM t)::int % 5 = 0`. The C# builds the SQL from the same constants as the entity, so the two cannot drift.
- **Compare by the minute.** "Last entry 21:00" means 21:00:59 is still 21:00. The entity compares `new TimeOnly(hour, minute)`, and the frontend compares `"HH:mm"` strings, which sort correctly as text on a 24-hour clock.
- **Ask `Intl` for the gym's clock, not the computer's.** `Intl.DateTimeFormat` with `timeZone: "Asia/Tehran"`, `weekday: "long"` and `hourCycle: "h23"` gives the day and the time in Tehran whatever zone the desk's computer is in; `h23` (not `hour12: false`) avoids some browsers writing midnight as 24:00.
- **A shared constant goes in its own file.** `OnSwitch` and `selectClassName` moved out of the files that had them, so both pages use one look. A file that exports React components and also a constant loses fast refresh, which is why `selectClassName` sits in `ui/selectBox.ts`, like `dialogActions.ts`.
- **A test must look up a row again after the form rebuilds.** The form is keyed by `version`, so a save makes a new form. `saveRowOf("ذخیره")` taken before the save points at the old one, which is no longer on the page; the test finds the message first, then the row.
- **Security warnings can turn the build red without any change of ours.** New NuGet advisories (NU1902/NU1903) are errors here, as every warning is. The fix is the patched version, not hiding the warning: the Microsoft packages to 10.0.16, and `Microsoft.Bcl.Cryptography`, which comes in through IdentityModel, pinned to 10.0.16 with central transitive pinning, like Newtonsoft.Json before it.
- **My notes:**

## 6.5.41 — Old debts paid, under the sales totals (پرداخت بدهی قبلی)

- **Two figures can answer two questions about the same money.** «دریافتی» follows the sale: what the day's sales have brought in, whenever they were paid. The drawer follows the moment: what came in that day, whatever it was for. Neither is wrong. For today they meet, so «دریافتی» + «پرداخت بدهی قبلی» is the drawer. For a past day they part: «دریافتی» has grown with every later payment on that day's sales, and the sum would be more than the drawer held. So «دریافتی با بدهی قبلی» is not computed as a sum; it is asked the drawer's question directly (money by `PaidAt`), and «دریافتی» keeps the meaning it already had.
- **Show the developer the case where the numbers part.** The first version added the two tiles up, which is right for today. Walking a past day on the demo data showed 25,000 more than that day took in; showing that one number let the developer decide what the tile is for, instead of me guessing.
- **Reuse the query that decides what a sale is.** The older sales come from `SaleRows.Matching`, the same query the list and the totals use, with the dates moved (`query with { From = null, To = from - 1 }`). The kind, the member, «وضعیت پرداخت» and «cancelled counts toward nothing» then hold for the new figure too, with no second copy of those rules to drift.
- **`with` on a record makes a changed copy.** `SalesTotalsQuery` is a positional record, so `query with { From = null }` is a new query with every other filter kept. The original stays as it was, which matters because the same handler still needs it for the first three figures.
- **A subquery the database runs, not a list in memory.** `saleIds.Any(id => id == payment.SubscriptionId || …)` stays an `IQueryable`, so EF Core writes one SQL statement with `EXISTS (… UNION ALL …)` instead of loading every older sale's id into C# and sending them back as a long `IN (…)` list.
- **One helper, two questions.** `TakenInRangeAsync(sales, range)` sums the money taken in a range's dates on whichever sales it is given: the older ones for «پرداخت بدهی قبلی», all up to the range's end for «دریافتی با بدهی قبلی». The two figures differ only in which sales they look at, and the code says exactly that.
- **Money is computed where it is exact.** The browser never adds money (§13: no amount is held as a JavaScript number), so the API returns every figure itself, and the page only formats it.
- **Testing Library reads an element's own text.** `getByText("پرداخت بدهی قبلی")` matches the `<dt>` even with the «جدید» badge inside it, because the matcher reads only the element's own text nodes, not its children's. So the existing `getByText(label).nextSibling` checks kept working after `StatTile` got a `badge`.
- **My notes:**

## 6.5.42 — A payment that waited for a void (پرداخت هم‌زمان با ابطال)

- **What was read before a lock is a rumour.** The handler read the هوازی, waited for the lock, and then trusted what it had read. A void that finished during the wait was not seen. After a lock, read again whatever the decision stands on.
- **Make the bad order happen, do not hope for it.** The test takes the lock itself, waits until Postgres says a request is waiting for it (`pg_stat_activity`, on a connection of its own), makes the change and lets go. The race then happens every time, so the test is red without the fix and never red by luck.
- **My notes:**

## 6.5.43 — A cancelled plan is not unpaid (پلن لغوشده بدهکار نیست)

- **A calculated value answers one question only.** `PaymentStatus` compares what was paid with the price, and for a cancelled plan that is correctly `Unpaid`. "Does somebody owe this?" is another question, and a cancelled plan's answer is no. The screen had used the first to answer the second.
- **A button should be offered by the rule that will judge it.** The API refused the payment, so no money could go wrong, but the desk was invited to do something impossible. The condition on the screen now says what the entity says.
- **My notes:**

## 15.7r — The trainer's app for coaching, and the member welcomed when they ask

- **Refuse on the server what the screen hides.** Hiding «انتخاب مربی» from a trainer is only half the rule: a typed `/trainers` or a direct API call would still work. `CoachingAccess.PickingMemberAsync` refuses it in the two handlers (`Coaching.TrainerCannotPick`), so the page, the route and the API cannot disagree.
- **Queue after the commit, decide again when sending.** The welcome SMS is queued only once the request is saved, so a failed save sends nothing; the Hangfire job then checks everything again (still waiting, trainer and member still active, switch still on, inside 08:00–22:00), because minutes or a night may pass between the two.
- **Write the row before you send.** `SendCoachingWelcomeHandler` writes the notification as `Pending` first; the partial unique index (member, trainer, day, per kind) refuses a second row, so a double press or a retried job cannot pay for two SMS.
- **Widening a check constraint is drop and re-add.** Postgres cannot alter a check constraint in place, so the migration drops `ck_notifications_kind` and its two neighbours and adds them back with the new kinds. Every existing row still passes, which is what "never refuse existing rows" asks.
- **Name the recipient by the kind, not by a column.** `SmsRecipientNames` used "has a trainer id" to mean "goes to the trainer"; the new kinds have a trainer id but go to the member. Asking the kind instead (`TrainerRequest` with a trainer) fixed the history page, and a test caught it.
- **One screen, two homes.** `MemberCards` holds the member's area once; the plain member's home and the trainer's «اشتراک و سوابق من» both draw it, with `isTrainer` hiding «مربی من». Moving the card list into one component kept the two from drifting.
- **A date-bound badge is not a test's business.** The «جدید» badge shows until a date, so a test asserting it would start failing a week later. Its own tests fix the clock (`vi.setSystemTime`); the card's tests leave it out.
- **My notes:**

## 15.6d — The student picks their sessions, the trainer confirms (برنامه‌چینی شاگرد)

- **A request that holds nothing.** The student's pick is its own record (`ScheduleRequest`) and holds no place while it waits. The room is counted twice: when it is sent (to refuse a full session at once) and when the trainer confirms (since others may have filled it meanwhile). Reserving at send time would block other students for a pick that may be declined.
- **Reuse the path that already saves, do not copy it.** «تأیید» calls the same `FixedScheduleChange.ApplyAsync` as the trainer's own «ذخیره برنامه»: from now, whole or nothing, today's started sessions kept. A second copy of that logic would drift the first time one of them changed.
- **Check by writing, then roll back.** `ApplyAsync` writes the new program and counts the fit inside the transaction. When a date is full the handler returns without committing, so nothing stays. The database's own count under the trainer's lock is the truth, not a guess made before writing.
- **One waiting per link, in the database.** A partial unique index (`WHERE status = 'Waiting'`) makes "a new pick replaces the old one" a rule Postgres enforces too. The handler closes the old pick (Replaced) and saves before adding the new one, or its own insert would hit the index.
- **Every way out has a name.** A pick can close eight ways (accepted, declined, cancelled, replaced, superseded, permission stopped, link ended). Each one is a status of its own, so the audit log and later screens can tell "the trainer said no" from "the trainer did it himself".
- **Close what depends on a link where the link ends.** Every handler that ends a link already called `RenewalRequests.CloseForEndedLinksAsync`; the picks' twin sits right beside it. Putting new clean-ups next to existing ones keeps one place to look.
- **A record type and a class with the same name collide.** A static class `SelfPick` next to a record property `SelfPick` made `SelfPick.ForMemberAsync` resolve to the property (CS0120). Renaming the class (`StudentPicks`) is clearer than qualifying every call.
- **Test fixtures must follow the API's shape.** `undefined !== null` let the new card render with no data in old Vitest fixtures that lacked `selfPick`. The fix was adding the field to the fixtures (the API always sends it), not loosening the page's check.
- **My notes:**

## 15.7s — «شاگردان قبلی» (past students)

- **A mark, not an end.** Moving a student to «شاگردان قبلی» is one nullable date on the link (`MovedToPastOn`), not a new status or a closed link. The link keeps everything it did (sessions, «تمدید», «پایان مربی‌گری»), so no other handler had to learn about the new group; only the lists read it.
- **Let the rule that changes the state clear the mark.** `TrainerLink.Renew` sets `MovedToPastOn` back to null itself, so every way of renewing (from «برنامهٔ ثابت», from a «درخواست تمدید») brings the student back without each handler remembering to.
- **Reuse the existing rule for "inactive".** `MoveToPast` asks `IsInactiveOn(today)`, the same rule 15.7q wrote for the day page, so "inactive" means one thing on the server and the screen (`studentPartOf`) cannot drift from it.
- **Idempotent actions need no confirmation.** Moving a student back and forth changes nothing that cannot be undone with one tap, so neither button asks first; a second move keeps the first day, as a second deactivation changes nothing.
- **REST verbs for a toggle.** `POST …/past` puts the student there and `DELETE …/past` takes them out: one resource, two verbs, instead of two action URLs.
- **Mock only the API's own paths.** A Playwright route on `**/api/**` also caught Vite's module `src/site/api/siteAuthFetch.ts`, so the app never loaded; matching `url.pathname.startsWith("/api/")` mocks the server and nothing else.
- **My notes:**

## 15.7t — «برترهای ماه» (the month's top students)

- **Work out what changes, keep what was told.** Attendance is never stored, because it must follow the desk (a cancelled check-in changes it at once). An award is different: once a student is told "you were first", that fact must not move when someone fixes a check-in later. So the order is worked out (`TopStudentsReading`) and the *announcement* is kept (`MonthlyTopStudent`); the trainer's page reads the kept rows for a month told and works out any other month.
- **A run marker makes a job idempotent.** `TopStudentsRun` has one row per month under a unique index. The nightly job looks for it first and writes it in the same transaction as the awards, so a second run (or a retry, or two at once) tells nobody twice, and a month with no award is still "done" and never told late.
- **A nightly job that catches up.** The job runs every night and does something only in a month's first 7 days. A night the server was down is made up the next night, without depending on Hangfire's missed-run behaviour, and a month whose first week passed before the release is never told.
- **Compare fractions without dividing.** 20 of 30 is more than 66 of 100, though both read 66%. `Better` compares `a·d` with `c·b` in `long`, so rounding never decides a place; only the screen rounds, and down, so nobody reads 100% unearned.
- **Standard competition ranking.** A student's place is one plus how many are strictly better. Two equal firsts both get 1 and the next gets 3, the way sports tables do it, with no special case for ties.
- **A value object for a calendar month.** `JalaliMonth` is a `readonly record struct` with `IComparable` and the comparison operators: two numbers that know their first and last Gregorian day and their neighbours. The rules talk about "Azar" instead of passing two dates around, and storage still stays Gregorian plus two plain numbers.
- **Share one reading, not two copies.** The ranking marks each session with the same `PresenceRules.Mark` / `MarkOnLeave` and the same "gone from the timetable is cancelled" rule as the student's «حضور», so the month the trainer sees and the top three can never disagree.
- **Generated numbers may be strings.** The API's JSON reads numbers from strings too, so openapi-typescript types an `int` as `number | string`. The page takes each through `Number(...)` at the edge, as the rest of the site does.
- **Only components in a component file.** ESLint's `react-refresh/only-export-components` refused a helper exported beside a component (Vite's fast refresh needs component-only modules), so the card's sentence moved to `topPlaces.ts`.
- **Queue side effects after the commit.** The night's run commits the places first and only then asks Hangfire for the first place's SMS (`TopStudentSms.QueueAsync`). Queued inside the transaction, a job could start before the commit and find no place, or a rollback could leave a job for a place that never existed.
- **The job checks everything again.** The SMS goes at 10:00, hours after the run, so `SendTopStudentSmsHandler` reads the switch, the hours and the member again; what was true at 00:30 may not be at 10:00.
- **A date column as a "per month" key.** The notifications table already has `report_date`; storing the Jalali month's first Gregorian day there lets one filtered unique index (`kind = 'TopStudent'`) hold "one per student, trainer and month" with no new column.
- **Regenerate a migration that never left the machine.** `AddTopStudents` was still pending everywhere, so it was removed and added again with the SMS changes: one migration per task. A migration already applied on the server is never edited; a new one is added.
- **My notes:**

## Review of the batch 15.7r, 15.6d, 15.7s, 15.7t (1405/09/26)

- **A lock order is a rule for every handler, not just the new one.** `SetStudentSchedule` took only the trainer's lock, while «تأیید» took the coaching lock first and then the trainer's. Two saves at once could then fail with a 500. Every handler that needs both now takes the coaching lock first, so no two of them can wait on each other.
- **A validator's rules run on, even after one fails.** FluentValidation checks every rule of a property by default, so `.NotNull().Must(list => list.All(...))` still ran `Must` on a null list and threw (a 500 instead of a 400). `.Cascade(CascadeMode.Stop)` stops at the first failure.
- **A test that reads the real clock fails at some hours only.** The API in the tests runs on the real time, so an SMS asked for after 22:00 is due at 10:00 the next morning. A test that expected "now" passed all day and failed at night. It now checks only what does not depend on the hour. Where the hour matters, the handler is called with a `FakeTimeProvider`.
- **An interim rule with a name and a way out.** Making a pick hold its places is the real fix (15.6g), but it is a bigger change. Until then, `BookingRules.WithDatesLeft` drops a picked day that never comes again before the period's end. It is one small pure function with its own tests, and the comment says it goes when 15.6g lands.
- **A rollback is only as safe as the oldest reader.** A notification's kind is stored as text and read back into an enum. An older version that meets a new kind such as `TopStudent` cannot read that row. "Additive migration" is therefore not the whole story: rolling back is safe only while the new switches have written nothing.
- **My notes:**

## 14.1 — A trainer's card in the app (کارت مربی)

- **Do not store what can be worked out.** The hours on the card come from the weekly pattern and the active students from the links, each read when the page opens. Typed by hand on the public page, the first trainer's hours had already drifted from his own timetable; computed, they cannot. Only what no table knows (title, specialty, years, certificates, photo) is stored.
- **A value object for values that travel together.** `TrainerProfile` groups the four texts, so `Trainer.Describe(profile)` checks them in one place, instead of four more parameters on every method.
- **Three columns, all or none.** A photo is an id, a width and a height. The database holds "all three or none" with `num_nonnulls(photo_id, photo_width, photo_height) IN (0, 3)`. The first version, written with `=` and `OR`, let a photo without a size through: a comparison with `NULL` is neither true nor false, and a `CHECK` refuses only *false*.
- **A new id for every photo.** Replacing a photo makes a new id and address, so the old address can be cached for a year with no way to show a stale picture.
- **Save the row first, then delete the old file.** If the delete fails, a file nobody points to stays on the disk (harmless); the other order could leave a trainer pointing at a file that is gone.
- **An `<img>` sends no token.** The API's sign-in is a header, which only `fetch` can add. So the photo is open to whoever knows its unguessable id, and the site's address answers only for a trainer now. Personal photos (15.10) will need more than this.
- **Concurrency tokens move with every write.** Saving a photo changes the row's `xmin`, so the open form's version would be refused as "changed by someone else". The photo's answer carries the new version, and the form keeps the trainer *as last saved*.
- **A version vouches for everything on the row.** Taking the photo's new version also said "I have seen the name, phone and texts as they are now", which was false when another tab had changed them, and the next save put the old ones back. The form now takes the version only when the rest of the answer is what it already shows (`withNewPhoto`); otherwise it keeps the old one, so the server's check still works.
- **Do not repeat a question whose answer cannot change.** React Query retries a failed read once. For a 404 that only delays «پیدا نشد» by a second, so the card's query had `retry: false`. That was too wide: a request dropped on a weak mobile line is not an answer at all. Now only a 4xx, which *is* the server's answer, is not asked again.
- **A mutation's state can be read outside the component that runs it.** The photo field uploads, but the buttons that must wait are its parent's. A `mutationKey` names the upload and `useIsMutating` counts those under way anywhere, so the form knows without a callback passed up for "started" and "finished".
- **An extra may fail quietly; the main thing may not.** The trainers' photos on the member's home are an extra beside «انتخاب مربی». When their list cannot be read, the card shows nothing in their place and keeps the button, and the page behind it reports the error. An alert about something the member did not ask for would only worry them.
- **Normalise for searching, not for showing.** `normalizePersianText` turns a half-space into a space so names can be found. Used on the title it turned «کمک‌مربی» into «کمک مربی», seen only by walking the screen.
- **My notes:**

## 17.1 The prices on the public site

- **A public response is its own type, even when it looks like a subset.** `GET /api/site/prices` returns `SitePricesResponse` with one number instead of reusing the panel's `PricesResponse`. The trade-off is one more small record; what it buys is that a field added for the panel never reaches strangers by itself.
- **Static text that repeats a rule needs a test that ties the two.** The sessions and days are written in HTML by hand, the rule lives in `Subscription.DurationTable`; `SitePricesPageTests` reads the pages and fails when they differ. The price is not repeated at all: it is read from the API, since it changes without a release.
- **Progressive enhancement**: the page is complete HTML, and the script only adds what it can fetch. The lines that show money start `hidden`, so an API that is down leaves a page with fewer facts, not a broken one.
- **An allow-list is written path by path.** Caddy opens `/api/site/prices` as one address, not `/api/site/prices*`; the test compares the whole list of proxied paths, so opening another one is always a visible decision.
- **"Always the current price" has three places to go stale**: the server (no cache here), the browser's own copy (`fetch` with `cache: "no-store"`), and a tab left open (`visibilitychange` asks again on return). What a price on a page can never be is a promise: the amount of a purchase is computed by the server when it starts.
- **Open Graph tags are read by other programs, not by the page.** Telegram and WhatsApp fetch the page once, read `og:title`, `og:description` and `og:image`, and keep the card for days. So the picture's address must be absolute, and a wrong tag shows nowhere on the site; `LinkPreviewTests` compares each tag with the title, description and address the page already has.
- **My notes:**

## 15.5c What the month cost the member (هزینه‌های من)

- **Cash basis or sales basis.** "What did this month cost me" can count what was sold or what was paid. The card counts what was paid, on the day it was paid, because the debt already has its own card; counting sales would show the same plan twice, once owed and once spent.
- **Add the total up from the parts.** The handler sums each part and then sums the parts. Two queries, one for the total and one for the parts, could disagree when a payment lands between them.
- **Extract a rule the second time it is needed.** "Whose payment is it" lived inside the history's handler and "what was it for" inside the Owner's report. Both now have one home (`PaymentsOfMember`, `RevenueSources.Of`), since a copy would one day miss a new kind of charge and the member's sum would stop matching their history.
- **Half-open ranges.** `paid_at >= start AND paid_at < midnight after the last day` has no gap and no overlap between two months. "Until 23:59:59" loses the last second, and a month that ends where the next begins needs no special case.
- **Test the edge, not the middle.** Four payments, one second either side of each midnight in Tehran, prove the time zone; a payment in the middle of the month passes even with the wrong zone.
- **My notes:**

## 17.2 The payment core (هستهٔ درگاه)

- **An outside system cannot be in your transaction.** The database and the bank cannot commit together, so there is always a moment when one has happened and the other has not. The design picks the moment that can be repaired: the bank's "verified" comes first, the row stays `Open` until the plan is written, and whoever looks next finds "verified before, not recorded" and finishes it.
- **Reconciliation: do not wait to be told, ask.** A member may pay and close the browser. Instead of depending on their return, a job asks the bank about every open payment. The return page then only makes the answer come sooner.
- **Idempotency by re-reading under a lock.** Two returns and the job may all verify the same payment. Each takes the member's lock and reads the row *again* before writing, so the second finds `Paid` and stops. Reading before the lock and trusting it is the classic bug.
- **Write down the decision before acting on it.** "Verify this payment" can reach the bank and its answer be lost. If the row says nothing yet, a later look could close it as "failed" while the gym holds the money. Saving "we said yes" (`accepted_at`) first makes the unknown visible, so nothing but the bank's own "no" closes it. The review found this gap; the first version checked, verified and only then wrote.
- **EF Core remembers what it has read.** Querying a tracked row again returns the same object with its *old* values, even after another request changed the row and even inside a lock. Re-reading under a lock therefore needs a fresh tracker (`ChangeTracker.Clear()`) or a new context.
- **A slow neighbour can take all the workers.** Hangfire has two workers here for every job. A run that waits 15 seconds for each of 20 questions would still be running when the next one starts, and midnight's auto-checkout would wait behind both. So a run has a time budget (45 seconds) and stops by itself.
- **Never hold a lock across a network call.** The bank may take 15 seconds, and every sale to that member at the desk would wait. So the calls are made without a lock, and the lock covers only the milliseconds of writing.
- **Check at the last moment you can still say no.** Money that is not verified goes back; money that is verified must be refunded by hand. Checking the member's right to buy just before the verify turns an accounting problem into a refused payment.
- **Never trust the browser with money.** The return address carries `Status=OK`, which anyone can type. The endpoint reads only the authority and asks the bank itself, so a forged return does nothing, and it redirects only to an address from the settings, so it cannot send anyone elsewhere (an *open redirect*).
- **A unique index can also do harm.** Unique is right for what *we* guarantee (one attempt, one payment). The bank's reference is *its* number: if it ever repeated one, the index would refuse to record real money. Put constraints on your own promises, not on someone else's.
- **"I do not know" is a value.** The gateway's answers include `Unknown`, apart from `Failed`. Treating a timeout as a failure would tell a member who has paid that they have not.
- **Fail at startup, not at the first sale.** The options validator refuses Production with the fake gateway or the sandbox while buying is open. A wrong setting stops the release instead of giving plans away.
- **A nullable column needs a rule about when.** `ReceivedByUserId` may now be empty, and a check constraint says exactly when: `(received_by_user_id IS NULL) = (kind = 'Payment' AND method = 'Online')`. One equality covers both directions, and the compiler's nullable warnings then showed every place that had assumed a name.
- **Port and adapter.** `IPaymentGateway` speaks the gym's language (start, ask, verify; Toman), and only `ZarinpalGateway` knows about Rials, codes 100 and 101 and the odd JSON where `data` is sometimes an empty array. The shop will use the same port.
- **My notes:**

## 17.3 Buying in the app (خرید در اپ)

- **The referrer is part of the contract.** Zarinpal checks which domain the browser arrives from. An HTTP redirect keeps the *first* page's address as the referrer, so the app cannot simply redirect through the main domain; a real page there has to load and navigate by itself. The end-to-end test reads the header that reaches the bank's door.
- **Open redirect, seen from the page's side.** A page that sends people on to an address found in its own URL can be used by anyone to send people anywhere under the gym's name. `pay.js` takes only a code of a fixed shape and joins it to one of two hosts written in the file.
- **What is after `#` stays in the browser.** The query (`?a=1`) goes to the server and into its logs; the fragment (`#a=1`) does not. It is a good place for something only the page's own script needs.
- **Tell the page, do not decide by it.** The bank's return says `NOK`, and anyone could type that. It is good enough to choose a sentence and never good enough to close a payment: the row stays `Open`, and money that came after all still becomes a plan.
- **Try the real thing early.** The guide does not say what a cancelled payment looks like; ten minutes in the sandbox did: still `IN_BANK`. Without it, everyone who pressed «انصراف» would have read «not known yet» for a day.
- **Ask "can I?" before offering the button.** The offer endpoint runs the same rule as the purchase itself (`PlanPurchaseRules`) and returns its error *code*, so the page can say why, and the two can never disagree. It is still asked again on the purchase: an answer is only true when it was given.
- **Ask at the moment it matters.** The job asks the bank every two minutes, which is fine for a report and too late for someone about to pay twice. The purchase itself now asks first. A background job gives *eventual* truth; a decision that costs money should fetch its own.
- **Compare with what the person saw.** The page sends nobody to pay for an amount or a first day it did not show. It is optimistic concurrency again, like `xmin`, with a person's eyes as the version.
- **Decide what silence means, each time.** For «was the earlier one paid?» no answer means *go on*; for «was this one verified?» no answer means *keep waiting*. Same gateway, same silence, opposite choices, because the cost of being wrong is different.
- **A dangerous test helper is guarded by not existing.** The pretend bank sells plans for nothing. A setting like `AllowFake=true` can be switched on by mistake; an endpoint that is never mapped in Production cannot. The test stack changed its environment name instead of the lock.
- **The back/forward cache.** A phone keeps the page you left alive, exactly as it was. «Back» from the bank would show «در حال رفتن به درگاه…» for ever, so the page listens for `pageshow` and `visibilitychange` and moves on to the result.
- **`handle_errors` in Caddy.** When the API is down for a release, the proxy's own answer is an empty 502. The one person who must not see that is the one who has just paid, so that error has a page. Its status is still 502: a script that reads it knows it got no answer. An API that *answers* with a 500 is not an error to Caddy, which passes it on; `handle_response` in the proxy turns that answer into one.
- **"No answer" is a state of its own.** The result page polled only while the answer said `Open`, so a first request that failed was the last one: no data, no polling, for the person who had just paid. Polling now stops on what is known to be final, and goes on for everything else.
- **A new rule can break an old test honestly.** One test of 17.2 started four purchases after an accepted one, which is now refused. Its *setup* changed (accept last), not what it proves.
- **My notes:**

## 17.4 Online plans in the panel (خرید آنلاین در پنل)

- **Two facts, two moments.** "The plan is cancelled" and "the money reached the card" happen days apart. One field for both would be wrong in between, and the time in between is exactly when somebody asks. So the refund is written with the cancel, and the transfer is recorded later on its own columns.
- **A state that only a person can finish needs a place where it is seen.** No job can send the money, so a refund that waits is a row at the top of «نیاز به اقدام». Without that list the system would be correct and the member would still be without their money.
- **Keep an unchanging record unchanging.** A payment is never edited, so the tracking number that comes later could not go on the refund. It went on the purchase, which is a *process* with states, not a financial entry.
- **A list of cases is a rule in disguise.** `MethodOrder` listed card, transfer and cash, and three figures were sums over that list. A fourth method made them quietly smaller, with no error anywhere. When an enum grows, search for the places that *enumerate* it, not only those that `switch` on it (there the compiler helps).
- **Send always, show when it matters.** The API returns all four methods every time, so its shape is stable and easy to test; the page decides that a line of zero says nothing.
- **A `CHECK` can say "all or none".** The transfer's number, moment and user are either all empty or all filled: `num_nonnulls(a, b, c) IN (0, 3)` says it in one line, and no code path can leave a half-recorded transfer.
- **A list that knows its data can explain an empty place.** «ثبت توسط» was «—» for an online plan. The empty value was right in the database (nobody at the desk did it) and wrong on the screen; the screen now says why it is empty.
- **One formatter per kind of value.** `formatDate` takes a business date and shows «—» for a moment; the test caught a refund whose transfer day was a dash. Business dates and moments look alike in TypeScript, both being strings, so the tests are what tells them apart.
- **My notes:**

## 15.6g A pick holds its places while it waits (نگه داشتن جای سانس)

- **Derive a hold, do not store it.** A reservation is often a row with an expiry and a job that cleans up after it. Here the waiting pick already says everything, so its places are worked out on each read. Closing the pick, in any of its six ways, frees them with no extra code, and there is no migration. The trade-off is that every count of room has to ask for them.
- **A type of its own stops the wrong reader.** A held place looks just like a `BookedPlace`, but putting it in the same list would have shown the student in the attendance and sent them a «لغو شد» SMS. As a `WaitingPlace`, only the code that asks for it sees it.
- **Make the new argument required, and the compiler lists the callers.** `Fit`, `CheckJoin`, `SelfPickChoices` and `Impact` take the held places with no default. Every place that counts room failed to build until it had decided, which is safer than searching for them.
- **Two holds can deadlock each other.** With one place and two waiting picks, "count everyone else's hold" refuses both, forever. An order breaks the tie: when a pick is confirmed, only those sent before it count.
- **A hold is weaker than a place.** Saving a program again stops the old one first, so for a moment its student is in no session, and someone's waiting pick could take the place they already had. `Fit` is told where the student was before, and a pick takes no room from them there.
- **A lock makes "count, then write" safe.** A pick and another student's «جابه‌جایی» for the last place at the same moment both read "one free". The trainer's row lock makes the second wait and count again.
- **A race test must hold the lock itself.** My first test sent two picks at once, and would have passed without the trainer's lock: two sends already queue on the coaching lock. The review found it. The new tests take the trainer's lock, wait until Postgres shows the request waiting for it, fill the place, and let go, so nothing depends on timing.
- **Break the rule to test the test.** Each new test was run once against code with its rule removed, and had to fail. A test never seen red proves little.
- **A plan's guess is checked while building.** The roadmap said `WithDatesLeft` could go once places were held. It could not: a Saturday that has gone by has no place to hold. The note was corrected instead of the code being bent to fit it.
## 18.1 — The wallet in the payments (پایهٔ کیف پول)

- **A balance is a question, not a column.** The wallet has no table and no stored number: it is the sum of the payments that carry `wallet_member_id` (`WalletLedger`). A stored balance is quicker to read, but it can disagree with the rows, and then nobody knows which one is right. The price is that the database cannot check "never below zero" on a sum, so 18.3 takes the member's lock for it.
- **Two directions from two facts.** A charge adds and giving back takes off; paying from the wallet takes off and its refund adds. All four cases are one comparison, `(method == Wallet) == (kind == Refund)`, so there is no "direction" column that could contradict the other two.
- **A check constraint can hold a rule with two shapes.** `ck_payments_one_target` now allows either one item, or no item and a wallet. A `CHECK` passes when its answer is `NULL` as well as when it is true, so it is written with `num_nonnulls` and `IS NOT NULL`, which never answer `NULL`.
- **Loosening a constraint is a safe migration.** Every old row already fits the new rule (one item, no wallet), so nothing has to be carried forward. The test proves it by putting rows in before the migration runs, not after, and comparing every column of every row with what it was.
- **A raw string takes its line breaks from the file.** The constraint was first written as a `"""` block, so its text would change with the file's line endings (CRLF on Windows, LF in git), and EF would see a model that no longer matches its migration. Text that is compared later is built from one-line strings.
- **The compiler finds a missing `case`, not a wrong `else`.** On the frontend, a `Record<PaymentMethod, string>` and an exhaustive `switch` refused to compile until all twelve places knew the new value. On the backend, "neither the first nor the second, so it is the cafe's" compiled and would have been wrong. When a list of kinds grows, look for the last `else`.
- **An error for the user, an exception for the programmer.** A charge "by wallet" returns `Payments.MethodInvalid`, since a request could ask for it. An item paid by the method `Wallet` with no wallet named throws, since only a bug in our own code can do that.
- **Refuse before you support.** Adding a value to an enum opens every endpoint that takes the enum. `ValidMethod` refuses `Wallet` from the same commit that adds it, until 18.3 checks the balance and the switch.
- **My notes:**

## 18.2 — The wallet in the figures (گزارش‌های کیف پول)

- **"Money arrived" and "money earned" are two questions.** A charge arrives today and is spent next week. Counting both ends would show the same money twice, so every figure picks one: «دریافتی» asks what came in (the charge counts, spending it does not), «مانده» asks what is paid of a sale (the other way round).
- **Set rows apart where they are read, not where they are added up.** The financial report adds up the same rows eight ways. A `Method != Wallet` in each would work until the ninth forgets it. `ToLookup` splits the rows once, right after the query, so a breakdown cannot see a wallet's row unless it asks for it.
- **A figure that explains a gap.** «دریافتی» of the sales and the drawer now differ on purpose. «از کیف پول» is the difference, so the Owner can still add the day up. When two correct numbers disagree, show the third that says why.
- **One expression, used by two queries.** `Expression<Func<Payment, decimal>>` is code EF can read and turn into SQL, so a member's balance and the total of all balances share one rule. A plain `Func` would compile too, but EF could not translate it.
- **An untouched test is a proof.** "Nothing changes while nobody uses a wallet" was not tested by new code: the old tests passed with their expected figures as they were, and only a zero for the new field was added.
- **See a test fail once.** The first thirteen new tests were green at once, which proves little. The wallet's conditions were taken out of the code for a minute, seven tests turned red, and the code was put back.
- **My notes:**

## 18.3 — The wallet at the desk, the API (کیف پول پای پذیرش)

- **A default value hides a decision.** `walletMemberId = null` compiled everywhere and would have been wrong in three refunders. Taking the default away made the compiler list every caller, and each had to say whose wallet it is. Use an optional argument only when leaving it out is always right.
- **Do not ask the request for what the server knows.** The body says `method: "Wallet"` and nothing about whose; the handler takes the member from the item (`WalletSpending.WalletOf`). There is no field to forge, so there is no check to forget.
- **The same lock, or no lock.** Five handlers spend a balance. If four take the member's row and the cafe till does not, the four protect nothing: the till reads the same balance beside them. A lock is a promise between everyone who touches the thing.
- **Test the race, then break it.** The concurrency test fires six requests at one balance and expects one to win. A test like that can pass by luck, so the till's lock was taken out for a minute: two tests turned red. Then it was put back.
- **A running balance from one number.** Each movement shows what was left after it. Instead of reading the wallet from its first day, the page asks the database for one sum, everything older than its oldest row, and adds up from there. Older pages cost the same.
- **Order by something that cannot tie.** Rows of one settlement share their moment to the tick. Sorting by the moment alone could put a row on two pages, or on none; the id breaks the tie, and the sum compares the same two in the same order.
- **A limit that depends on another table is checked at two moments.** «سقف موجودی» must cover the largest plan. It is checked when it is typed, and worked out again at each charge (`MaxBalanceFor`), because the price may change in between. Refusing the price change instead would tie two screens that have nothing to do with each other.
- **Check what changed, not what is there.** Only a *new* «سقف موجودی» is compared with the prices. Otherwise, after a price rise, the Owner could not even switch the wallet off without first raising a number.
- **Business rule or bad input?** "Fill the limits first" is a 400 (the form is wrong as it stands); "below the largest plan's price" is a 422 (the form is fine, today's prices refuse it). The frontend shows the first on a box and the second as a message.
- **Say what was true then, not what is true now.** The SMS for a charge at 23:00 goes at 10:00, and by then the balance may be another. The job works out the balance *right after that charge* from the rows older than it, so the text cannot be wrong whenever it goes. Money kept as rows can answer "how much was it then?"; a stored balance could not.
- **What was read before a lock is a rumour.** The handler for paying a هوازی read it, waited for the lock, and then trusted what it had read. A void that finished during the wait was not seen. After a lock, read again whatever the decision stands on. The test holds the lock itself, waits until Postgres says someone is waiting (`pg_stat_activity`), makes the change and lets go, so the bad order happens every time and not by luck.
- **A side effect goes after the commit, and may be lost.** The charge is saved first, then the SMS is queued, and a queue that fails is logged and forgotten. Inside the transaction, a broken queue would take the member's money back out of the books; the SMS is only information.
- **My notes:**

## 18.4 — The wallet in the panel (کیف پول در پنل)

- **An idempotency key: the client names the request.** "The answer was lost, so I pressed again" and "the member paid the same amount twice" look the same to the server. Only the form knows which it is, so it makes a random id and sends the same one with every try. The server keeps it, and a unique index makes the second try fail whatever else happens.
- **Where does the key live when things go wrong?** The first version kept it in the form's state, and every test passed. The review asked what an outage really does: the page's next requests fail too, the page shows its error, and the form is gone with the key. It now waits in `sessionStorage` until an answer comes. State that protects against a failure must live outside what the failure destroys.
- **No answer is not "no".** A 422 says "not written"; a dropped connection says nothing. Only the second leaves a doubt, so only the second keeps the key. After a doubt the form's own checks step aside, for they look at a balance that may already hold this very charge.
- **A test's fake world has to fail like the real one.** The first test lost one answer and let every other request succeed. The new ones take the whole server down and move the balance, and the old code fails them.
- **Check the key first, before the other rules.** The second try of a charge that took the wallet to its limit would be told "over the limit", and the desk would think that nothing was entered. "You have already done this" has to be the first answer.
- **A repeat is not an error for the person.** The API answers 409, but the screen says «بار اول ثبت شده بود» and closes the form, because what the desk wanted has happened.
- **"Is it on?" and "was it ever used?" are two questions.** The switch closes new charges. Hiding the reports with it would hide money the gym still holds, so the API also says `isUsed`, and each screen asks the question it means.
- **One hook answers for every screen.** `usePaymentWallet` decides whether a member may pay from their wallet, and the five forms only draw what it says. A rule copied into five forms is a rule that will differ in one of them.
- **The question must match the act.** «آیا پول دریافت شد؟» is wrong when nobody hands anything over. The box is shared and the words are not, so the desk reads what will really happen: how much comes off and how much is left.
- **Check early for the person, check again for the truth.** The form refuses more than the balance before the question, so the mistake is seen at once. The API checks it again under the lock, since another computer may have spent it in that minute. The first is a kindness, only the second is a guarantee.
- **Hidden state outlives its reason.** At the till, «کیف پول» was chosen for one buyer and the buyer then changed. The option vanished from the list, but the form still held it. When what a choice depends on changes, the choice has to be dropped too.
- **The same idea in a second place shows what was general.** The cafe's order needed the wallet's key too, so the part that is about lost answers moved to `lib/useRequestId`, and each feature kept only what it calls things. Moved at the second use and not the first, it has the shape both really need: the till, unlike a form, stays open from one buyer to the next, so the key had to follow the buyer.
- **Without a lock, the unique index decides.** A charge holds the member's lock, so its second try simply waits and then finds the first. A walk-in's order has nobody to lock. Two at once both pass the check, the index refuses one, and the handler turns that refusal into the same answer the check would have given.
- **An old page is a client too.** On the day of a release the till still runs the page it opened that morning, which sends no key. A required field would have stopped the cafe until somebody pressed refresh, so the key is optional and only its absence is unprotected.
- **Make the choice a button, not a warning.** After a lost answer the button itself says «همان سفارش است؛ دوباره ثبت کن». A warning beside an unchanged button gets ignored, and then a second customer's bottle of water would be taken for the first one's.
- **A new random draw changes every one after it.** The demo gym is made from one seeded `Random`, so asking it for the wallets' numbers would have changed every member after them. The wallets have dice of their own, and the rest of the demo stays as it was.
- **My notes:**

## 14.1c The public page's trainers from the panel (کارت مربی‌ها از پنل)

- **One fact, one home.** The hours and the number of students were typed into the page and went stale the next day. Copying a fact makes two of them, and only one is kept up to date. The page now asks for it.
- **A response of its own for strangers.** `PublicTrainerResponse` has the same fields as the app's card today, and is still a separate record. If the panel's response were reused, a field added there next year (the phone is already in it) would reach the public by itself. A test lists the exact field names.
- **Progressive enhancement.** The static page works without the API, and the script replaces the cards when an answer comes. The static copy holds only what does not change by itself, so an outage shows less but never something wrong.
- **One definition of a number.** «شاگرد فعال» is on the trainer's home, the card, the panel and the public page. The query lives once, in `ActiveStudentCounts`, so four screens cannot disagree.
- **Count in one query.** The panel's list needs a count per trainer. `GroupBy` in the database gives all of them at once; asking for each trainer in a loop would be the N+1 problem.
- **`textContent`, never `innerHTML`.** Names and texts are typed by a person. Written as text, a `<b>` or a `<script>` is just letters on the card (no XSS).
- **An allow list at the proxy.** Caddy opens two exact paths on the main domain and answers 404 to the rest of the API. A path that climbs out of an open folder (`photos/../../my-trainer`) is cleaned before it is matched, and the end-to-end test sends it raw, since a browser would clean it first and prove nothing.
- **Redirect only what has the right shape.** `/app/trainers/{id}` goes on only when the id looks like an id, so the gym's address cannot be used to send people somewhere else.
- **My notes:**

## 18.5 — «کیف پول من» in the app

- **An idempotency key can already be in the data.** In 18.4 each form made a random id for the server to know a repeat by. Here nothing new was needed: the request says "12 sessions, 1,080,000, from 4 Dey", and once that plan is written the next one would start 45 days later. The same request can only mean the same plan. Look for what makes a request unique before adding a column for it.
- **Send what the person saw, not only what they want.** The app sends the price and the first day it showed. The server works both out again and refuses when they differ, so nobody pays a price they did not read. It is optimistic concurrency, as `xmin` is, but on what was on the screen.
- **The repeat is asked about before everything else.** After the plan is written the balance is lower and a plan is waiting, so a repeat that went through the usual rules would be told "not enough money". First "have I done this already?", then the rules. The first version asked the *bank* before that question, and the review found the member who would have heard about another plan than their own. "Before everything" includes the slow outside calls.
- **What a natural key cannot say.** After the gym cancels a plan its day is free again, so a late repeat and a new purchase are the same request, letter for letter. Only the app knows which it is, so it says so (`isRepeat`). That is the limit of a key taken from the data, and the reason 18.4's forms use a random one.
- **Look twice, once without the lock.** The first look answers a repeat fast and holds nobody up. The second, under the lock, is the one that is safe when two arrive together. The first is for speed, the second for truth.
- **Break it to see the test fail.** Two guards were taken out for a minute, and exactly their two tests turned red. One of them had been passing for the wrong reason: its plan was not paid from a wallet, so it could never have been mistaken for the member's own.
- **Refreshing can turn a safe retry into a second purchase.** After a lost answer the page would have refreshed the offer, and the same button would have sent the *next* plan's first day: a new request, and a second plan. So the page keeps the request as it was sent and offers only that one again.
- **Relaxing a constraint, not dropping it.** `ck_payments_received_by` said that only a gateway payment may have no receiver. Now it also allows a wallet payment for a plan, and still refuses it for a cafe order or a charge. A rule that got one more case is still a rule. Every row already there meets the wider rule, so the migration cannot fail on real data.
- **Extract at the second use.** Asking the bank about earlier payments lived inside 17.3's handler. Buying from the wallet needs the very same step, so it became `EarlierPurchases`. A copy would have drifted, and the first difference would have been a member paying twice.
- **A method is not an origin.** «کیف پول» says how it was paid; «خرید در اپ» says who did it. The desk also takes wallet payments, so the panel looks at both: no receiver *and* the method.
- **Hide what cannot help.** If the wallet's balance cannot be read, the home shows no card and no error. On the wallet's own page the same failure is shown, because there the person came for it.
- **My notes:**

## 18.6 — Charging the wallet online (شارژ آنلاین کیف پول)

- **Null can carry a meaning, if the database guards it.** An online payment now pays for a plan or for a charge. A row without a number of sessions is a charge, and a check constraint keeps the half-filled rows out. For two kinds this is simpler than a type column; for a third kind I would add the column.
- **Reuse the guard you already have.** 18.4 gave each wallet row a request id with a unique index, against double clicks. The online charge puts the *payment's own id* there. The bank's return, the background job and a reloaded page all carry the same id, so the same money cannot be written twice, and no new index was needed.
- **Check the limits before the money moves, never after.** Before the bank opens, the gym can still say no and nobody loses anything. After the bank has taken the money, "your wallet is full" would only leave a person without their money. The same rule has a different answer on the two sides of a payment.
- **Two switches that depend on each other.** «شارژ آنلاین» makes no sense while the wallet is off. The entity turns it off together with the first, the database refuses the other combination, and the screen greys it out. The entity is the rule, the constraint is the safety net, the screen is a courtesy.
- **The server says what is allowed, the screen only shows it.** The form needs "from 100,000 to 2,000,000 now". That depends on three limits, the balance, the largest plan and the gateway. `OnlineRangeFor` works it out once and the app gets two numbers. If the app repeated the sum, one of the two would be wrong one day.
- **An exception to a rule needs a limit of its own.** "Give it back only by bank transfer, except a desk mistake" would be an open door if the tick were enough: anyone could tick it and get cash. So the exception may only give back what the desk itself put in, by the same method.
- **The address may choose the words, never the truth.** `?charge=1` lets the page say «شارژ» before the gym has answered. When the answer comes, the record decides. A person who edits the address changes a heading and nothing else.
- **Words are data.** The result page had seven states written for a plan. Copying it for the charge would have made fourteen to keep in step. The states stayed and the sentences moved into two objects, `planWords` and `chargeWords`.
- **A disabled checkbox is not an unticked one.** Switching the wallet off also has to untick the second box, or the screen would show a tick that will not be saved.
- **A cache can offer yesterday's button.** The app keeps the last answer and shows it while it asks again. After a charge that answer said "940,000 is missing", with a button to charge it again. When you know an answer has become wrong, remove it, do not only refresh it.
- **A test of a report must name the figure.** "The report contains 500000" passes when the money is under the wrong source or counted as a sale. The test now asks each figure by its name.
- **Remember the errand.** Someone who charges in the middle of buying wants to go back to that plan. The tab keeps it in `sessionStorage`, which survives the trip to the bank and is gone with the tab. It is a convenience: when it is lost the member only picks the number again.
## 15.7u «بدون سانس» in the trainer's list (شاگرد بدون سانس)

- **Send the fact, not the verdict.** The API sends the program's last date, not `hasNoSessions: true`. The page already compares the period's last day with today, so both marks follow one clock, and a list left open past midnight is right on its next render.
- **Reuse a definition that is already on a screen.** The student's own page had a rule for «هنوز برنامهٔ ثابتی ندارد». The list uses the same one; a second, slightly different rule would let the two pages contradict each other.
- **A correlated subquery is not N+1.** `db.FixedSchedules.Where(...).Max(...)` inside the `Select` becomes part of one SQL statement. Asking for each student's program in a loop would have been thirty queries for thirty students.
- **`Max` over nothing needs a nullable type.** `Max(schedule => (DateOnly?)schedule.EndsOn)` gives `null` for a student with no program; without the cast it would fail, since a `DateOnly` cannot be empty.
- **A mark on every row says nothing.** The inactive students never have a program, so marking them would only add noise.
- **My notes:**

## 17.6 Several plans in the line (چند پلن در صف)

- **A limit can be doing two jobs.** "One waiting plan at most" was a business limit and also the only thing that stopped a second payment made by mistake. Raising the number alone would have opened that door. Each job got its own rule: a number (three), and a check for the mistake.
- **Tell a mistake from a wish by what the person knew.** A plan written after the member left for the bank is one they had not seen when they decided. Comparing two moments (`CreatedAt > StartedAt`) says it in one line, with no new column and no migration.
- **A tighter rule can also fix an old gap.** Two bank pages opened before the first plan used to give two plans, a case the rules admitted. The same comparison closes it, and the test that recorded the gap now asserts the opposite.
- **Ask once, when the page opens.** The plans are read again each time the page is seen again, as after the bank. If the question followed that data, it would appear in the middle of a payment and remove the page that was waiting for its result. `useState(() => …)` keeps the first answer.
- **Raising a limit makes rare cases ordinary.** Moving the queue up always moved only the first plan in it. With one plan waiting that was the whole queue; with three, the others stayed on their old dates and left days of nothing between two paid plans. The code that had to change was not in the feature at all.
- **A kept copy may be shown, never decided from.** The home's cached plans are fine to draw while fresh ones load, but a question asked only once must wait for the fresh answer (`isFetchedAfterMount`).
- **A name is part of the interface.** «تمدید» led to the right page and nobody found it: to the reader it meant "the same plan again". The code was correct and the feature was still missing.
- **My notes:**

## 18.8 — The wallet pays by itself (کم شدن خودکار از کیف پول)

- **A default is a decision made for someone.** The desk could always choose «کیف پول». Nobody would have, for a member who charged it exactly so as not to think about it. The feature is mostly the same payment as before; what changed is who has to remember it.
- **An automatic action still needs a way out, before and not after.** «این بار از کیف پول کم نشود» sits on the form that records the item. Undoing it later is possible (void, record again), but costs far more than a tick.
- **The sale and its payment belong in one transaction.** If the plan were saved first and the wallet charged in a second step, a crash between them would leave a debt that nobody meant. `AutomaticWallet.PayForAsync` runs inside the sale's own transaction, so both are written or neither is.
- **Lock what you decide from.** The balance is a sum of rows, so two sales at once could both read 500,000 and both spend it. Each takes the member's lock before it reads. "Read, decide, write" is only correct when nobody else can write between the first and the last.
- **One shared step instead of a copy per seller.** Selling, renewing, a single visit and a sale at the locker already went through `SubscriptionSeller`. The wallet was added there once. A place where four paths meet is worth more than the lines it saves.
- **A repeated request must be compared by what was asked, not by what came of it.** The till sends an order again when an answer is lost. The first attempt may have been paid partly from the wallet, and by the second the wallet is empty. Comparing the payments would call them two orders; comparing the basket and the money handed over says rightly that they are one.
- **Freeze what the form says while it is being sent.** The balance on screen refreshes by itself. If it changed in the middle of a doubtful order, the amount would change under the desk's hand and the resend would no longer be the same order. `useAutomaticWallet` keeps the balance it had.
- **When a rule changes, its old tests are the list of what it touches.** Twenty-seven failed. Each was read before it was changed: most held "a sale is a debt until somebody pays it", which is no longer true, and one (the demo data) showed code that had to change too.
- **A check constraint can be right and still be too narrow.** "Money with no receiver only comes from the gateway" was true until a charge at the gateway began to pay debts. The migration relaxes it to admit exactly that case, so every existing row still passes.
- **Say it three times.** Before (what will come off), after (what did), and in the history (who). Money that moves by itself is only trusted when it is never a surprise.
- **My notes:**

## 17.8 Discount codes (کد تخفیف)

- **Keep the figures that were true at the moment.** A plan stores the full price, the discount and what was asked, not only a link to the code. The code may be stopped later; what this member paid, and why, must still add up. The database checks it: a discount without its code, or a code without a discount, is refused.
- **Let one column mean one thing.** `Price` stayed "what is asked for". Debt, payments, refunds and income already read it, so none of them had to learn about discounts. Storing the full price there would have changed every one of them.
- **A partial unique index says "once, unless it was given back".** One plan per member and code, `WHERE cancelled_at IS NULL`: cancelling frees the code without any code of ours doing it.
- **A count cannot be a unique index, so it needs a lock.** "At most ten uses" is a question about many rows. The code's own row is locked before counting, so two people asking for the last use wait for each other. Every caller locks the member first and the code second; the same order everywhere is what keeps two of them from waiting for each other forever.
- **A preview promises nothing.** The price with the code is asked before the sale and once more inside it. The screen shows the first answer; the sale trusts only the second.
- **Money that has come is never refused over a code.** The discount is written on the payment as it starts, like the session price. Whatever becomes of the code while the member is at the bank, the plan is written at the price they read.
- **"No code" is not a value.** The first version returned a success holding `null` for a sale without a code, and `Result` refuses that: every ordinary sale failed. The test that caught it was the one that sold a plan without a code, the case nobody was thinking about. Now a sale without a code does not ask at all.
- **Send back what the person read.** «تمدید» sells the last plan in the line, and the screen priced the one on the card. Showing the right plan was half of the fix; the other half is that the screen sends the number of sessions it showed, and the server refuses when it would sell another. It is the same idea as a version number, said in the user's own terms.
- **Silence is the worst answer.** A code typed but not applied could have been left out and the plan sold at the full price. The button waits instead, and says what to do.
- **A merge can compile and still be wrong.** The wallet (18.8) and the codes (17.8) each changed the same sale. Taking both sides of every conflict built cleanly, and yet the opener would have added a payment that was already saved, and the desk's note would have announced the full price while the wallet paid the discounted one. After a merge, ask what the two features mean together, and write the test that needs both.
- **My notes:**

## 18.10 — The wallet in the members' list (کیف پول در فهرست اعضا)

- **Filter and show the same value.** The column and the filter both read `MemberListRow.WalletBalance`. With two separate queries, one day a member would be listed by the filter and show an empty cell.
- **An expression can be shared, a method cannot.** `WalletLedger.Movement` is an `Expression<Func<Payment, decimal>>`, so EF Core puts its content into the list's SQL. An ordinary C# method with the same rule could not be translated: the database cannot call it.
- **A filter runs before the count.** Taking 50 rows and then dropping the empty wallets would leave short pages and a wrong total beside the title.
- **A colour is a word.** On this page red is a debt, green is inside, amber is an ended plan and orange is a free one. The wallet got a colour none of them uses, under its own name (`--wallet`), so changing it later changes nothing else.
- **My notes:**

## 17.7 — Paying a debt in the app (پرداخت بدهی در اپ)

- **Do not let an empty column carry a meaning.** "No sessions" used to say "this is a wallet charge". It was true while there were two kinds of payment. A third kind would also have no sessions, and every `SessionCount == null` in the code would quietly have treated a debt as a charge. A named `Purpose` makes the compiler list the places that must decide.
- **One-to-one was a fact about yesterday.** The number of the bank transfer lived on the online payment, since a payment bought one plan and was refunded at most once. One payment of three debts can be refunded three times. When a "one" becomes "many", the columns move to a table of their own, and the migration has to carry the old rows there (and back in `Down`).
- **Optimistic checking without a version number.** The app sends the amount it showed for each item. If the server finds another amount, somebody changed it meanwhile. It is what `xmin` does for a row, done with a value the person has actually read, and it also makes the same request harmless the second time.
- **Every "too late" needs a place to go.** Before the gym's yes a changed debt can still send the money back. After it, the money is the gym's, so refusing is not possible and paying twice is wrong. The wallet was the honest third place. When you find a window of a few seconds, decide what happens inside it; do not only make it smaller.
- **A partial success is worse than a refusal.** Three items ticked and one no longer owed: the whole payment is refused, not two thirds of it. The member pressed "pay 720,000" and would not understand 580,000.
- **The warning belongs before the act.** The desk hands cash back when it cancels a cafe order. If that order was paid at the bank, the member would get the money twice. The API therefore says how much came online *before* the button is pressed, not only in its answer.
- **"Exactly one" is a claim to be proved, not a comment.** The refund looked for *the* online payment of an item, since an item is paid whole. The review found the case with two: the desk corrects a هوازی from 40,000 to 60,000 in the seconds after the gym's yes, and the member pays the rest online too. `SingleAsync` would then have failed on every try to void it. When you write "exactly one", ask who else can change the thing between the two moments.
- **Remember what was left out, not what was chosen.** The page keeps the unticked ids. A new debt that appears while the page is open is then ticked like all the others; with a list of ticked ids it would have been silently left unpaid.
- **My notes:**

## 17.9 Announcements in the app (اعلان‌ها)

The Owner writes one in the panel; the members' app shows it on the home, and keeps it on a page. Two new tables: `announcements`, and `seen_announcements` with one row per member who pressed «دیدم».

- **Ask who it is for when it is read, not when it is written.** A row per member at the moment of writing would be a copy of the members' list of that day: whoever's plan ends tomorrow would be missing, and whoever bought a plan would still be told to come back. The announcement keeps the *rule* («plan over in the last 90 days»), and the rule is asked each time the app is opened.
- **Store only what nobody can work out.** Who should see it follows from the plans, so it is not stored. Who *has* seen it follows from nothing, so it is.
- **The rule is a method, and the database only narrows.** `Announcement.IsFor` decides in the domain, where a unit test needs no database. The query brings the few announcements that are still shown, and the member's own plans; both are small, so nothing is lost by deciding in memory.
- **Make "once" the database's word.** Two presses can come together. The member is locked first, so the second waits and finds the row; the unique index is there for the day somebody writes a path that forgets the lock.
- **Judge many as you judge one.** Each announcement may carry a code, and asking about each code alone is the N+1 problem. `DiscountRules` learned to judge a list, and judging one code became judging a list of one, so there is still one place that says why a code does not work.
- **An explicit act is simpler than a guess.** The first version called opening the page "seen", which needed an effect that reported it by itself, and a mark kept apart so it did not vanish before it was read. With «دیدم» both went away: a press is one request, and the number the Owner reads means what it says.
- **Answers can arrive out of order.** Two quick presses are two requests, and each answer is the whole list. If the first came back last, it would show the second as new again. TanStack Query's mutation `scope` sends them one after another.
- **Offer only the door that opens.** «خرید با این کد» asks the same question as the buying page (`usePlanOffer`), so the button and the page cannot disagree. While buying is closed the member reads what does work: tell the code to the desk.
- **A log can be complete and unreadable.** Every seen row is audited like everything else, and one announcement would bury a day of real changes. The rows are kept and the screen hides them until asked, like the sign-ins.
- **My notes:**

## 18.11 What is cancelled goes to the wallet first (پول لغو اول به کیف پول)

A cancel used to give the money back the way it came. Now it puts it on the member's wallet, and giving it out is a second step the Owner takes. Three refunders became one class, one table and one list on the dashboard went away.

- **Add a fact, not a row.** "Refund by card, then charge the wallet" is how an accountant would say it, but our screens add up refunds, and none was given. One row that also remembers *how the money had come* (`ArrivedBy`) keeps every total right by itself. Before adding a second row that must always agree with the first, ask whether one more column says the same.
- **The third copy is the signal.** Plans, هوازی and the cafe each had a refunder, almost the same. The new rule would have been written three times, and one day only twice. `CancelledMoney` holds it once, and each handler only says *what* was cancelled (`CancelledItem.Of`).
- **Ask before, do after, with one rule.** The form has to say where the money goes before the button is pressed. If the browser worked it out, there would be two rules. So the server answers the question (`cancel-preview`) with the code that will do it.
- **"Undo" is a new entry that points back.** A payment is never deleted. The undoing row carries `UndoesPaymentId`; a unique index makes "undone twice" impossible, whatever the code does.
- **Undo what was handed over, not what was written down.** Three debts settled together are three rows and one swipe of a card. If the swipe never happened, none of the three came. The natural unit was the settlement, not the row.
- **A permission can be a sentence.** Staff may cancel but may not say "it never came", since that is how money disappears. Refusing silently would leave them stuck; the form tells them what to do instead.
- **Send back what was read.** Between reading a form and pressing its button, the desk may enter more money. "Undo everything on this plan" would then undo money the Owner never saw. So the button sends the amount the form showed, and the server refuses when it is no longer that. The lock keeps two writes apart; only this keeps a write and an old reading apart.
- **Removing is also a migration.** The table that goes away had rows. `Up` turns each into what it means under the new rule (money on a wallet, or money already sent), and `Down` turns them back. A test writes rows in the old shape, migrates, and compares the figures.
- **My notes:**

## 17.10 A discount code by SMS (ارسال پیامک از کد تخفیف)

«ارسال پیامک» beside a code, and a tick on a new announcement. No new sender was written: a broadcast learned two more groups and to carry a code.

- **Extend the engine, not the feature.** Sending safely (once per member, stop, continue, credit, hours) was already solved for the broadcast. A "send this code" of its own would have solved it again, worse. So the code became one column on the broadcast, and everything else came for free.
- **A choice with its own data is a value object.** «پلن تمام‌شده‌ها» needs days, «یک عضو» needs a member, the other two need nothing. As three loose parameters, every caller could mix them wrongly. `BroadcastGroup.Create` is the one place that says which goes with which, and a check constraint says the same in the database.
- **Check again where time passes.** The code works when the Owner presses send, and may be stopped a minute later with two hundred messages still to go. A job that runs for a while asks its conditions before every step, not once at the start.
- **Two steps instead of one transaction.** Making the announcement and sending the SMS could have been one request. But the SMS costs money and needs its own yes, and half of it can fail. The tick only opens the next form, so each part is done, or not done, on its own.
- **Put the exclusion in the query.** "Everyone but those who used it" is a condition inside the members' query, not a list of ids brought out and compared afterwards. The count on the screen and the send use the same query, so they cannot disagree.
- **A generated type is only as good as its source.** The API's document described the group as a number because a query string was the first place it met it. The fix was the order of two endpoints, not a cast in the browser.
- **My notes:**

## 17.5 The eNamad's mark (نشان اینماد)

- **A Content-Security-Policy fails in silence.** The public host allowed only its own files, so the mark's picture would have been missing on the server while every development page showed it. When something from another host is added, the policy opens for that one host and that one kind: `img-src`, not `default-src`.
- **`Referer` is how the other side knows who is asking.** The eNamad gives the picture only to the site it was granted to. `referrerpolicy='origin'` sends the site's address and nothing of the page; `rel="noreferrer"`, which we add to other links out of habit, would send nothing, and the mark would not show.
- **Text that must not change needs a guard, not a comment.** Prettier would have rewritten the quotes on the next commit. `prettier-ignore` stops the tool, and a test holds the exact text against people.
- **Plan for the picture that does not come.** It belongs to another server and may be a day late. The white plate behind it is drawn only when the picture has a size, so a late picture leaves nothing odd behind.
- **My notes:**
