# Gym Management System

Gym management system with two front doors:
- The panel, for 1 Owner, a few Staff and the shop admin (Phase 16, ADR 0011: the `Shop` role sees only the online shop): no public access, no self-registration, never a member's or a trainer's login.
- The site app (`app.pasargadgymplus.ir`, Phase 15, ADR 0010): members and trainers sign in with their phone and a one-time SMS code. Rules: docs/BUSINESS_RULES.md §15.

The main domain, `pasargadgymplus.ir`, is open to anyone: the gym's public page and its prices at `/plans/` (17.1). Of the API it reaches only `/api/site/prices`, the trainers' cards and photos (`/api/site/trainers`, 14.1) and, at `/pay/return`, the return from the bank (17.3). Members will buy plans online in the site app (Phase 17, ADR 0012; rules: docs/BUSINESS_RULES.md §17). The online shop's showcase (16.4, ADR 0011, §16) belongs there too but is hidden since 1405/10/03 until there is a shop (docs/ROADMAP.md 16.10 says how it comes back).

## Where things are
- Roadmap and task status: docs/ROADMAP.md
- Business rules (source of truth): docs/BUSINESS_RULES.md. Read the relevant section before touching Domain or Application code.
- Stack, packages, patterns, gotchas: docs/ARCHITECTURE.md
- Architecture decisions: docs/adr/
- Learning journal: docs/LEARNING.md
- Designs kept for the UI update (Phase 13), to bring back rather than redesign: docs/design/

## Commands
- Start local infrastructure: `docker compose up -d`
- Build: `dotnet build`
- All tests: `dotnet test`
- Domain tests only: `dotnet test tests/Gym.Domain.Tests`
- Add migration: `dotnet ef migrations add <Name> --project src/Gym.Infrastructure --startup-project src/Gym.Api --output-dir Persistence/Migrations`
- Apply migrations locally: `dotnet ef database update --project src/Gym.Infrastructure --startup-project src/Gym.Api`
- Run API: `dotnet run --project src/Gym.Api`
- Build the production images: `docker compose -f docker-compose.prod.yml --env-file <env file> build` (settings: `deploy/env.example`)
- Release to the server (from Git Bash, key-based ssh): `deploy/release.sh <user@host> [--with-postgres]`; on the server: `./server.sh rollback`
- Accounts on the server (any user, the Owner included): `./server.sh unlock <user> | set-password <user> | rename <user> <new-user>`; locally: `dotnet run --project src/Gym.Api -- admin unlock <user>`
- Backups: on the server `./backup.sh run | restore <file> --yes | restore-files <file> --yes | restore-scratch <file>` (the dump and, since 16.3, the uploaded files); on the gym PC `deploy/pull-backup.ps1` (docs/DEPLOYMENT.md, "Backup and restore")
- Frontend (inside web/): `npm run dev` (the panel), `npm run dev:site` (the site app, :5174; the public page at :5174/public-site/, its «ورود / ثبت‌نام» opens the app; the prices at :5174/public-site/plans/; buying a plan at :5174/buy, paid at a pretend bank; the hidden shop's showcase at :5174/shop/; the eNamad's pages at :5174/public-site/contact/ and /privacy/), `npm run build` (both), `npm run lint`, `npm test`, `npm run format` (CI runs `npm run format:check`; run it before every frontend commit)
- End-to-end (inside web/, before a release): `npm run e2e` builds the production images, runs them on https://localhost with an empty database (compose project `gym-e2e`), tests the front desk in the installed Chrome, and removes the stack. Needs Docker and free ports 80 and 443
- Screenshots (inside web/, before every release): `npm run screenshots` runs the same throwaway stack as `npm run e2e`, fills it with `admin seed-demo` and saves the README's pictures to `docs/screenshots/` (light and dark). Commit the new images with the release
- Demo data in an empty local database: `dotnet run --project src/Gym.Api -- admin seed-demo` (needs the Owner seeded first; refuses a database that holds anything; never on the server)
- Regenerate API types after any endpoint change (inside web/): `npm run gen:api`. It uses an API already running on :5134, or starts one (needs `docker compose up -d`), generates, and stops it
Keep this section up to date when commands change.

