# VacancyRadar — Plan and Progress

Marks: `[ ]` not done, `[x]` done and verified.
Square brackets at the end of a line hold requirement IDs from [REQUIREMENTS.md](REQUIREMENTS.md).

**Current stage:** 1

## Stage 0. Repository and environment
- [x] Check .NET 10 SDK, Rider, Docker Desktop, Git
- [x] Create the repository, `.gitignore`, `.gitattributes`, `.editorconfig`
- [x] Create the solution and the Core, Infrastructure, Api, Collector, Tests projects [R01, R15]
- [x] Add xUnit, set up logging via `ILogger` (JSON in Docker) [R01]
- [x] Architecture test (NetArchTest): `Core` depends on nothing [R15]
- [x] `docker-compose.yml` with PostgreSQL, `.env.example` [R11, R10]
- [x] GitHub Actions: build and tests [N04]
- [x] Enable Dependabot and secret scanning on GitHub [R10]

**Done when:** the empty solution builds locally and in GitHub Actions.

## Stage 1. Djinni → PostgreSQL → Api
- [x] Flyway migration: `vacancies` table [R04, N03]
- [x] `IVacancySource` and `DjinniSource`, HTML sanitization [R10]
- [x] Parsing tests on a fictional feed
- [x] Timer-based Collector, saving without duplicates [R03]
- [x] Api on FastEndpoints: `GET /vacancies`, `GET /vacancies/{id}`, `GET /health`; endpoint tests against PostgreSQL in Testcontainers [R02, N01, R16, R04]
- [ ] OpenAPI description and Swagger UI (`FastEndpoints.Swagger`) [R02]
- [ ] Repository integration tests in Testcontainers: repeated insert, `ON CONFLICT` [R04]

**Done when:** after startup, real Djinni vacancies are visible through the Api, and a repeated run creates no duplicates.

## Stage 2. Filters, emails, DOU
- [ ] Migration: `tenants`, `filters`, `matches`, `applications` [R17]
- [ ] Scoring rules in Core with tests [R15]
- [ ] Filter and application endpoints (slices) [R16]
- [ ] Sending email via SMTP (MailKit), without repeats
- [ ] `DouSource`
- [ ] Dockerfile for Api and Collector, everything starts with one command [R11]
- [ ] README: purpose, diagram, how to run [N05]
- [ ] README section "Intentional simplifications"; extend it at every stage [R14]

**Done when:** the inbox receives an email with only new matching vacancies.

## Stage 3. RabbitMQ and microservices
- [ ] RabbitMQ in Docker Compose [R05]
- [ ] Extract Matcher and Notifier [R06]
- [ ] Outbox in Collector, idempotent consumers [R05]
- [ ] Retries and a dead-letter queue [R05]
- [ ] Parallel processing via `Channels` [R07]
- [ ] Concurrent write test: several threads save one vacancy, one row in the database [R07]
- [ ] Tests: service shutdown and redelivery [R05]

**Done when:** with Matcher turned off, no vacancies are lost, and redelivery does not produce a second email.

## Stage 4. Login and users
- [ ] Keycloak in Docker Compose, realm settings in the repository [N02]
- [ ] OIDC in Api [N02, R10]
- [ ] Single-tenant and multi-tenant modes [R17]
- [ ] Test "user A cannot see user B's data" [R17, R10]
- [ ] Rate limiting [R10]

**Done when:** two users receive different emails and see only their own data.

## Stage 5. Load and optimization
- [ ] Generate one million vacancies, load via `COPY` [R08]
- [ ] k6 scenarios and the "before" measurement [R08]
- [ ] Full-text search (GIN), keyset pagination, Dapper for search [R03, R09]
- [ ] The "after" measurement and the `docs/performance.md` report [R09]

**Done when:** the report has before and after numbers and an explanation of every change.

## Stage 6. Kubernetes and cloud
- [ ] Manifests in `deploy/k8s`, verified locally in k3d [R12]
- [ ] Choose a server, check cost and terms [R13]
- [ ] Deploy k3s on the server [R12, R13]
- [ ] GitHub Actions: images to GHCR and server update [N04, R13]
- [ ] Final README and build badge [N05]

**Done when:** a change in `main` reaches the server without manual steps.

## Log
Entry format: date — what was done — what's next.
At the end of a stage, add a "Stage N retrospective" entry: what went wrong, what we change.

