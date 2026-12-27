# Design decisions

A short record of the main technical decisions: what was chosen, what else was considered and why.
The specification ([TZ.md](../TZ.md)) says *what* the system does; this file says *why* it is built this way.
New decisions are added at the end; a changed decision gets a new entry that points to the old one.

| # | Decision | Date |
|---|---|---|
| D01 | [.NET 10 LTS with central build settings](#d01-net-10-lts-with-central-build-settings) | 2026-12-18 |
| D02 | [Ports and adapters, enforced by architecture tests](#d02-ports-and-adapters-enforced-by-architecture-tests) | 2026-12-18 |
| D03 | [xUnit v3 on Microsoft.Testing.Platform](#d03-xunit-v3-on-microsofttestingplatform) | 2026-12-18 |
| D04 | [PostgreSQL 18 on the Debian image](#d04-postgresql-18-on-the-debian-image) | 2026-12-19 |
| D05 | [CI and dependency updates](#d05-ci-and-dependency-updates) | 2026-12-19 |
| D06 | [Flyway owns the schema](#d06-flyway-owns-the-schema) | 2026-12-19 |
| D07 | [Surrogate identity key and a business key per source](#d07-surrogate-identity-key-and-a-business-key-per-source) | 2026-12-19 |
| D08 | [Untrusted XML: DTD prohibited](#d08-untrusted-xml-dtd-prohibited) | 2026-12-19 |
| D09 | [Feed HTML becomes plain text with AngleSharp](#d09-feed-html-becomes-plain-text-with-anglesharp) | 2026-12-19 |
| D10 | [Feed parser separated from HTTP](#d10-feed-parser-separated-from-http) | 2026-12-19 |
| D11 | [Fictional test feeds](#d11-fictional-test-feeds) | 2026-12-19 |
| D12 | [Batch insert with ON CONFLICT through EF Core](#d12-batch-insert-with-on-conflict-through-ef-core) | 2026-12-19 |
| D13 | [Collector loop: BackgroundService and PeriodicTimer](#d13-collector-loop-backgroundservice-and-periodictimer) | 2026-12-19 |
| D14 | [Microservices only from stage 3](#d14-microservices-only-from-stage-3) | 2026-12-19 |
| D15 | [Read endpoints query DbContext directly](#d15-read-endpoints-query-dbcontext-directly) | 2026-12-19 |
| D16 | [Errors as Problem Details from three places](#d16-errors-as-problem-details-from-three-places) | 2026-12-19 |
| D17 | [Health check through the database](#d17-health-check-through-the-database) | 2026-12-19 |
| D18 | [Endpoint tests on a real PostgreSQL with the same migrations](#d18-endpoint-tests-on-a-real-postgresql-with-the-same-migrations) | 2026-12-19 |
| D19 | [OpenAPI from the built-in generator, shown in Swagger UI](#d19-openapi-from-the-built-in-generator-shown-in-swagger-ui) | 2026-12-21 |
| D20 | [User data: one filter with jsonb words, composite keys](#d20-user-data-one-filter-with-jsonb-words-composite-keys) | 2026-12-21 |
| D21 | [Scoring as a pure function with its own word search](#d21-scoring-as-a-pure-function-with-its-own-word-search) | 2026-12-21 |
| D22 | [Work format and city reject, unknown values do not](#d22-work-format-and-city-reject-unknown-values-do-not) | 2026-12-21 |
| D23 | [English level and experience are recognized in context](#d23-english-level-and-experience-are-recognized-in-context) | 2026-12-21 |
| D24 | [One user from the settings behind an interface](#d24-one-user-from-the-settings-behind-an-interface) | 2026-12-21 |
| D25 | [PUT by vacancy id for applications](#d25-put-by-vacancy-id-for-applications) | 2026-12-21 |
| D26 | [Score again only what is out of date](#d26-score-again-only-what-is-out-of-date) | 2026-12-21 |
| D27 | [Send first, then mark as sent](#d27-send-first-then-mark-as-sent) | 2026-12-21 |
| D28 | [Split DOU titles, share the RSS code](#d28-split-dou-titles-share-the-rss-code) | 2026-12-21 |
| D29 | [Small Docker images without a shell](#d29-small-docker-images-without-a-shell) | 2026-12-22 |
| D30 | [RabbitMQ with the official client](#d30-rabbitmq-with-the-official-client) | 2026-12-22 |
| D31 | [Messages with ids, retries inside the queue](#d31-messages-with-ids-retries-inside-the-queue) | 2026-12-22 |
| D32 | [A message only wakes up Notifier](#d32-a-message-only-wakes-up-notifier) | 2026-12-22 |
| D33 | [Matcher scores by message and checks the database](#d33-matcher-scores-by-message-and-checks-the-database) | 2026-12-22 |
| D34 | [Separate connections and a clean stop](#d34-separate-connections-and-a-clean-stop) | 2026-12-22 |
| D35 | [The time of the last reading is in the database](#d35-the-time-of-the-last-reading-is-in-the-database) | 2026-12-23 |
| D36 | [Telegram: a second channel with its own mark](#d36-telegram-a-second-channel-with-its-own-mark) | 2026-12-23 |
| D37 | [Outbox in Collector](#d37-outbox-in-collector) | 2026-12-23 |
| D38 | [Failed messages are moved back in the RabbitMQ panel](#d38-failed-messages-are-moved-back-in-the-rabbitmq-panel) | 2026-12-23 |
| D39 | [Several messages at once through a Channel](#d39-several-messages-at-once-through-a-channel) | 2026-12-23 |
| D40 | [Rows are locked in one order](#d40-rows-are-locked-in-one-order) | 2026-12-23 |
| D41 | [A stop is not a failed attempt](#d41-a-stop-is-not-a-failed-attempt) | 2026-12-23 |
| D42 | [Keycloak with its settings in the repository](#d42-keycloak-with-its-settings-in-the-repository) | 2026-12-23 |
| D43 | [The Api checks tokens itself, the login can be off](#d43-the-api-checks-tokens-itself-the-login-can-be-off) | 2026-12-23 |
| D44 | [The Telegram chat belongs to one user](#d44-the-telegram-chat-belongs-to-one-user) | 2026-12-23 |
| D45 | [Separate data is checked by a test of all addresses](#d45-separate-data-is-checked-by-a-test-of-all-addresses) | 2026-12-25 |
| D46 | [A limit of requests for every user](#d46-a-limit-of-requests-for-every-user) | 2026-12-25 |
| D47 | [A million fictional vacancies in a database of their own](#d47-a-million-fictional-vacancies-in-a-database-of-their-own) | 2026-12-25 |
| D48 | [k6 with a fixed number of requests per second](#d48-k6-with-a-fixed-number-of-requests-per-second) | 2026-12-26 |
| D49 | [One index for the list and pages without numbers](#d49-one-index-for-the-list-and-pages-without-numbers) | 2026-12-26 |
| D50 | [Full-text search in two steps](#d50-full-text-search-in-two-steps) | 2026-12-26 |
| D51 | [Kubernetes with Kustomize, migrations before every start](#d51-kubernetes-with-kustomize-migrations-before-every-start) | 2026-12-26 |
| D52 | [The services in Kubernetes: one common part, different updates](#d52-the-services-in-kubernetes-one-common-part-different-updates) | 2026-12-27 |
| D53 | [Login in Kubernetes: Keycloak under its own name, Swagger UI for trying it](#d53-login-in-kubernetes-keycloak-under-its-own-name-swagger-ui-for-trying-it) | 2026-12-27 |
| D54 | [Old vacancies are deleted after a year](#d54-old-vacancies-are-deleted-after-a-year) | 2026-12-27 |

## D01. .NET 10 LTS with central build settings
- **Decision.** .NET 10 (LTS), SDK pinned in `global.json` with `rollForward: latestPatch`. Nullable reference types, latest analyzers and `TreatWarningsAsErrors` for every project in [Directory.Build.props](../Directory.Build.props). Package versions in one place with Central Package Management ([Directory.Packages.props](../Directory.Packages.props)).
- **Alternatives.** .NET 11 (STS: shorter support); per-project settings and versions (drift between projects).
- **Why.** The project should build the same way for years. Warnings as errors keep the build at zero warnings; for example, CA2254 stops interpolated strings in log calls.

## D02. Ports and adapters, enforced by architecture tests
- **Decision.** Core holds the model and the ports (`IVacancySource`, `IVacancyRepository`) and references nothing. Infrastructure implements them (HTTP, RSS, PostgreSQL). Api and Collector compose them.
- **Alternatives.** One project per service with everything inside; sources inside Collector (the first version of the TZ).
- **Why.** Business logic is tested without a network or a database, and a second source or storage is a new adapter. [DependencyTests.cs](../tests/VacancyRadar.Tests/Architecture/DependencyTests.cs) fails the build if Core references Infrastructure, EF Core, Npgsql, Dapper, ASP.NET Core, `System.Net.Http` or AngleSharp.

## D03. xUnit v3 on Microsoft.Testing.Platform
- **Decision.** xUnit v3 with Microsoft.Testing.Platform, selected in `global.json`; the test project is an executable.
- **Alternatives.** VSTest with `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio`.
- **Why.** xUnit v3 4.x did not run under VSTest on the .NET 10 SDK. Microsoft.Testing.Platform is the newer runner and works with `dotnet test`, Rider and CI.

## D04. PostgreSQL 18 on the Debian image
- **Decision.** `postgres:18.7` (Debian, glibc) in Docker Compose, bound to `127.0.0.1`, data in a named volume mounted at `/var/lib/postgresql` (the PostgreSQL 18 layout).
- **Alternatives.** The Alpine image (smaller).
- **Why.** Vacancies are in Ukrainian, Russian and English. Alpine uses musl, whose locale support for collation is limited, so Cyrillic text may sort incorrectly; the Debian image sorts it with glibc locales.

## D05. CI and dependency updates
- **Decision.** GitHub Actions on push to main and on pull requests: restore, Release build, tests. Actions pinned by commit SHA, `permissions: contents: read`, `persist-credentials: false`. Dependabot weekly for NuGet, Actions, Docker images and the SDK; major updates ignored for the SDK, runtime-bound Microsoft packages, `Npgsql*` and PostgreSQL.
- **Alternatives.** Actions pinned by tag; no automatic updates.
- **Why.** A tag can be moved to other code, a SHA cannot. Updates arrive as pull requests that CI checks, while the project stays on the LTS line. The pipeline was proven to fail: a pull request with `Assert.Fail` turned it red.

## D06. Flyway owns the schema
- **Decision.** Plain SQL migrations in [db/migrations](../db/migrations), applied by a one-shot `flyway` container. EF Core never creates or alters tables. A committed migration is never edited; mistakes are fixed by a new one.
- **Alternatives.** EF Core migrations.
- **Why.** The schema is reviewed as SQL and serves every client (EF Core, Dapper, psql). Flyway validates names and checksums: a misnamed file and an edited applied migration were both rejected in a check. Both tools take a database lock, so concurrent startup was not a deciding factor.

## D07. Surrogate identity key and a business key per source
- **Decision.** `id bigint GENERATED ALWAYS AS IDENTITY` as the primary key; `UNIQUE (source, external_id)` as the duplicate key; a CHECK constraint lists the known sources. For Djinni, `external_id` is the number from the link (`/jobs/863059-...` → `863059`).
- **Alternatives.** GUID keys; the RSS `guid` as the duplicate key.
- **Why.** A sequential bigint keeps indexes compact; `ALWAYS` rejects an explicit id. The Djinni `guid` contains a timestamp, so it is not stable. Each source keeps its own key; the same vacancy on two sites is two rows (an intentional simplification).

## D08. Untrusted XML: DTD prohibited
- **Decision.** Every feed is loaded through [SafeXml.cs](../src/VacancyRadar.Infrastructure/Rss/SafeXml.cs): `DtdProcessing.Prohibit`, `XmlResolver = null`.
- **Alternatives.** Default reader settings.
- **Why.** A DTD enables XXE (reading local files or internal URLs through entities) and entity expansion attacks. The settings are explicit so the intent survives refactoring. Tests send both attacks and expect a rejection.

## D09. Feed HTML becomes plain text with AngleSharp
- **Decision.** [HtmlToText.cs](../src/VacancyRadar.Infrastructure/Html/HtmlToText.cs) parses descriptions with AngleSharp, drops `script`, `style`, `iframe` and similar elements, turns blocks, `<br>` and list items into line breaks, and stores only text.
- **Alternatives.** Regular expressions; an HTML sanitizer that keeps safe tags.
- **Why.** Regular expressions cannot parse HTML reliably. Nothing in the product needs formatting, and stored text cannot execute in a browser or an email.

## D10. Feed parser separated from HTTP
- **Decision.** `DjinniFeedParser` maps a stream to vacancies; `DjinniSource` downloads with a typed `HttpClient` from `IHttpClientFactory` (clear User-Agent, 30 s timeout) and calls the parser. A broken item is skipped with a warning; a document that is not RSS fails as a whole. Dates are parsed as RFC 822 with fixed formats and the invariant culture into `DateTimeOffset`.
- **Alternatives.** One class that downloads and parses; `new HttpClient()` per call.
- **Why.** The parser is tested with files and no mocks; the HTTP part is tested through the real DI registration with a stub handler. The factory manages handler lifetimes and DNS changes.

## D11. Fictional test feeds
- **Decision.** Test feeds in the repository copy the structure of real feeds but contain made-up companies, texts and numbers. A real copy is kept only locally, in the Git-ignored `.local/` folder, for one-off checks.
- **Alternatives.** Real feeds as fixtures.
- **Why.** The repository is public; copies of real job postings must not be published.

## D12. Batch insert with ON CONFLICT through EF Core
- **Decision.** [VacancyRepository.cs](../src/VacancyRadar.Infrastructure/Persistence/VacancyRepository.cs) saves a batch in one statement: `INSERT … SELECT FROM unnest(@arrays) ON CONFLICT (source, external_id) DO NOTHING`, through `Database.ExecuteSqlAsync` with parameters. Dates are converted to UTC for `timestamptz`.
- **Alternatives.** EF Core `AddRange` after a SELECT of existing keys; one INSERT per vacancy; Dapper.
- **Why.** Only the database can reject duplicates atomically, including when two collectors write at once; "SELECT, then INSERT" has a race, and one duplicate fails a whole `SaveChanges`. One statement means one round trip, and the returned row count gives "new" versus "already stored". EF Core has no ON CONFLICT API, and Dapper is reserved for search (TZ §6). A skipped conflict still advances the identity sequence, so ids have gaps.

## D13. Collector loop: BackgroundService and PeriodicTimer
- **Decision.** [CollectorWorker.cs](../src/VacancyRadar.Collector/CollectorWorker.cs) runs [VacancyCollector.cs](../src/VacancyRadar.Collector/VacancyCollector.cs) on a `PeriodicTimer`, with a new DI scope per run. A failing source is logged and the others continue; a failed run does not stop the host; cancellation on shutdown is not an error. `Collector:Interval` must be at least 30 minutes (the site rule in TZ §5). `Collector:RunOnStartup` is off in Development, so restarts while debugging do not read the site.
- **Alternatives.** `System.Threading.Timer`; Quartz.NET or Hangfire; an external cron that runs the app once.
- **Why.** `PeriodicTimer` awaits each run, so runs never overlap. The scoped `DbContext` must not live in a singleton. Since .NET 8 an unhandled exception in a `BackgroundService` stops the host, so each run catches its own errors. In Production a restart still starts a run at once; storing the last run time would close that gap (done in D35, which replaces the timer).

## D14. Microservices only from stage 3
- **Decision.** Stages 1–2 are one vertical slice: Collector and Api are two processes over one database. Stage 3 splits out Matcher and Notifier with RabbitMQ, an outbox and idempotent consumers.
- **Alternatives.** Microservices from the start.
- **Why.** A split adds a network, queues and consistency work. It pays off where there is a reason: slow, failing email delivery must not block collection. Until then the services share a schema and are not microservices yet.

## D15. Read endpoints query DbContext directly
- **Decision.** Each Api slice ([ListVacancies](../src/VacancyRadar.Api/Features/Vacancies/ListVacancies), [GetVacancy](../src/VacancyRadar.Api/Features/Vacancies/GetVacancy)) owns its request, validator, response and query. The query uses `VacancyRadarDbContext` with `AsNoTracking` and a `Select` straight into the response record. `VacancyEntity` is mapped to the Flyway table with explicit column names. The list is returned as `{ "items": [...] }` without descriptions.
- **Alternatives.** Read methods on a repository port in Core; MediatR handlers; mapping the Core `Vacancy`; the `EFCore.NamingConventions` package for snake_case.
- **Why.** Writes go through a port because they have a rule to protect (no duplicates); reads have none, so a repository would only pass calls through and push Api-only models into Core. The projection reads only the needed columns, and in stage 5 the search can move to Dapper inside one folder. FastEndpoints already is the request handler, so MediatR would add a second dispatch layer. The Core `Vacancy` has no id on purpose, and eleven explicit column names are cheaper than a dependency. The two slices repeat fields on purpose, so one can change without the other. The wrapper object leaves room for a pagination cursor without a breaking change.

## D16. Errors as Problem Details from three places
- **Decision.** Validation errors (400) come from FastEndpoints with `UseProblemDetails()`; empty error responses such as 404 for an unknown id or route get a body from `UseStatusCodePages()`; unhandled exceptions become a 500 through `UseExceptionHandler()` with `AddProblemDetails()`, without a stack trace or connection details.
- **Alternatives.** Building a `ProblemHttpResult` by hand in each endpoint; a custom exception middleware.
- **Why.** Every error a client sees has one format (RFC 9457) with no per-endpoint code, and nothing internal leaks. Tests check the status and the `application/problem+json` content type for each case.

## D17. Health check through the database
- **Decision.** `GET /health` uses the built-in ASP.NET Core health checks with `AddDbContextCheck<VacancyRadarDbContext>()`: 200 `Healthy` when PostgreSQL answers, 503 `Unhealthy` when it does not.
- **Alternatives.** An endpoint that always answers "OK"; the third-party `AspNetCore.HealthChecks.NpgSql`.
- **Why.** A health check that cannot see the database reports a broken Api as healthy. The Microsoft package uses the same `DbContext` and connection string as the endpoints. Separate liveness and readiness probes come with Kubernetes (stage 6).

## D18. Endpoint tests on a real PostgreSQL with the same migrations
- **Decision.** [PostgresFixture.cs](../tests/VacancyRadar.Tests/Support/Database/PostgresFixture.cs) starts PostgreSQL in Testcontainers and runs the Flyway image against it on a container network, with `db/migrations` copied in. Both image tags are read from `docker-compose.yml`. The Api runs in memory through `WebApplicationFactory<Program>` in the Production environment; each test empties the table first, and the database tests run in one xUnit collection, one after another.
- **Alternatives.** Replacing the query with a fake; EF Core InMemory or SQLite; applying the SQL files directly from the test.
- **Why.** A fake cannot catch a wrong column name or a broken query, and InMemory or SQLite behave differently from PostgreSQL (Microsoft advises against them for this). Running the real Flyway image tests the migrations exactly as they are applied in Docker Compose, and reading the tags from that file keeps the tests on the same versions after Dependabot updates. The cost is Docker on every test run and about 10 seconds for the containers; GitHub runners have Docker.

## D19. OpenAPI from the built-in generator, shown in Swagger UI
- **Decision.** `FastEndpoints.OpenApi`, based on `Microsoft.AspNetCore.OpenApi`, generates `/openapi/v1.json`; `Swashbuckle.AspNetCore.SwaggerUI` shows it at `/swagger`. Both exist only in Development ([ApiDescription.cs](../src/VacancyRadar.Api/OpenApi/ApiDescription.cs)). Endpoint texts are set with `Summary()`, field texts come from XML comments.
- **Alternatives.** `FastEndpoints.Swagger` (named in the first version of the TZ): based on NSwag, no new features since FastEndpoints 8.2, to be deprecated. Scalar instead of Swagger UI: a more modern page, but on localhost it shows an advertisement, a deploy panel and an AI chat unless they are switched off. No UI at all: harder to demonstrate.
- **Why.** A new project should not start on a frozen package. Swagger UI is known to almost everyone and needs no settings; it only reads the JSON, so it can be replaced without touching the endpoints. [OpenApiTests.cs](../tests/VacancyRadar.Tests/Api/OpenApiTests.cs) checks what clients rely on (paths, the range and default of `limit`, error responses, nothing in Production) rather than a snapshot, which would break on every formatting change of the generator.

## D20. User data: one filter with jsonb words, composite keys
- **Decision.** Three migrations, one per topic: users with filters, scores, applications. A user has one filter (`tenant_id` is its primary key); keywords and stop words are `jsonb` objects "word → points", checked by the database to hold only positive numbers. `matches` and `applications` use the pair (`tenant_id`, `vacancy_id`) as the primary key. Deleting a user deletes their data; deleting a vacancy deletes its scores but is refused while an application exists.
- **Alternatives.** A table of words with a row per weight; several filters per user; surrogate ids with a separate unique constraint; one migration for all four tables.
- **Why.** A filter is always read and saved as a whole (`PUT /filters`), and no query searches by a single word, so a separate table would only add joins. The composite key makes a second score or a repeated email for the same vacancy impossible without extra code. Scores can be calculated again, notes of the user cannot, hence the different delete rules. No indexes beyond the keys: they are added in stage 5, where they can be measured.

## D21. Scoring as a pure function with its own word search
- **Decision.** [VacancyScorer.cs](../src/VacancyRadar.Core/Scoring/VacancyScorer.cs) takes a vacancy and a filter and returns points, "passed" and the found words with their points. A word counts once, the title weighs the same as the description. [WordSearch.cs](../src/VacancyRadar.Core/Scoring/WordSearch.cs) finds whole words by checking the neighbouring characters.
- **Alternatives.** A plain substring search (`Java` is found in `JavaScript`); a regular expression with `\b` (sees no boundary after `C#` or before `.NET`); PostgreSQL full-text search (its parser drops the `#` of `C#`, and scoring would need a database).
- **Why.** Scoring has no database, clock or network, so it is tested in milliseconds and can later move to a separate service unchanged. Counting a word once keeps long texts from winning by length. The reasons explain every score to the user. Known limits: word forms are not recognized, and `C` is also found in `Objective-C`.

## D22. Work format and city reject, unknown values do not
- **Decision.** A vacancy that clearly names another work format or city does not pass, whatever its points. If it says nothing, it passes and is flagged. English level and experience will only be flagged. [WorkFormatDetector.cs](../src/VacancyRadar.Core/Scoring/WorkFormatDetector.cs) and [CityDetector.cs](../src/VacancyRadar.Core/Scoring/CityDetector.cs) recognize the values with regular expressions in English, Ukrainian and Russian; [RequirementChecker.cs](../src/VacancyRadar.Core/Scoring/RequirementChecker.cs) compares them with the filter.
- **Alternatives.** Subtract points for a mismatch (many keywords would outweigh "office only", and one more number has to be tuned); only flag every mismatch (the email fills with unsuitable vacancies); reject on every mismatch, experience included (a recognition error hides a good vacancy); an LLM for recognition (cost, network and unstable answers for a task that a few patterns solve).
- **Why.** Hiding a suitable vacancy is worse than showing an extra one, so only clear phrases count: "work in an office" is a format, "free lunches at the office" is not; "Kyiv time" is not a city. Known limits: negations ("no remote work") are not understood, only 16 large Ukrainian cities are known in all three languages, city districts are not recognized.

## D23. English level and experience are recognized in context
- **Decision.** A number of years counts only together with words about experience or development, and a level only in the same phrase as the word "English". From a range the lower number is taken, from several experience requirements the largest. "Good English" stays unknown. If the vacancy asks for more than the user has, it passes with a flag. Code: [ExperienceDetector.cs](../src/VacancyRadar.Core/Scoring/ExperienceDetector.cs), [EnglishLevelDetector.cs](../src/VacancyRadar.Core/Scoring/EnglishLevelDetector.cs).
- **Alternatives.** Take any number next to "years" (the stored vacancies contain "over 50 years" about a company and "tenure of 5+ years" about its employees); take any `B1` (one vacancy mentions the product SAP B1); guess a level for "good English" (a guess looks like a fact to the user).
- **Why.** The rules come from reading real vacancies, not from assumptions, and an unknown value is more honest than a wrong one. Known limits: numbers written as words ("two years") are not recognized; "a company with 10 years of experience" is taken for a requirement, only numbers above 15 are ignored; Ukrainian and Russian names are known only for the level "above the average" (B2).

## D24. One user from the settings behind an interface
- **Decision.** Until login appears in stage 4, every request belongs to the user whose email is in `Tenant:Email`; the user is added to the database on the first request. Endpoints know only [ICurrentTenant](../src/VacancyRadar.Api/Tenants/ICurrentTenant.cs). The Api does not start without a valid email. `PUT /filters` replaces the whole filter with one `INSERT ... ON CONFLICT DO UPDATE`.
- **Alternatives.** The email in the body of `PUT /filters`, or a user number in a header (anyone could name another user, and all of it is thrown away in stage 4); a migration that inserts the user (a personal email in a public repository); `PATCH` (more rules for a filter that is always edited as a whole).
- **Why.** The data already belongs to a user, so adding login changes one class and no endpoint. The settings keep the email out of Git. One statement makes two simultaneous first requests safe, which "SELECT, then INSERT" in code would not; a test holds a transaction open to make them collide every time.

## D25. PUT by vacancy id for applications
- **Decision.** `PUT /applications/{vacancyId}` creates the application or replaces its status and note; there is no `POST`. Repeating a request changes nothing, not even the time of the last change. Any status may follow any other. Code: [PutApplicationEndpoint.cs](../src/VacancyRadar.Api/Features/Applications/PutApplication/PutApplicationEndpoint.cs), [ApplicationRepository.cs](../src/VacancyRadar.Infrastructure/Persistence/ApplicationRepository.cs).
- **Alternatives.** `POST` that creates and `PATCH` that changes (two endpoints; the client has to know whether the application exists; the code has to tell "no note sent" from "remove the note"); `POST` that does both (clients expect it to create something new every time); allowed transitions between statuses (a mistake could not be corrected).
- **Why.** `POST` fits when the server chooses the id. Here the address is known in advance, because a user has one application per vacancy, so sending a request twice is safe. The price is that the client sends the note together with every new status; with two fields that is acceptable. One statement inserts only if the vacancy exists, so 404 needs no separate query.

## D26. Score again only what is out of date
- **Decision.** After every collection run (since D33: every 30 minutes) [VacancyMatcher.cs](../src/VacancyRadar.Matcher/VacancyMatcher.cs) scores vacancies that have no score for the current version of the filter. The version is `filters.updated_at`, copied into `matches.filter_updated_at` and compared for equality. Vacancies already sent by email are never scored again. Only vacancies published within the last 7 days are scored; the number is a setting that is read again on every run.
- **Alternatives.** Score only new vacancies (a changed filter would not affect the collected ones); score everything on every run (the work grows with the table); compare the time of scoring with the time of the filter (a filter saved while scoring is running would leave old scores that look fresh); no age limit (after a filter change the email would offer vacancies that closed months ago).
- **Why.** Usually only a few new vacancies are scored, and after a filter change all fresh ones, once. 7 days is a starting value: the program runs on a home computer, so the limit has to cover a weekend when it is switched off. It does not affect how fast an email arrives: that depends on the collection interval of 30 minutes.

## D27. Send first, then mark as sent
- **Decision.** After scoring, [VacancyNotifier.cs](../src/VacancyRadar.Notifier/VacancyNotifier.cs) sends each user one email with all suitable vacancies that were not sent yet and only then fills `matches.notified_at`. A failed email changes nothing in the database, so its vacancies go out with the next run. Emails are sent with MailKit; during development and in tests they go to [Mailpit](../docker-compose.yml), which delivers nothing and shows them in the browser.
- **Alternatives.** Mark first, then send (an error in between loses vacancies, and nobody notices); one email per vacancy (many emails at once after a filter change); a separate table of emails to send (needed when several services take part, so it comes with RabbitMQ in stage 3); `SmtpClient` from .NET (Microsoft itself recommends MailKit for new code); a fake mail server in tests (would not show how the email looks).
- **Why.** The mail server and the database cannot share one transaction, so either a repeat or a loss is possible if the program stops between the two steps. A repeated email is a small annoyance, a lost vacancy defeats the purpose of the project. The shutdown signal is ignored while vacancies are being marked, which makes a repeat rare.
- **Limits.** "Accepted by the mail server" does not mean "delivered": later bounces are not tracked.

## D28. Split DOU titles, share the RSS code
- **Decision.** DOU gives the position, company, salary and cities in one line, and [DouTitle.cs](../src/VacancyRadar.Infrastructure/Sources/Dou/DouTitle.cs) splits it into fields. Reading RSS, which is the same for both sites, moved from the Djinni parser to [RssVacancyReader.cs](../src/VacancyRadar.Infrastructure/Rss/RssVacancyReader.cs); a source keeps only its link format and its mapping to `Vacancy`.
- **Alternatives.** Keep the title whole (little code, but no company and salary in the email); open every vacancy page (exact data, but many requests, and it breaks when the design changes); copy the Djinni parser (every fix has to be made twice); a base class for sources (works, but ties the sources to each other more than a function does); merge equal titles from two sites (may hide a different vacancy with the same title).
- **Why.** All 25 titles of the real feed have the same form, so simple rules are enough. A title of another form is kept as it is, and nothing is lost. The shared code appeared with the second source, when it was clear what is really common; the parsing checks in the Djinni tests did not change, which shows that Djinni works as before.
- **Limits.** A company with a comma in its name is split wrongly. A vacancy published on both sites comes twice.

## D29. Small Docker images without a shell
- **Decision.** Each service has a Dockerfile with two stages ([Api](../src/VacancyRadar.Api/Dockerfile), [Collector](../src/VacancyRadar.Collector/Dockerfile), [Matcher](../src/VacancyRadar.Matcher/Dockerfile), [Notifier](../src/VacancyRadar.Notifier/Dockerfile)): the SDK image builds, and the program runs in `noble-chiseled-extra`, a small image without a shell and a package manager, as a non-root user. `docker compose up -d` starts the whole system. [.dockerignore](../.dockerignore) lists what may enter an image instead of what may not.
- **Alternatives.** One stage with the SDK (sources and build tools stay in the image); `dotnet publish` with container support (no Dockerfile, but it is less visible how the image is made, and the requirement names Dockerfile); Alpine (small too, but with musl instead of glibc); chiseled without "extra" (no ICU, so texts could be compared differently than in the tests); a Compose profile for the services (easier debugging, but it is easy to forget the flag and stay without emails).
- **Why.** Less in the image means less to attack and to update. Secrets cannot get into an image by accident, because a new file is left out until it is listed. Project files are copied before the code, so packages are not downloaded again after every change.
- **Limits.** Without a shell nobody can log in to the container, so problems are found through logs, and Compose has no health check for the Api. Collector reads the sites every time its container starts (until D35).

## D30. RabbitMQ with the official client
- **Decision.** From stage 3 the services talk through RabbitMQ and use the official `RabbitMQ.Client`. The server runs in [docker-compose.yml](../docker-compose.yml) from the image with the management panel and with the default user `guest`; the ports are open only to this computer. The host name is fixed and the data is in a volume, so messages survive a new container.
- **Alternatives.** MassTransit (much is ready, but version 9 needs a paid license, and version 8 is maintained only until about the end of 2026); EasyNetQ or Wolverine (free and shorter code, but they hide confirmations, retries and the dead-letter queue); a table in PostgreSQL as a queue (no new server, enough for this load); the image without the panel (smaller, but queues are visible only through commands); an own password in `.env` (safer, but one more required setting, without which no `docker compose` command works).
- **Why.** The goal of the stage is to show how a message queue works, so these parts should be visible in the code. In a large team a ready library may be the better choice, with its license taken into account. For two sites and one user one process would be enough: the queue is here to learn from, and it brings one real benefit: a service that is switched off loses nothing.
- **Limits.** There is one RabbitMQ server, so while it is down nothing is passed on. Everyone knows the password of `guest`, so any program on this computer can read the queues; before the system moves to a server (stage 6) it gets its own user and password.

## D31. Messages with ids, retries inside the queue
- **Decision.** A message holds only ids, one message per vacancy, and the receiver reads the data from the database. Sending waits for the confirmation of RabbitMQ ([RabbitMqPublisher.cs](../src/VacancyRadar.Infrastructure/Messaging/RabbitMqPublisher.cs)); a message leaves the queue only after it was handled ([RabbitMqConsumer.cs](../src/VacancyRadar.Infrastructure/Messaging/RabbitMqConsumer.cs)). A failed message is delivered again by the quorum queue itself, after 30 seconds, a minute and so on; after 10 failures it goes to a dead-letter queue ([RabbitMqTopology.cs](../src/VacancyRadar.Infrastructure/Messaging/RabbitMqTopology.cs)). Every service creates the queues, and after a lost connection it connects again with its own loop.
- **Alternatives.** The whole vacancy in the message (no query, but large messages and a copy that gets old); one message with a list of vacancies (one bad vacancy holds up the rest); a wait inside the consumer before the next attempt (blocks other messages); extra queues with a time limit for each delay (the usual way before RabbitMQ 4.3, more queues to explain); queues described in a file for the server (sender and receiver would depend on a separate setup step); the recovery built into the client (does not cover the first connection and a cancelled consumer, so a loop is needed anyway).
- **Why.** The database is the source of truth, so a lost, repeated or late message does no harm. The delays give the database time to restart, and other vacancies go on meanwhile.
- **Limits.** The settings of an existing queue cannot be changed, only a new queue gets them. RabbitMQ counts only rejected messages as failed, so the consumer must use `BasicReject` and not `BasicNack`; a test covers this. Messages in the dead-letter queue wait until a person looks at them.

## D32. A message only wakes up Notifier
- **Decision.** Notifier is a service of its own. The handler of `VacancyMatched` only sets a signal and confirms the message ([NotificationSignal.cs](../src/VacancyRadar.Notifier/NotificationSignal.cs)). One loop ([NotifierWorker.cs](../src/VacancyRadar.Notifier/NotifierWorker.cs)) waits 30 seconds after the first signal and then sends everything unsent from the database in one email. The same loop runs at startup and every 30 minutes without any message. The messages are sent after all scores are saved (by Collector at first, by Matcher since D33). The age limit (`Matching:MaxVacancyAgeDays`) is checked only when a vacancy is scored, no longer when it is sent.
- **Alternatives.** One email per message (many emails after a filter change); confirming the messages only after the email was sent (messages would be held for half a minute, and an email for many messages would have to be tied to all of them); a timer without messages (simpler, but an email comes up to 30 minutes later, or the database is asked all the time); messages without a timer (after a failure of the mail server the vacancies would wait for the next suitable one); the age limit in both services (two settings that must stay equal, otherwise vacancies are scored but silently never sent).
- **Why.** `matches.notified_at` already says what was sent, so the queue does not have to remember it: a lost message only delays an email, a repeated one sends nothing. The queue makes the email fast, the database makes it reliable. Without the second age check a vacancy is not lost when the mail server or Notifier is down for days.
- **Limits.** Only one Notifier may run at a time: two would read the same unsent vacancies. If the program stops right after sending, the email still comes twice (D27). A signal is kept in memory, so after a crash the vacancies are found by the run at startup. All services read the same tables, so a change of the schema concerns all of them.

## D33. Matcher scores by message and checks the database
- **Decision.** Scoring is a service of its own. Collector saves the vacancies and sends one message for each new one; the ids come from `INSERT … RETURNING id`. [VacancyMatcher.cs](../src/VacancyRadar.Matcher/VacancyMatcher.cs) has two ways in. A message scores its vacancy for every filter, also when it already has an up-to-date score. A check at startup and every 30 minutes scores everything that has none, like before (D26). Both save the score first and then tell Notifier.
- **Alternatives.** Only messages (a changed filter would not affect the vacancies already collected, and a lost message would lose a vacancy); only the check (an email would come up to 30 minutes later); a message that skips a vacancy with an up-to-date score (if the first attempt stopped between saving the score and telling Notifier, the second one would do nothing); a message from Api about a changed filter (it would apply at once, but one more message and a queue for something that happens rarely).
- **Why.** The work is done inside the handler, so an error means a repeated message, and nothing has to be remembered. Repeating is harmless: saving a score twice changes nothing, and Notifier sends only what was not sent. For the same reason several Matchers may run at once.
- **Limits.** A changed filter applies within 30 minutes. After a start some vacancies may be scored twice, by the check and by the messages that were waiting. If RabbitMQ is down while Collector runs, new vacancies wait for the next check; an outbox will close this gap (done in D37).

## D34. Separate connections and a clean stop
- **Decision.** A service that reads and sends messages has two connections to RabbitMQ: [RabbitMqConsumer.cs](../src/VacancyRadar.Infrastructure/Messaging/RabbitMqConsumer.cs) opens its own. When the service stops, it finishes and confirms the current message, leaves alone those that RabbitMQ has sent ahead, and only then closes the channel.
- **Alternatives.** One connection for both (saves a connection, but see below); cancelling the current message (simpler, but work that is almost done is repeated); a longer stop timeout in Docker (hides the problem).
- **Why.** Matcher is the first service that sends a message while it handles one, and with one connection its stop sometimes took 20–30 seconds, while Docker waits for 10 and then kills the program. Closing a channel waits for the handler and blocks the whole connection meanwhile; the handler waits for an answer on the same connection. That is a deadlock that ends only with a timeout. RabbitMQ also recommends two connections for another reason: a server that is short of memory blocks connections that send, and confirmations of handled messages must still get through.
- **Limits (until D41).** RabbitMQ counts a message that a stop has returned as a failed attempt, so it comes back after 30 seconds or more. For Matcher this does not matter, because the check at startup finds the vacancy at once.

## D35. The time of the last reading is in the database
- **Decision.** Before every run Collector asks [CollectionLimiter.cs](../src/VacancyRadar.Infrastructure/Persistence/CollectionLimiter.cs) for permission. One SQL statement compares the time of the last reading with the interval and records the new one; if it is too early, Collector gets the time that is left and waits. The table [last_collection](../db/migrations/V7__create_last_collection.sql) has at most one row. This replaces the `PeriodicTimer` of D13.
- **Alternatives.** The time in memory (what we had: every restart read the sites again); the newest `vacancies.collected_at` (it changes only when something new was found); a file in a volume (one more place for data, and nothing for two Collectors); "SELECT, then UPDATE" (two Collectors could both see that the time is over); a time for each site (all sites are read in one run, so one is enough).
- **Why.** The limit is a rule of the sites, not of one process, so it must hold after a restart and for all processes together. It was broken in practice: Docker Desktop started the old container, and 48 seconds later an update started the new one. Only the clock of the database is used, so different clocks of the services do not matter.
- **Limits.** The time is recorded before the reading, so when a run fails, the next one still waits for the whole interval. While the database is down, the sites are not read at all; without it there is nowhere to save the vacancies anyway.

## D36. Telegram: a second channel with its own mark
- **Decision.** Every channel implements [INotificationSender.cs](../src/VacancyRadar.Core/Notifications/INotificationSender.cs), and [VacancyNotifier.cs](../src/VacancyRadar.Notifier/VacancyNotifier.cs) runs them one after another. `matches` has a mark for each: `notified_at` for email, [telegram_notified_at](../db/migrations/V8__add_telegram_mark_to_matches.sql) for Telegram. [TelegramSender.cs](../src/VacancyRadar.Infrastructure/Telegram/TelegramSender.cs) calls one method of the Bot API with `HttpClient`. The list comes as one message; a longer one is split between vacancies, and each part is marked as soon as it is accepted. The token and the chat id are settings; without them the channel is not registered.
- **Alternatives.** One mark for both channels (a failure of Telegram would repeat the email, or the vacancy would never reach Telegram); a table of deliveries (easier to extend, but more complex queries for only two channels); a message for each vacancy (many signals at once after a filter change); a Telegram library (one method does not need it); the chat id in the database (there is no way to enter it before a login exists).
- **Why.** The channels fail independently, so their state must be independent too. A score is final only when both channels are done: only up-to-date scores are sent, so without a new score a vacancy that still waits for Telegram would be lost after a filter change. While Telegram is off, an email closes both marks, so turning it on does not send old vacancies.
- **The token.** It is part of the request address, and `IHttpClientFactory` logs addresses by default, so logging is off for this client, and errors carry only the status and the answer of Telegram. A test looks for the token in all logs; without `RemoveAllLoggers` it fails.
- **Limits.** Like with email, a message may come twice if the answer of Telegram gets lost. When Telegram asks to slow down (429), the rest waits for the next run, at most 30 minutes.

## D37. Outbox in Collector
- **Decision.** [VacancyRepository.cs](../src/VacancyRadar.Infrastructure/Persistence/VacancyRepository.cs) saves new vacancies and a message for each one in the same transaction. [Outbox.cs](../src/VacancyRadar.Infrastructure/Messaging/Outbox.cs) sends the messages and deletes them after RabbitMQ has confirmed them. Collector does this right after a run, and [OutboxWorker.cs](../src/VacancyRadar.Collector/OutboxWorker.cs) every 10 seconds, for what is left after a failure.
- **Alternatives.** Only the check of Matcher (nothing was lost before either, but a vacancy could come 30 minutes later); a mark in `vacancies` (simpler, but the table of vacancies would know about messages, and it fits only one type); a library such as MassTransit (a new technology that hides the idea); a service of its own for sending (one more program for one table); keeping sent rows with a date (a history, but the table grows and needs cleaning; the log has the number of sent messages).
- **Why.** The database and RabbitMQ have no common transaction, so a program can always stop between the two. One transaction can hold the vacancy and the message, and sending can be repeated. The rows are read with `FOR UPDATE SKIP LOCKED`: two senders at once take different rows and do not wait for each other.
- **Repeated messages.** If the program stops after the confirmation and before the deletion, the message is sent again. No list of handled messages is needed: Matcher writes the same score, Notifier only looks for what has no mark. Tried live: 21 repeated messages, no second email.
- **Only Collector needs it.** Matcher confirms the message about a vacancy only after its own messages are sent, so after a failure the whole step is repeated. Messages after its regular check can be lost; the check of Notifier covers that.

## D38. Failed messages are moved back in the RabbitMQ panel
- **Decision.** A person looks at the dead-letter queues and moves the messages back in the management panel; the steps are in [README.md](../README.md#failed-messages). The button needs the plugin `rabbitmq_shovel_management`, which is part of the image and is turned on in [docker-compose.yml](../docker-compose.yml). The consumer logs the number of the attempt: a warning for the first nine, an error for the last one.
- **Alternatives.** A method in Api (easy to call from Swagger, but Api would need RabbitMQ and has no login yet); a command in the services (can be used in scripts, but it is more code for a rare case); moving messages back automatically (then the limit of attempts would mean nothing, and a message that can never be handled would go round forever).
- **Why.** Such messages are rare, and vacancies are not lost without them: Matcher and Notifier also check the database every 30 minutes. Sending again makes sense only after a person has fixed the cause.
- **Found on the way.** Every failure had the same line in the log, "RabbitMQ delivers it again later", also the last one, where it was not true. The number of failures comes in the header `x-delivery-count`, but a message moved back still has the old number at its first delivery; the consumer uses the header only for repeated deliveries.
- **Limits.** Nobody is told about a dead message, it is only in the log and in the panel.

## D39. Several messages at once through a Channel
- **Decision.** [RabbitMqConsumer.cs](../src/VacancyRadar.Infrastructure/Messaging/RabbitMqConsumer.cs) puts the messages into a bounded `Channel`, and a fixed number of workers handle them. The number is the setting `RabbitMq:Workers`: 4 in Matcher, 1 in Notifier, where a message is only a signal.
- **Alternatives.** `ConsumerDispatchConcurrency` of RabbitMQ.Client (one setting, enough for this task and the first choice in a project where concurrency is not the subject); `Parallel.ForEachAsync` (made for a list that ends, for an endless stream it needs a `Channel` anyway); `SemaphoreSlim` (the queue and the shutdown would be written by hand); `BlockingCollection` (a waiting worker holds a thread); TPL Dataflow (made for chains of several steps); reading the two sites in parallel (saves less than a second every 30 minutes); several copies of Matcher (makes sense with Kubernetes, and works already).
- **Why.** A message mostly waits for the database and for the confirmation of RabbitMQ, so workers do not compete for the processor. The size of the channel and the shutdown are under control: the workers finish what they have begun, the rest is not confirmed and returns to the queue. `ReadAllAsync` does not fit here, because it first hands out everything that was sent ahead.
- **Measured.** 2,000 made-up vacancies, one filter, all in Docker on one computer, two runs each, messages per second:

  | Workers | Run 1 | Run 2 |
  |---|---|---|
  | 1 | 102 | 104 |
  | 2 | 152 | 156 |
  | 4 | 257 | 269 |
  | 8 | 452 | 430 |

  Real vacancies come a few at a time, so one worker would be enough today; 4 is a small number with a clear gain.
- **Watch out.** RabbitMQ.Client uses the memory of a message again as soon as its event handler returns, so the body is copied before it goes to a worker. The order of messages is not kept, and nothing depends on it.

## D40. Rows are locked in one order
- **Decision.** Every statement that changes several rows of `vacancies` or `matches` takes them in the order of the key: new vacancies and scores are inserted with `ORDER BY`, and the marks of Notifier first lock their rows with `SELECT … ORDER BY … FOR UPDATE` ([NotificationRepository.cs](../src/VacancyRadar.Infrastructure/Persistence/NotificationRepository.cs)), because an `UPDATE` has no order of its own.
- **Found by a test.** Two collectors that save the same vacancies in a different order ended with `40P01: deadlock detected`: each waited for a row the other had just inserted. The same was possible between two services in normal work: Matcher scores vacancies again after a filter change while Notifier marks them as sent. There it would be costly: the email is already out, and without the mark it is sent again.
- **Alternatives.** Trying again after a deadlock (EF Core can do it, but it hides the cause, and every place must be safe to repeat); one common lock for the whole table (simple, but the services would wait for each other all the time); one row per statement (no deadlock, but hundreds of round trips).
- **How it is tested.** The first version of the test for the two services let them race and passed also with the old code, so it proved nothing. Now a third connection holds a row in the middle, the test waits until `pg_stat_activity` shows both services stopped by a lock, and then releases it. With the old code this fails every time.

## D41. A stop is not a failed attempt
- **Decision.** When a service stops, [RabbitMqConsumer.cs](../src/VacancyRadar.Infrastructure/Messaging/RabbitMqConsumer.cs) finishes the messages its workers have begun, tells RabbitMQ to send no more, and gives the others back with one `BasicNack`. Only then it closes the channel.
- **Found by a test.** Before, closing the channel returned these messages. RabbitMQ counts that as a failure and holds the messages back for 30 seconds or more, like after an error. In the test 40 of 400 messages were held back after one stop. The attempts also add up: after 10 stops a good message would go to the dead-letter queue.
- **Alternatives.** Leaving it as it was (nothing is lost, and the check of Matcher at startup hides the delay, but a dead-letter queue must contain only messages that really failed); sending fewer messages ahead (fewer are affected, but every worker waits for the network more often); a higher limit of attempts (a message that really fails would stay in the queue for longer).
- **Why.** RabbitMQ counts `BasicReject` as a failure and `BasicNack` not (D31), so the consumer can say which of the two happened. The order matters: without the cancellation first, RabbitMQ would send the returned messages to the same consumer again.
- **Limits.** This works only for a normal stop. If the process is killed or the connection breaks, the attempt is still counted. Giving back may take at most 3 seconds, because Docker waits 10; after that the messages return as before.

## D42. Keycloak with its settings in the repository
- **Decision.** Keycloak keeps the users and shows the login page. It runs in [docker-compose.yml](../docker-compose.yml) in its production mode, with its tables in the schema `keycloak` of our database. The realm (a separate set of users and settings) is in [vacancyradar-realm.json](../keycloak/vacancyradar-realm.json) and is read at the first start. Passwords come from `.env`: Keycloak puts variables into the file itself.
- **Alternatives.** For the server: ASP.NET Core Identity (part of .NET, enough for one Api, but not an OIDC server on its own), OpenIddict (a free .NET library, the login page and the users would be our own code), Duende IdentityServer (mature, but paid for companies), Auth0 or Microsoft Entra ID (nothing to run, but it needs an account and the internet), Authentik or Zitadel (similar to Keycloak, rarer in job postings). For the data: a PostgreSQL of its own (full separation, but one more container and password), the built-in database (nothing to set up, but not meant for real work). For the settings: by hand in the admin console (cannot be repeated on another computer), Terraform (also applies later changes, but one more technology). For the users: open registration (needs confirmed emails first).
- **Login rules.** The authorization code flow with PKCE: a program in the browser cannot keep a secret, so it proves with a one-time value that it began this login itself. The code goes only to one exact address, and a password cannot be exchanged for a token directly, so only the login page ever sees it. The token names the Api as its audience, so a token for another program will not fit.
- **User `owner`.** This user has the email from `TENANT_EMAIL`, so after the login the filter and the vacancies collected so far can be found by the email.
- **Limits.** Later changes of the file do not reach an existing realm: change the setting in the admin console too, or delete the realm there and run `docker compose restart keycloak`, which also deletes its users. There is no HTTPS while the port is open only to this computer. Keycloak uses the same database user as the services, so it could read their tables. After a restart of PostgreSQL it still holds dead connections: for about 10 seconds logins fail, and the page says that the password is wrong. It needs 500–650 MB of memory, more than all other containers together.

## D43. The Api checks tokens itself, the login can be off
- **Decision.** With `Tenant:Mode` set to `Multi` every endpoint except `/health` needs a token. Keycloak gives out the tokens, the Api only checks them with the public keys of Keycloak: signature, issuer, audience and time ([LoginServiceCollectionExtensions.cs](../src/VacancyRadar.Api/Login/LoginServiceCollectionExtensions.cs)). The user is found by the email in the token, and only if Keycloak has confirmed it. In the mode `Single`, the default, there is no login and everything belongs to the email from the settings.
- **Alternatives.** For the check: asking Keycloak about every token (a cancelled token stops working at once, but every request depends on Keycloak), a session in a cookie (the token never reaches the browser, but it needs the server side of a website, which does not exist). For the user: the fixed id from the token, `sub` (the email may change, usual in large systems, but it needs a migration, and a new realm gives new ids). For the modes: always a login (one mode less to test, but the first steps with `curl` would need a token).
- **Why.** A check by signature needs no network, so known tokens work also while Keycloak is off. The email is already the user of this system: the filter belongs to it and the vacancies are sent to it, so the owner finds everything after the login. Endpoints do not know the mode: only `ICurrentTenant` and one access rule differ.
- **Closed by default.** An endpoint needs no line of code to be protected, and a test asks every address of the running Api without a token. Without the login the rule lets everyone in. The first version opened the endpoints with a setting of FastEndpoints; it is kept for the whole process, and in the tests one Api opened the endpoints of another.
- **Limits.** A cancelled token works until it ends, 5 minutes plus 30 seconds for different clocks. A user with a new email starts with empty data. If the Api starts while Keycloak is off, it refuses every token until Keycloak is back, and the log says why. Swagger UI does not renew the token: after 5 minutes press "Authorize" again.

## D44. The Telegram chat belongs to one user
- **Decision.** The setting `Telegram:UserEmail` says whose chat is in the settings. Only this user gets messages in Telegram, the others get emails. A channel says itself whether it can reach a user (`CanReach` in [INotificationSender.cs](../src/VacancyRadar.Core/Notifications/INotificationSender.cs)). Without the setting Notifier does not start with Telegram on.
- **Alternatives.** Every user connects a chat with a one-time code sent to the bot (the right way for a real service, but it needs a new table, reading the messages of the bot and protection of the codes, for one real user); the user enters the number of the chat (simple, but a wrong number sends the vacancies to a stranger); no Telegram in the mode with several users (the owner would lose it by turning the login on).
- **Why.** With several users one common chat would show the vacancies of one person to another. One setting closes this now, and with chats in the database only `CanReach` and the number of the chat would change.
- **The marks.** An email to a user without Telegram closes both marks, but only of this user: the vacancies of the owner may still wait for Telegram at that moment.
- **Limits.** Only one user has Telegram.

## D45. Separate data is checked by a test of all addresses
- **Decision.** Every query names the user itself (`WHERE tenant_id = ...`), and [SeparateDataTests.cs](../tests/VacancyRadar.Tests/Api/SeparateDataTests.cs) checks that none forgets it. It reads the answers of all addresses for one user, lets another one save a filter and an application, and reads them again: nothing may change. The addresses come from the running Api, so a new endpoint is checked without changing the test. A new address that writes makes the test fail until it is added, because a test cannot guess what to send.
- **Alternatives.** A global query filter of EF Core (adds the condition to every LINQ query by itself, but not to our `INSERT` statements in SQL, and Matcher and Notifier, which work for all users, would have to turn it off); Row-Level Security in PostgreSQL (the strongest, the database itself refuses the rows of others, but it needs separate database roles and passes the user to every connection).
- **Why.** Only four endpoints read or change the data of a user, so the condition is easy to see. The likely mistake is a new endpoint without it, and exactly this is what the test finds.
- **Limits.** A mistake is found by a test, not stopped by the program. With more tables or more developers Row-Level Security would be the next step.

## D46. A limit of requests for every user
- **Decision.** The limiter built into ASP.NET Core gives every user a bucket of tokens ([RateLimitServiceCollectionExtensions.cs](../src/VacancyRadar.Api/RateLimiting/RateLimitServiceCollectionExtensions.cs)): 100 requests at once, then 10 per second, both in the settings (`RateLimit`). More is refused at once with 429 and `Retry-After`. `/health` has no limit, otherwise a busy Api would look broken.
- **Alternatives.** A common counter in Redis (one limit for all copies of the Api, but one more server for a single copy); a limit in front of the Api, in nginx or a Kubernetes Ingress (the request does not reach the program, but usually only the address is known there, not the user); a fixed number per minute (simpler, but around the change of the minute twice as many pass); a queue instead of a refusal (takes memory exactly when there are too many requests).
- **Whose limit.** By user, not by address: a whole office may share one address. Only a token with a confirmed email counts as a user, otherwise somebody could register the address of another person and use up their limit. All others are counted by address, so trying tokens is limited too. That is why the limiter stands after the check of the token and before the access rules.
- **Limits.** The counters are in memory: a restart clears them, and two copies of the Api would allow twice as much. Behind a proxy all requests without a token have the address of the proxy, in Docker already the address of its network, so strangers share one limit; users do not notice it. It does not protect from an attack from many addresses. The OpenAPI description does not mention 429.

## D47. A million fictional vacancies in a database of their own
- **Decision.** [docker-compose.load.yml](../docker-compose.load.yml) starts a second PostgreSQL with the image and the migrations of the working one. [VacancyGenerator.cs](../tools/VacancyRadar.LoadData/VacancyGenerator.cs) makes the vacancies, always the same ones, and [VacancyLoader.cs](../tools/VacancyRadar.LoadData/VacancyLoader.cs) writes them with `COPY` in the binary format.
- **Alternatives.** The working database (Matcher would score a million vacancies and Notifier would send them); `generate_series` in SQL (a few lines, but nearly equal texts, so an index for the search would look better or worse than it is); copies of real vacancies (they belong to other people, and there are only some dozens); a library for fake data such as Bogus (one more package, and it has no vacancies in Ukrainian).
- **Why the shape matters.** The languages, lengths and empty fields follow the real vacancies. Words have very different frequency: `.NET` is in 93 texts of a hundred, `Prolog` in 6, the name of a company in one of several thousand. A search for a common word has thousands of results to sort, for a rare one only a few, and both must be measured.
- **COPY against INSERT.** 100 thousand vacancies: 8 seconds with `COPY`, 66 with a prepared `INSERT` for each row in one transaction. `INSERT` waits for an answer after every row, `COPY` sends one stream. The million takes 84.5 seconds. `COPY` has no `ON CONFLICT`, so it does not fit Collector, which must skip known vacancies.
- **Protection.** The program fills only an empty database, so a wrong address cannot damage the working one.
- **Limits.** The texts are put together from about a hundred sentences, so there are fewer different words than in real ones, and an index for the search will be smaller.

## D48. k6 with a fixed number of requests per second
- **Decision.** [vacancies.js](../load/vacancies.js) sends a given number of requests per second, whatever the answers are. k6, the Api and PostgreSQL run in [docker-compose.load.yml](../docker-compose.load.yml), each with fixed limits of processors and memory. The results are in [performance.md](performance.md).
- **Alternatives.** A fixed number of users who wait for an answer (when the server is slow, they send less, so the server chooses its load itself and the numbers look better than they are); k6 installed on the computer (one more program with a version of its own); NBomber, a load tester for .NET (tests in C#, but k6 is named in many job postings); BenchmarkDotNet (measures code, not a running service).
- **A simple search first.** `search` was added with `ILIKE` only to have a "before" for the same address. Without it there would be nothing to compare the index with. Deep pages are compared in SQL, not in the Api: a page number would become part of the Api and would have to be removed again.
- **Why the limits.** Without them k6 would take processors from the Api, and the numbers would depend on what else the computer does. The limit of requests for each user is raised there, otherwise it would be measured instead of the Api.
- **Limits.** Everything runs on one computer, so there is no network between the user and the Api. The numbers are good for a comparison, not as a promise for a server.

## D49. One index for the list and pages without numbers
- **Decision.** The index `(published_at, id)` keeps the vacancies in the order of the list. An answer of `GET /vacancies` has `next`, the id of its last vacancy, and `after` with this value gives the vacancies that follow it (keyset pagination).
- **Alternatives.** Page numbers with `OFFSET` (familiar, any page can be opened at once, but all the pages before are read, and a new vacancy moves the list, so one is shown twice); a cursor with the date and the id in one unreadable text (saves reading the last vacancy by its key, but needs code to make and check it).
- **Why the id too.** Several vacancies may have the same date. With the date alone some of them would be lost between two pages.
- **How `next` is known.** The Api reads one vacancy more than asked. Counting all of them would read the whole table again.
- **No index for each site.** It was planned, tried and not added: PostgreSQL did not use it. The numbers are in [performance.md](performance.md).
- **Limits.** There is no way to jump to page 500 and no total number of pages. If one site has very few of the newest vacancies, its list reads more rows of the common index; then the second index is worth another try.

## D50. Full-text search in two steps
- **Decision.** PostgreSQL keeps the words of every vacancy in the generated column `search_vector` with a GIN index ([V12](../db/migrations/V12__add_full_text_search.sql)). [ListVacanciesEndpoint.cs](../src/VacancyRadar.Api/Features/Vacancies/ListVacancies/ListVacanciesEndpoint.cs) is written in SQL with Dapper. It searches the 2000 newest vacancies first and uses the index of words only if they do not fill the page.
- **Alternatives for the search.** `pg_trgm` (finds parts of words as before, but `Java` is found in `JavaScript`, and its index is usually larger); Elasticsearch (word forms and ranking, but one more server and a copy of the data that must be kept up to date).
- **Alternatives for the column.** An index on the expression without a column (saves 2 GB, but common words are checked row by row, and every text would be split into words again each time); a column filled by Collector (the logic is in C#, but it can be forgotten in another place that saves vacancies).
- **Why the text is prepared.** The parser of PostgreSQL makes the same word of `C#`, `C++` and `C`, and takes `Docker/Kubernetes` for one word, a path. The function `search_words` turns `C#` into `csharp`, `C++` into `cplusplus`, `.NET` into `dotnet` and all other signs into spaces. The search goes through the same function, so both sides always agree.
- **Why two steps.** With one simple query a rare word took 1 second and a missing one more than 15, although the index was there: PostgreSQL does not know how rare a rare word is. The numbers are in [performance.md](performance.md). The two steps do not depend on its estimates.
- **Why Dapper.** The query needs `MATERIALIZED` and a setting of the planner, and here SQL is easier to read and to try in psql than LINQ. Only fixed parts of SQL are put together; everything the user sends is a parameter.
- **Limits.** Word forms are not found (`досвід` does not find `досвіду`), and neither are parts of words, unlike with `ILIKE`. `company.net` counts as `.NET`. Signs inside a word separate it: `Node.js` is found where both `node` and `js` occur, not only side by side. After a change of `search_words` the column must be made again by a new migration. A word that is common in old vacancies and rare in the newest 2000 takes longer, because all of them are sorted.

## D51. Kubernetes with Kustomize, migrations before every start
- **Decision.** Plain manifests in [deploy/k8s/base](../deploy/k8s/base), the differences of a place in an overlay such as [local](../deploy/k8s/local). Flyway runs as an init container of a program that uses the database. PostgreSQL is a StatefulSet with a volume. The Api has a liveness probe without the database and a readiness probe with it (this completes D17).
- **Alternatives for the manifests.** Helm (templates with variables, a history of versions; useful for a system that others install with their own settings, for one own system it is one more language above YAML); copies of the files for each place (they drift apart).
- **Alternatives for the migrations.** A Job, as in Docker Compose (runs once for all, but Kubernetes has no `depends_on`: the programs would have to wait for it by themselves, and a finished Job cannot be changed, so it must be deleted before every update); migrations by the Api itself at the start (it would need the rights and the code for that, D06). An init container starts Java once for every pod, some seconds each time.
- **How a new migration gets there.** Kustomize makes a ConfigMap from the files, with a hash in its name. A new file gives a new name, so the pods are replaced, and each runs Flyway first. Kustomize needs a list of the files; a test compares it with the folder.
- **Alternatives for the database.** A managed database in the cloud (backups and updates are done by others, but it costs money every month); an operator such as CloudNativePG (copies and backups in the cluster, too much for one small database).
- **What was tried.** Database off for 45 seconds: the Api answered 503, was not restarted and went on by itself. A broken migration: the old copy kept working. An update under load lost 2 of 400 requests, because the old copy stopped while requests were still being sent to it; with a pause of 5 seconds before the stop none of 1000 was lost.
- **Limits.** One machine and one PostgreSQL: while it restarts, there are no answers. The password in the secret is read by PostgreSQL only when the volume is empty; later it must be changed in the database too.

## D52. The services in Kubernetes: one common part, different updates
- **Decision.** What Api, Collector, Matcher and Notifier share is in [common.yaml](../deploy/k8s/base/common.yaml): the connection string, the user, the read-only file system, the limits. The init container with Flyway is in [migrate.yaml](../deploy/k8s/base/migrate.yaml), because Keycloak needs it too. Kustomize adds them to each of them. Notifier is updated with `Recreate`, the others with a rolling update. RabbitMQ is a StatefulSet with its own user. On the own computer Collector has no copies.
- **Alternatives for the common part.** Everything written out in each file (each can be read alone, but about 90 lines are repeated four times and would drift apart); only the Api runs the migrations (Matcher could start on an old schema and fail until they are done).
- **Why different updates.** An update should not stop the Api, so its new copy starts first. Two Notifiers at once could send the same email, so there the old one stops first; meanwhile the messages wait in the queue.
- **Why Collector is off.** The time of the last reading is in the database, and the cluster has its own. Together with Docker Compose the sites would be read more often than every 30 minutes (TZ §5).
- **Why no probes for the three services without HTTP.** Nobody sends them requests, and a stopped process is started again anyway. A process that hangs would not be noticed; the check of the database every 30 minutes does not help there either. A probe would need an HTTP server or a file with a time in each service: not before it happens.
- **What was tried.** A made-up vacancy went from the outbox through all services to an email. RabbitMQ was deleted while a message was waiting: it was back after 6 seconds with the message, the services connected again without a restart, and one email came. During an update of Notifier the new pod was created only after the old one had finished.
- **Limits.** The password of RabbitMQ is read only when the volume is empty; later it is changed with `rabbitmqctl` as well.

## D53. Login in Kubernetes: Keycloak under its own name, Swagger UI for trying it
- **Decision.** In the cluster the Api always asks for a login. Keycloak has a host name of its own, `keycloak.localhost` on the own computer; Traefik tells the two apart by the name. The two addresses are in one ConfigMap of the overlay, and the Api, Keycloak and the realm take them from there. The setting `Swagger:Enabled` shows Swagger UI there; without it the UI exists only in Development, as before.
- **Alternatives for the address.** A port of its own, as in Docker Compose (a server would need one more open port and certificate); a path such as `/auth` next to the Api (one name less, but the pages of Keycloak would share the cookies and the origin with the Api).
- **Alternatives for the login.** Without a login on the own computer (easier to look at, but then something else is tried than what runs on the server).
- **Why Swagger UI.** The project has no web page of its own, so this is how somebody can try the running system. The code is public, so the description tells nothing new, and every request needs a token.
- **One address for everybody.** The address of Keycloak is written in every token as the issuer, so it must be the one from the browser. The Api cannot reach that address from inside, so it reads the public keys at `http://keycloak:8080`, while the issuer stays the same (D43).
- **Exception.** Keycloak has no read-only file system: at every start it adapts its program files to the settings. An image of our own with this step done would avoid it and start faster, but it must be built for every version.
- **What was tried.** The same steps as in a browser gave a token; the owner got their filter, the other user did not see it, a return to another address was refused. With Keycloak off a known token still worked. After a restart of PostgreSQL Keycloak answered again within a few seconds, without a restart.
- **Limits.** While Keycloak is updated, about half a minute, nobody can log in. It needs about 500 MB of memory, more than all services of this project together. The Api does not know yet that it is behind a proxy: requests without a token are counted together, as if they came from one address, and with HTTPS the description would name the wrong address. Both are to be solved on the server.

## D54. Old vacancies are deleted after a year
- **Decision.** Collector deletes vacancies published more than 365 days ago, at startup and then once a day ([CleanupWorker.cs](../src/VacancyRadar.Collector/CleanupWorker.cs), [VacancyCleaner.cs](../src/VacancyRadar.Infrastructure/Persistence/VacancyCleaner.cs)). The number is a setting, `Collector:KeepVacanciesDays`; 0 keeps everything, less than 30 is refused. Vacancies with an application stay.
- **Alternatives.** A CronJob in Kubernetes (Docker Compose would need another way); a table divided by months, where a whole month is dropped at once (for many millions of rows, not for a few thousand a year); a shorter time, three months.
- **Why.** Not for the space: a vacancy takes about 12 KB, so a year is about 20 MB. An old vacancy is most likely closed and only gets in the way of a search, and with more sites the table must not grow forever. A year keeps enough history to compare salaries.
- **How.** Parts of 1000, each a transaction of its own, so locks are short. A vacancy that somebody is using at that moment is left for the next day (`SKIP LOCKED`). Collector does not save vacancies older than the limit: otherwise a deleted one that the site still shows would come back with the next reading.
- **Limits.** What is deleted cannot be brought back. If a site publishes a deleted vacancy again, it counts as new and may be sent again: it is open again. The scores have no index that starts with the vacancy, so with many users deleting would become slow.