## Language and UI
- The UI is Persian (`fa`) and right-to-left. All user-facing text is Persian.
- Exceptions, decided by the developer: the installed app's name under its icon is English («Management», 13.4; the site app's «My Gym», Phase 15), docs/BUSINESS_RULES.md §13; and a session's «VIP» label (15.6e), §15.
- Code, identifiers, comments, commits, logs, and API error descriptions are English.
- The API returns stable error codes (e.g. `Members.PhoneAlreadyExists`); the frontend maps codes to Persian messages in `web/src/lib/errors.ts`.
- Use logical CSS utilities (`ms-`, `me-`, `ps-`, `pe-`, `start-`, `end-`), never `ml-`, `mr-`, `pl-`, `pr-`, `left-`, `right-`.
- The backend stores Gregorian dates only. The frontend displays Jalali dates and converts Jalali input to ISO dates before sending.
- Show numbers with Persian digits; accept both Persian and English digits in every input.
- Money is never formatted ad hoc: every typed amount uses the shared `MoneyField` (thousands separators while typing, plus the amount in Persian words underneath) and every displayed amount uses `formatMoney`. Every date is chosen in Jalali day/month/year dropdowns (`JalaliDateField`; a birth date: `BirthDateField`), except a filter's dates, which use the typed box with a calendar (`JalaliCalendarField`); never raw Gregorian.

## Architecture rules (non-negotiable)
- Clean Architecture: Api → Application → Domain. Infrastructure implements Application interfaces. Domain references no other project and no EF Core.
- Organize by feature, not by technical type: `Application/Members/CreateMember/{Command, Validator, Handler, Response}.cs`.
- Do NOT use MediatR, AutoMapper, FluentAssertions, or generic repositories. Handlers are plain injected classes, mapping is manual, Application uses `IAppDbContext`.
- Minimal APIs: one endpoints file per feature in `Gym.Api/Endpoints/`, using `MapGroup`. Every endpoint has an explicit authorization policy.
- Staff and site sign-ins never mix (ADR 0010): site accounts are not Identity users, site tokens have their own scheme, and every staff policy requires the staff scheme. A site token must never pass a staff endpoint, nor a staff token a site one.
- Staff policies name their roles (`OwnerOnly`, `StaffOrOwner`); never add one that admits any signed-in staff user, or the shop admin (`Shop`, ADR 0011) gets into the gym's endpoints.
- Business failures return `Result`/`Error`. Exceptions are only for unexpected failures. The API maps errors to ProblemDetails.
- Entities have private setters. Rules live in entity methods (e.g. `subscription.ConsumeSession(today)`).
- Never call `DateTime.Now` or `DateTime.UtcNow`. Inject `TimeProvider`.
- Moments are UTC `timestamptz`. Business dates are `DateOnly` in the gym's configured time zone.
- Money is `decimal` stored as `numeric(18,2)`. Never float or double.
- Financial records are never hard-deleted. Use refund or void entries with a reason.
- IMPORTANT: invariants are enforced by the database too (unique and partial unique indexes, check constraints, `xmin` concurrency), not only by code.

## Testing
- IMPORTANT: every task ends with passing tests. Show the `dotnet test` output as evidence.
- Domain rules → unit tests in `Gym.Domain.Tests` (no database).
- Endpoints, transactions, constraints, concurrency → integration tests using Testcontainers Postgres. Never use the EF Core InMemory provider.
- Use `FakeTimeProvider` to control dates. Assertions: Shouldly. Mocks: NSubstitute, only at infrastructure boundaries.
- Test names: `Method_Scenario_ExpectedResult`.

## Workflow
- One roadmap task per session. Do not start the next task unless asked.
- For any non-trivial task, present a plan first and wait for approval.
- If a business rule is unclear or missing from docs/BUSINESS_RULES.md, stop and ask. Never invent business rules.
- Do not add packages that are not listed in docs/ARCHITECTURE.md without asking.
- Warnings are errors. Fix them; do not suppress them.
- Never commit secrets. Local secrets use `dotnet user-secrets`; production uses environment variables.
- IMPORTANT: the production server holds the gym's real data since 2026-10-02. Never wipe it or restore over it, never write a migration that refuses existing rows (carry them forward), and back up (`./backup.sh run`) before every release. Every server step is proposed and confirmed first.
- Commit messages follow Conventional Commits, e.g. `feat(members): add phone normalization`. Ask before committing.
- Commit at the end of the session that made the changes, before the developer closes it, so the message comes from what this session already knows.
- When committing, read `git diff --stat` first and write the message from what you did in this session; re-read the full diff only for parts you did not write. Never read generated files (`Persistence/Migrations/**`, `web/src/lib/api/schema.d.ts`).

## Teaching mode
The developer is learning .NET architecture through this project.
- Prefer clear, conventional code over clever code.
- After finishing a task: explain briefly what was built and why, list the new concepts with one sentence each, and append them to docs/LEARNING.md under the task ID.
- When the developer asks "why", answer with the trade-off, not just the rule.