- 2026-12-18 — Environment check: Git 2.55.0 is installed; .NET SDK, Docker Desktop and WSL are missing; hardware virtualization is reported as off; Rider is being installed — next: enable virtualization, install WSL2, .NET 10 SDK and Docker Desktop, then re-run the check.
- 2026-12-18 — Enabled VT-x in firmware, installed WSL 3.0.5 (no distribution), .NET SDK 10.0.405, Docker Desktop 4.103.0 (Engine 29.10.2, Compose 5.8.1); `docker run --rm hello-world` passes. Rider is not installed yet, so the item stays open — next: confirm Rider, then mark the item.
- 2026-12-18 — Rider 2026.2.3.1 (build 262.10968.170) installed; .NET SDK 10.0.405, Git 2.55.0, Docker Engine 29.10.2, Compose 5.8.1 re-checked. Nothing to build yet. Item "Check .NET 10 SDK, Rider, Docker Desktop, Git" done — next: create the repository, `.gitignore`, `.gitattributes`, `.editorconfig`.
- 2026-12-18 — Local Git repository on `main` (no remote, no commits yet). `.gitignore` covers .NET output, Rider state, `.env` (except `.env.example`) and `.local/` for real feed copies. `.gitattributes` stores LF in the repository regardless of the global `core.autocrlf=true`, CRLF only for `*.cmd`/`*.bat`, binaries marked `binary`. `.editorconfig` sets UTF-8/LF, indents and C# style rules as suggestions. Verified with `git status`, `git check-ignore` and `git check-attr`; no code, so nothing to build — next: create the solution and projects.
- 2026-12-18 — Solution `VacancyRadar.slnx` with Core, Infrastructure, Api (empty `web` template), Collector (`worker` template) and Tests (class library; xUnit stays in the next item, as decided with the user). References point inward: Core references nothing. `global.json` pins SDK 10.0.405 (latestPatch); `Directory.Build.props` holds net10.0, Nullable, ImplicitUsings, TreatWarningsAsErrors; `Directory.Packages.props` enables Central Package Management. `dotnet build` passes with 0 warnings, Api answers on localhost:5256, Collector starts; `dotnet test` finds no tests yet. `git status` shows no `bin/` or `obj/` — next: add xUnit and set up logging.
- 2026-12-18 — xUnit v3 (4.0.4) in Tests. Planned VSTest did not work: the .NET 10 SDK refuses to run xUnit v3 through VSTest, so `global.json` switches `dotnet test` to Microsoft.Testing.Platform, and `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` were dropped; TZ §10 updated. Logging: no code, only configuration — JSON with UTC timestamps in `appsettings.json` (Production, Docker), single-line text in `appsettings.Development.json`; CA2254 is a warning, so an interpolated log message fails the build (checked with a temporary `$"..."` in `Worker.cs`, then reverted); TZ §9 updated. `LoggingConfigurationTests` reads the real appsettings of Api and Collector: 6 tests pass. Collector prints JSON with `--environment Production` and text in Development — next: architecture test (NetArchTest).
- 2026-12-18 — `NetArchTest.Rules` 1.3.2 (last release, netstandard2.0, works on .NET 10). `DependencyTests`: Core must not depend on Infrastructure, Api, Collector, EF Core, Npgsql, Dapper or ASP.NET Core; Infrastructure must not depend on Api or Collector. Assemblies are loaded by name, so Core has no test-only marker type. A failure lists the offending types. Core is still empty, so the rule was proven with a temporary violation: a Core class using `HttpContext` failed the test with its name, then was reverted. 8 tests pass, 0 warnings — next: `docker-compose.yml` with PostgreSQL, `.env.example`.
- 2026-12-19 — Docker Desktop disk image moved from C: to `E:\Docker` (C: had 9.7 GB free); the folder needed an explicit Modify grant for the user. `docker-compose.yml`: `postgres:18.7` (Debian, not Alpine, because of Cyrillic collation; 19.0 is too fresh for Npgsql/EF Core/Testcontainers), port bound to `127.0.0.1`, named volume at `/var/lib/postgresql` (the PostgreSQL 18 layout), `pg_isready` healthcheck, required variables fail fast. `.env.example` is committed; the local `.env` has a random password and is ignored. Verified: without `.env` compose stops with a clear error; container becomes healthy; PostgreSQL 18.7, UTF8, `en_US.utf8`; a test row survived `down`/`up` and was dropped. Build and 8 tests still pass. TZ clarified: vacancies are in Ukrainian, Russian or English — next: GitHub Actions (build and tests).
- 2026-12-19 — Before publishing: commit author email replaced with the GitHub noreply address and the job posting (company name and link) removed from REQUIREMENTS.md and TZ.md, both by rewriting the still unpublished history. Public repository `pugdevgit/VacancyRadar` created, `main` pushed from Rider. `.github/workflows/ci.yml`: push to `main` and pull requests, `ubuntu-24.04`, SDK from `global.json`, restore → build Release → test, `contents: read`, actions pinned by commit SHA, `persist-credentials: false`. First run on `main` is green. Negative check: PR #1 from branch `ci-red-check` with a deliberately failing test turned CI red (Test step, exit code 2); the PR is closed without merging and the branch deleted — next: Dependabot and secret scanning.
- 2026-12-19 — `.github/dependabot.yml`: weekly updates for NuGet (minor and patch grouped), GitHub Actions, the `postgres` image in docker-compose and the .NET SDK in `global.json`; commit prefixes `build:` and `ci:`. Major updates are ignored for the SDK, runtime-bound Microsoft packages (.NET 11 is out, the project stays on .NET 10 LTS) and PostgreSQL (a major upgrade needs `pg_upgrade`). On GitHub: Dependabot alerts and security updates, secret scanning and push protection are on; ruleset `Protect main` blocks deletion and force pushes and requires the `Build and test` check, with repository admins allowed to bypass. Verified: all four Dependabot ecosystems ran successfully and opened no pull requests (everything is current); the ruleset is active. Build and 8 tests pass — next: stage 1, Flyway migration for `vacancies`.
- 2026-12-19 — **Stage 0 retrospective.** What went wrong: (1) the planned VSTest runner did not work with xUnit v3 4.x on the .NET 10 SDK — versions were checked, compatibility was not; (2) a CRLF check with `grep` gave a false "clean" result; (3) the first commits had no type prefix, carried a Co-Authored-By line and were made without the user seeing the message; (4) the personal email and the job posting reached the history and had to be removed by rewriting it before the first push; (5) environment surprises: 9.7 GB free on C: (Docker moved to `E:\Docker`, which needed a permission grant), no Python, GitHub sign-in from Rider needed a token. What we change: before proposing a new package or tool, check its release notes for breaking changes with our SDK; check line endings only with `git ls-files --eol`; commit message rules are now in CLAUDE.md; a new repository starts with the GitHub noreply email and a history check before the first push.
- 2026-12-19 — Stage 1 started; decisions discussed first: Flyway runs as a separate step, not inside the apps (TZ §6, least privilege for the app user later, predictable startup); one database user for now; `bigint` identity key with `unique (source, external_id)`; TZ §5 got "How to add a source". `db/migrations/V1__create_vacancies.sql`: columns from TZ §6, `text` and `timestamptz`, nullable only `company`, `location`, `salary`, `CHECK` on `source` (only `djinni`; DOU will extend it by a migration), non-empty `external_id`, column comments. docker-compose: one-shot `flyway` service on `flyway/flyway:13.15.0-alpine`, waits for a healthy PostgreSQL, migrations mounted read-only at `/flyway/migrations` (the default `/flyway/sql` printed a deprecation warning), strict naming, `clean` disabled, telemetry off. Verified: V1 applied, a second `up` changes nothing, `flyway info` shows Success; in a rolled-back transaction a duplicate key is skipped by `ON CONFLICT` and rejected without it, unknown source, empty `external_id` and explicit `id` are rejected, and a skipped conflict leaves a gap in ids; a badly named file and an edited V1 both stop Flyway. Build and 8 tests pass — next: `IVacancySource` and `DjinniSource`.
- 2026-12-19 — Options discussed first (11 topics), TZ updated: sources live in Infrastructure as adapters, `IVacancySource` is a port in Core; HTML becomes plain text with AngleSharp. Core: `Vacancy` (immutable record, no id), `IVacancySource`, `VacancySources`. Infrastructure: `SafeXml` (DTD prohibited, no resolver), `Rfc822Date` (fixed formats, invariant culture, `+0200` and zone names), `HtmlToText` (scripts and styles dropped, blocks and list items become line breaks), `DjinniFeedParser` (LINQ to XML; a broken item is skipped with a warning, a non-RSS document fails as a whole; `external_id` is the number from `/jobs/<n>-...`), `DjinniSource` (typed `HttpClient`, clear User-Agent, 30 s timeout), `AddVacancySources` with validated `Sources:Djinni:FeedUrl`. Architecture test: Core must not depend on `System.Net.Http` or AngleSharp either. Djinni `robots.txt` does not disallow the RSS feed; one copy saved to `.local/`. A scratch run (not committed) through the real DI path with a stub HTTP handler serving that copy: 38 of 38 items parsed, 0 skipped, unique ids, no HTML left in descriptions, `+02:00` offsets kept, the User-Agent sent; a missing FeedUrl fails validation, a feed with a DTD and a non-RSS document are rejected. The real site was not called twice, to keep the 30-minute rule. Build and 8 tests pass — next: parsing tests on a fictional feed.
- 2026-12-19 — Parsing tests on a fictional feed: [djinni-fictional.xml](tests/VacancyRadar.Tests/Sources/Djinni/Feeds/djinni-fictional.xml) has the structure of the real Djinni feed (escaped HTML, `+0200` dates) with made-up companies and numbers: 3 valid and 4 broken items. Small feeds for edge cases are built in code. Tests: `DjinniFeedParserTests` (mapping, `external_id` from links, skipped items, non-RSS document, XXE and entity expansion), `Rfc822DateTests`, `HtmlToTextTests` (line breaks, list items, entities, dropped scripts, event handlers, `javascript:` links, iframes), `DjinniSourceTests` (real DI registration with a stub `HttpMessageHandler`: URL, User-Agent, error statuses, FeedUrl validation). 80 tests, all pass, no network. `HtmlToText` now collapses empty lines to one line break. Mutation check: allowing DTD, keeping scripts, removing the User-Agent, loosening the id regex and removing zone names each made the matching tests fail. Removing the `+0200` normalization did not: .NET `zzz` already accepts `+0200`, so that code was dead and is removed.
- 2026-12-19 — Timer-based Collector, options discussed first. Core: `IVacancyRepository` port. Infrastructure: `VacancyRadarDbContext` (Npgsql EF Core provider 10.0.4; no mappings yet, they come with the Api), `VacancyRepository` saves a batch in one statement: `INSERT … SELECT FROM unnest(@arrays) ON CONFLICT (source, external_id) DO NOTHING` through `Database.ExecuteSqlAsync` (EF Core has no ON CONFLICT API; values are parameters), dates converted to UTC for `timestamptz`; `AddPersistence` fails with a clear message without `ConnectionStrings:VacancyRadar`. Collector: `VacancyCollector` (one run, a failing source or failed save is logged and the other sources continue, cancellation is not an error), `CollectorWorker` (`BackgroundService` + `PeriodicTimer`, first run at startup, a scope per run for the scoped `DbContext`, a failed run does not stop the host), `CollectorOptions` with `Interval` validated at startup to be at least 30 minutes (the site rule in TZ §5). Template `Worker.cs` removed; HttpClient and EF Core logs lowered to Warning. Dependabot ignores major `Npgsql*` updates (they follow EF Core majors). 13 new tests (93 in total); breaking the cancellation filter, the per-source isolation and the 30-minute check each made the matching tests fail. Live check: connection string in user secrets (set from `.env` without printing the password); one real run stored 38 of 38 vacancies (ids start at 7 after the migration checks); saving the local feed copy twice and a doubled batch in one statement inserted 0, the table still has 38 rows with 38 unique keys. A restart started a run at once, so restarts while debugging could read the site more often than every 30 minutes: `Collector:RunOnStartup` (default true) is false in `appsettings.Development.json`, so in Rider the first run waits one interval; a real run at once is turned on with `Collector__RunOnStartup=true`. Worker tests start the real `CollectorWorker` with fake sources (run at startup, no run when disabled, clean stop while waiting for the timer); a first version of the stop test failed because .NET 10 starts `ExecuteAsync` through `Task.Run` and stopping right away cancels it before it runs, so the test now waits for the first run. The config tests read the real appsettings through a shared `ServiceConfiguration` helper. 98 tests. Still open (for the README "Intentional simplifications"): in Production every restart runs at once; storing the last run time would close it.
- 2026-12-19 — Api on FastEndpoints, options discussed first; TZ §8 and §10 updated, and the Testcontainers work moved into this item, so the endpoints are tested against a real database from the start (the next Testcontainers item keeps only the repository tests). Infrastructure: `VacancyEntity` with an explicit snake_case mapping (no naming-convention package), `DbSet` in `VacancyRadarDbContext`. Api (FastEndpoints 9.0.0): `GET /vacancies` (newest first, `limit` 1–100 with default 20, `source` filter, short items without the description, wrapped in `{ items }` so a cursor can be added in stage 5), `GET /vacancies/{id}` (full vacancy or 404), validation with the FluentValidation that FastEndpoints includes; slices query `DbContext` directly with `AsNoTracking` projections, no read repository. Errors: FastEndpoints Problem Details for 400, `UseStatusCodePages` for empty 404s (also unknown routes), `UseExceptionHandler` for 500 without internals. `GET /health`: built-in health checks with `AddDbContextCheck`, 200 or 503. Tests: `PostgresFixture` starts `postgres` and runs the `flyway` image with `db/migrations` copied in, both tags read from `docker-compose.yml`; `WebApplicationFactory<Program>` in Production with the container's connection string; each test truncates `vacancies`. 17 new tests (115 in total, about 10 s with containers). Mutation check: dropping the ordering, ignoring `limit`, removing either validation rule, a wrong column name, removing `UseStatusCodePages`, `UseExceptionHandler` or the database health check, and always answering 404 each failed the matching tests. Ignoring the `source` filter did not: the CHECK constraint allows only `djinni`, so no test can store a vacancy the filter must drop; the test is marked to seed both sources when `DouSource` arrives. Live check on the local database (38 real vacancies): health 200, newest first, default 20 items, details with the description, 404 and 400 as Problem Details. The Api connection string is in its own user secrets — next: OpenAPI description and Swagger UI.
