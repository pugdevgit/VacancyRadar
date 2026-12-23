# Middle .NET Developer Requirements and Coverage

Typical requirements for a Middle .NET Developer role and how this project proves each one.

Source: a real Middle .NET Developer job posting, December 2026. The list is a paraphrase, not the original text.

Statuses: ⬜ not started · 🟨 in progress · ✅ done

**Done: 8 of 22** (required 6 of 17, nice to have 2 of 5)

## Responsibilities and requirements

| ID | Requirement | How we prove it | Stage | Status | Evidence |
|---|---|---|---|---|---|
| R01 | C# and .NET | all services build and are covered by tests | 0–6 | 🟨 | [VacancyRadar.slnx](VacancyRadar.slnx) builds with 0 warnings; xUnit runs in [Tests](tests/VacancyRadar.Tests/Logging/LoggingConfigurationTests.cs); sources covered by [Djinni](tests/VacancyRadar.Tests/Sources/Djinni/DjinniFeedParserTests.cs) and [DOU](tests/VacancyRadar.Tests/Sources/Dou/DouFeedParserTests.cs) parser tests and shared [HTTP tests](tests/VacancyRadar.Tests/Sources/VacancySourcesTests.cs); collector covered by [VacancyCollectorTests.cs](tests/VacancyRadar.Tests/Collector/VacancyCollectorTests.cs); Api covered by [endpoint tests](tests/VacancyRadar.Tests/Api); scoring rules covered by [scoring tests](tests/VacancyRadar.Tests/Scoring) |
| R02 | REST API | endpoints with tests, OpenAPI via `FastEndpoints.OpenApi` | 1 | ✅ | `GET /vacancies`, `GET /vacancies/{id}`, `GET /health` in [Features](src/VacancyRadar.Api/Features), errors as Problem Details; tested through `WebApplicationFactory` in [ListVacanciesTests.cs](tests/VacancyRadar.Tests/Api/ListVacanciesTests.cs), [GetVacancyTests.cs](tests/VacancyRadar.Tests/Api/GetVacancyTests.cs), [HealthTests.cs](tests/VacancyRadar.Tests/Api/HealthTests.cs), [ErrorHandlingTests.cs](tests/VacancyRadar.Tests/Api/ErrorHandlingTests.cs); OpenAPI description and Swagger UI in Development: [ApiDescription.cs](src/VacancyRadar.Api/OpenApi/ApiDescription.cs), [OpenApiTests.cs](tests/VacancyRadar.Tests/Api/OpenApiTests.cs) |
| R03 | EF Core or Dapper | EF Core for writes, Dapper for search | 1, 5 | 🟨 | writes through EF Core in [VacancyRepository.cs](src/VacancyRadar.Infrastructure/Persistence/VacancyRepository.cs) (one parameterized `INSERT … ON CONFLICT DO NOTHING` per batch); reads with `AsNoTracking` projections in the Api slices over the [explicit mapping](src/VacancyRadar.Infrastructure/Persistence/VacancyEntityConfiguration.cs); Dapper for search pending (stage 5) |
| R04 | PostgreSQL and SQL | migrations, queries, integration tests | 1 | ✅ | [V1__create_vacancies.sql](db/migrations/V1__create_vacancies.sql); batch insert with `unnest` and `ON CONFLICT` in [VacancyRepository.cs](src/VacancyRadar.Infrastructure/Persistence/VacancyRepository.cs); Api tests run on PostgreSQL in Testcontainers with the same Flyway image and migrations ([PostgresFixture.cs](tests/VacancyRadar.Tests/Support/Database/PostgresFixture.cs)); repeated, mixed and duplicate batches covered by [VacancyRepositoryTests.cs](tests/VacancyRadar.Tests/Persistence/VacancyRepositoryTests.cs) |
| R05 | RabbitMQ | queues, outbox, retries, dead-letter | 3 | 🟨 | `rabbitmq` service in [docker-compose.yml](docker-compose.yml): health check, ports only on localhost, messages survive a new container; confirmed publishing, a consumer, retries with a delay and dead-letter queues in [Messaging](src/VacancyRadar.Infrastructure/Messaging), [tested](tests/VacancyRadar.Tests/Messaging) on a real server; used by Collector, [Matcher](src/VacancyRadar.Matcher) and [Notifier](src/VacancyRadar.Notifier); an outbox in Collector ([Outbox.cs](src/VacancyRadar.Infrastructure/Messaging/Outbox.cs), [tested](tests/VacancyRadar.Tests/Persistence/OutboxTests.cs) with a failure and a stop at every step); failed messages are looked at and sent again in the panel, [described](README.md#failed-messages) and tried on running services |
| R06 | Microservices | Collector, Matcher, Notifier, Api run separately | 3 | ✅ | Api, Collector, [Matcher](src/VacancyRadar.Matcher) and [Notifier](src/VacancyRadar.Notifier) run separately ([docker-compose.yml](docker-compose.yml)) and [do not depend on each other](tests/VacancyRadar.Tests/Architecture/DependencyTests.cs); they talk through RabbitMQ, tested [from a collected vacancy to a score](tests/VacancyRadar.Tests/Matcher/MatcherServiceTests.cs) and [from a score to an email](tests/VacancyRadar.Tests/Notifier/NotifierServiceTests.cs), also when the receiver was off |
| R07 | Multithreading | `Channels`, `CancellationToken`, concurrent write test on a single vacancy | 3 | 🟨 | `CancellationToken` through sources, repository and [CollectorWorker.cs](src/VacancyRadar.Collector/CollectorWorker.cs) (runs never overlap); of many collectors that start at once only one may read the sites, [tested](tests/VacancyRadar.Tests/Persistence/CollectionLimiterTests.cs) with 20 parallel requests; Matcher handles 4 messages at once through a bounded `Channel` in [RabbitMqConsumer.cs](src/VacancyRadar.Infrastructure/Messaging/RabbitMqConsumer.cs), [measured](docs/decisions.md#d39-several-messages-at-once-through-a-channel); concurrent write test pending (stage 3) |
| R08 | High-load backend | one million records and k6 tests | 5 | ⬜ | |
| R09 | Performance and code optimization | before/after report | 5 | ⬜ | |
| R10 | Security | secrets, HTML sanitization, OIDC, data isolation, rate limiting | 0–4 | 🟨 | secrets only in `.env` (ignored), [.env.example](.env.example) committed, PostgreSQL bound to localhost in [docker-compose.yml](docker-compose.yml); Dependabot ([dependabot.yml](.github/dependabot.yml)), secret scanning with push protection and the `Protect main` ruleset on GitHub; HTML to plain text in [HtmlToText.cs](src/VacancyRadar.Infrastructure/Html/HtmlToText.cs), XML with DTD prohibited in [SafeXml.cs](src/VacancyRadar.Infrastructure/Rss/SafeXml.cs) (tests: [HtmlToTextTests.cs](tests/VacancyRadar.Tests/Html/HtmlToTextTests.cs), XXE cases in [DjinniFeedParserTests.cs](tests/VacancyRadar.Tests/Sources/Djinni/DjinniFeedParserTests.cs)); OIDC, data isolation and rate limiting pending |
| R11 | Docker | Dockerfile and one-command startup | 0, 2 | ✅ | Dockerfiles of [Api](src/VacancyRadar.Api/Dockerfile), [Collector](src/VacancyRadar.Collector/Dockerfile), [Matcher](src/VacancyRadar.Matcher/Dockerfile) and [Notifier](src/VacancyRadar.Notifier/Dockerfile); `docker compose up -d` starts everything ([docker-compose.yml](docker-compose.yml)); CI builds the images ([ci.yml](.github/workflows/ci.yml)) |
| R12 | Kubernetes | manifests that work in k3d and k3s | 6 | ⬜ | |
| R13 | Cloud environment | a deployed instance on a server | 6 | ⬜ | |
| R14 | KISS | "Intentional simplifications" section in the README | 2–6 | 🟨 | ["Intentional simplifications"](README.md#intentional-simplifications) with reasons; extended at every stage |
| R15 | Clean Architecture | `Core` without external dependencies, architecture test (NetArchTest) | 0–2 | ✅ | [VacancyRadar.Core.csproj](src/VacancyRadar.Core/VacancyRadar.Core.csproj) has no references; [DependencyTests.cs](tests/VacancyRadar.Tests/Architecture/DependencyTests.cs) |
| R16 | Feature slicing | `Api/Features`, each feature entirely in its own folder | 1–2 | ✅ | [ListVacancies](src/VacancyRadar.Api/Features/Vacancies/ListVacancies), [GetVacancy](src/VacancyRadar.Api/Features/Vacancies/GetVacancy) and [Health](src/VacancyRadar.Api/Features/Health): request, validator, response and query in one folder; [filter](src/VacancyRadar.Api/Features/Filters) and [application](src/VacancyRadar.Api/Features/Applications) slices write through ports in Core; tested in [FilterTests.cs](tests/VacancyRadar.Tests/Api/FilterTests.cs) and [ApplicationTests.cs](tests/VacancyRadar.Tests/Api/ApplicationTests.cs) |
| R17 | Multi / single tenant | two modes and an isolation test | 2, 4 | 🟨 | filters, scores and applications belong to a user through `tenant_id` ([V2](db/migrations/V2__create_tenants_and_filters.sql), [V3](db/migrations/V3__create_matches.sql), [V4](db/migrations/V4__create_applications.sql)), rules covered by [UserTablesTests.cs](tests/VacancyRadar.Tests/Persistence/UserTablesTests.cs); endpoints get the user only through [ICurrentTenant](src/VacancyRadar.Api/Tenants/ICurrentTenant.cs); two modes and the isolation test pending (stage 4) |

## Nice to have

| ID | Requirement | How we prove it | Stage | Status | Evidence |
|---|---|---|---|---|---|
| N01 | FastEndpoints | the Api is built on it | 1 | ✅ | [ListVacanciesEndpoint.cs](src/VacancyRadar.Api/Features/Vacancies/ListVacancies/ListVacanciesEndpoint.cs), [GetVacancyEndpoint.cs](src/VacancyRadar.Api/Features/Vacancies/GetVacancy/GetVacancyEndpoint.cs), validation with the built-in FluentValidation; [Program.cs](src/VacancyRadar.Api/Program.cs) |
| N02 | OIDC login | login via Keycloak | 4 | ⬜ | |
| N03 | Liquibase / Flyway | Flyway migrations | 1 | ✅ | [db/migrations](db/migrations), `flyway` service in [docker-compose.yml](docker-compose.yml) |
| N04 | CI/CD | build, tests, images, server update | 0, 6 | 🟨 | [ci.yml](.github/workflows/ci.yml) builds, tests and builds Docker images on push and pull requests; publishing images and server update pending (stage 6) |
| N05 | Portfolio of completed work | public repository with a README | 2, 6 | 🟨 | [README.md](README.md): purpose, diagram, how to run; final version and build badge pending (stage 6) |

## Not verified by the project

C#/.NET experience of 3+ years (the posting header says "2.5+"), residence in Ukraine, English A1, Ukrainian language.

## How to mark

✅ is set only if the requirement actually works and the "Evidence" column contains a path to a file, a test or a CI run. After changing a status, update the counter at the top.
