| `outbox` | id, type, payload (`jsonb`), created_at; messages that RabbitMQ has not confirmed yet, normally empty | 3 |
| `last_collection` | started_at; at most one row: when the sites were last read | 3 |
# VacancyRadar — Technical Specification

Working title; it can be changed.

Related files: [PLAN.md](PLAN.md) — stages and progress, [REQUIREMENTS.md](REQUIREMENTS.md) — Middle .NET Developer requirements and their status.

## 1. Goal

A pet project that demonstrates typical Middle .NET Developer skills (see [REQUIREMENTS.md](REQUIREMENTS.md)) and is also a useful tool:
it collects vacancies on its own, selects suitable ones and sends them by email, from stage 3 also to Telegram.

## 2. What the system does

1. Every 30–60 minutes it reads vacancy RSS feeds (the interval is configurable).
2. It stores new vacancies in PostgreSQL without duplicates.
3. It scores each vacancy against the user's filters.
4. It sends one email with the list of new matching vacancies. If there are none, no email is sent. From stage 3 the same list can also come as a Telegram message.
5. A REST API lets the user search vacancies, change filters and track applications.

## 3. Environment

- Windows, JetBrains Rider, Docker Desktop (WSL2).
- .NET 10 (LTS), C#.
- PostgreSQL, RabbitMQ (from stage 3) and Keycloak (from stage 4) — in Docker.
- Emails during development and in tests go to Mailpit, an SMTP server in Docker that delivers nothing and shows every message at `http://localhost:8025`.
- During development, the services run from Rider; infrastructure runs in Docker. The container of the same service must be stopped then, otherwise two Notifiers may send the same email, and it is unclear which of two Collectors or Matchers gets the work.
- For demos and permanent operation, everything starts with `docker compose up -d`: PostgreSQL, migrations, RabbitMQ, Mailpit, Keycloak, Api, Collector, Matcher and Notifier. Emails go to Mailpit until a real mail server is set in `.env`.
- Each service has its own Dockerfile with two stages: the SDK image builds, a small runtime image without a shell runs the program as a non-root user.
- Package and image versions are pinned (`Directory.Packages.props`, image tags).

## 4. Architecture

### Stages 1–2
```
RSS ──► Collector ──► PostgreSQL ◄── Api ◄── user
            └──► email
```

### From stage 3
```
RSS ──► Collector ──► PostgreSQL
            │ vacancy.collected (RabbitMQ)
            ▼
        Matcher ──► scores in DB
            │ vacancy.matched (RabbitMQ)
            ▼
        Notifier ──► email, Telegram
```

| Service | Responsibility |
|---|---|
| Collector | reads feeds, parses them, drops duplicates, saves, deletes old vacancies |
| Matcher | scores a vacancy against filters |
| Notifier | builds and sends the email and the Telegram message |
| Api | search, filters, applications |

### Messages (from stage 3)
- RabbitMQ runs in Docker with the management panel at `http://localhost:15672`. Messages are kept on disk and survive a restart. The default user `guest` is used while the ports are open only on `localhost`; a server (stage 6) needs its own user and password.
- Services use the official `RabbitMQ.Client`, without a framework on top of it: confirmations, retries and the dead-letter queue are visible in the code. The library is used only in Infrastructure; `Core` has only the messages and the ports for sending and handling them.
- A message holds only ids, one message per vacancy: the data is read from the database, so it is always current, and one bad vacancy does not hold up the others.
- The database stays the source of truth. Matcher sends messages after the scores are saved; if it stops in between, the message that caused the scoring comes again.
- Collector has no such message, so it uses an outbox: the message is saved to the table `outbox` in the same transaction as the vacancy. Collector sends the outbox right after a run and checks it every 10 seconds. A row is deleted only after RabbitMQ has confirmed the message, so a message may be sent twice but is not lost.
- Every consumer must be ready for a repeated message. Matcher writes the same score again, Notifier finds nothing unsent; no list of handled messages is needed.
- Matcher scores the vacancy named in a message for every filter, also when it already has a score: a repeated message may mean that the first attempt stopped before Notifier was told. Matcher also looks for vacancies without an up-to-date score at startup and every 30 minutes: this covers a changed filter and a lost message.
- For Notifier a message is only a signal: it waits 30 seconds after the first one, then sends everything unsent from the database in one email. It also checks the database at startup and every 30 minutes: this covers a lost message and a mail server that was down. Only one Notifier may run at a time.
- Each consumer has its own durable quorum queue. A failed message is retried by RabbitMQ itself with a growing delay (30 seconds, then a minute and so on, about 20 minutes in total); after 10 failures it goes to a dead-letter queue and waits there for a person. Only this last failure is logged as an error, the ones before it as warnings. After the cause is fixed, the messages are moved back in the management panel of RabbitMQ.
- A message counts as sent only after RabbitMQ has confirmed it. Sender and receiver both create the queues, so the order in which services start does not matter.
- Reading and sending use separate connections. A stopping service finishes the messages its workers have begun and starts no other: it gives the rest back to the queue, where they can be taken at once. A stop does not count as a failed attempt.
- All services share one database (an intentional simplification).

### Login (from stage 4)
- Keycloak runs in Docker at `http://localhost:8180`. It keeps users and passwords and shows the login page; VacancyRadar never sees a password, only a signed token.
- It uses the same PostgreSQL, in the schema `keycloak`. A Flyway migration creates the schema; the tables in it belong to Keycloak, which creates and updates them itself.
- The settings are in the repository, in `keycloak/vacancyradar-realm.json`, and are read at the first start. Later changes of the file do not reach an existing realm. The address of the Api, where the login may return to, comes from the variable `API_URL`.
- Programs in the browser log in with the authorization code flow and PKCE. The token is meant for the Api (`aud` is `vacancyradar-api`) and holds the email of the user. Passwords are not exchanged for tokens directly.
- The Api checks a token itself with the public keys of Keycloak (`Microsoft.AspNetCore.Authentication.JwtBearer`): the signature, the issuer, the audience and the time.
- There are two test users, `owner` with the email from `TENANT_EMAIL` and `tester`. Their password is in `.env`. Nobody can register.

### Kubernetes (stage 6)
- The same images run in Kubernetes: k3d on the own computer, k3s on the server. Docker Compose stays for development and for a start without Kubernetes.
- Plain manifests with Kustomize, which is part of `kubectl`: `deploy/k8s/base` has what is the same everywhere, an overlay (`local`, later `server`) has the differences: secrets, addresses, image tags.
- PostgreSQL and RabbitMQ run in the cluster, one copy each, with a volume. There is no copy of the data on another machine, so the server needs backups.
- Migrations: an init container with Flyway runs before a program that uses the database, so a program never starts with an old schema. Flyway takes a lock, so several at once do no harm. During an update the old version works until the new one is ready, so a migration must not break it.
- What the four services share (the connection string, the rights) is written once, in `common.yaml`, and the init container with Flyway in `migrate.yaml`; Kustomize adds them to each of them, the second one also to Keycloak.
- The Api always asks for a login there, as on the server, and shows Swagger UI, so that the login can be tried in a browser. Keycloak has a name of its own next to the Api: `http://keycloak.localhost:5090` and `http://localhost:5090` on the own computer. The two addresses are set once for every place.
- RabbitMQ has its own user with a password from the secret, not `guest`.
- Notifier: the old copy stops before the new one starts, because two at once could send the same email. The others may overlap.
- On the own computer Collector is off by default (no copies). The cluster has its own database and does not know when Docker Compose read the sites, so both together would break the limit of 30 minutes (§5). Emails go to Mailpit in the cluster, Telegram is off there.
- Two probes for the Api: `/health/live` without the database (if it fails, the container is restarted) and `/health` with it (if it fails, the Api gets no requests).
- Containers run without root, without extra rights and with a read-only file system (except Keycloak, which writes files at every start); the namespace enforces the level `restricted` of the Pod Security Standards.
- The versions of the images are the same as in `docker-compose.yml`; a test compares them.

### Repository structure
```
src/
  VacancyRadar.Core/            domain models and scoring rules, no DB or HTTP
  VacancyRadar.Infrastructure/  PostgreSQL, RSS, email, queue
  VacancyRadar.Api/Features/    one folder per feature (feature slices)
  VacancyRadar.Collector/
  VacancyRadar.Matcher/         stage 3
  VacancyRadar.Notifier/        stage 3
tests/
tools/VacancyRadar.LoadData/    fictional vacancies for load tests, stage 5
db/migrations/                  Flyway SQL migrations
keycloak/                       settings of the login server, stage 4
src/*/Dockerfile                one per service; built from the repository root
deploy/k8s/                     Kubernetes manifests, stage 6
.github/workflows/
docker-compose.yml
docker-compose.load.yml         database, Api and k6 for load tests, stage 5
load/                           k6 scenarios, stage 5
.env.example
```

Dependencies point inward: `Core` does not reference other projects.
KISS principle: a layer, interface or service is added only when it is needed.
Every intentional simplification is recorded in the "Intentional simplifications" section of the README: what was not done and why.

## 5. Data sources

A common interface in Core (a port), one class per source in Infrastructure (an adapter); Collector only runs them on a timer:

```csharp
public interface IVacancySource
{
    string Name { get; }
    Task<IReadOnlyList<Vacancy>> FetchAsync(CancellationToken ct);
}
```

### Djinni (first)
- URL: `https://djinni.co/jobs/rss/?primary_keyword=.NET`
- Fields: `title`, `link`, `description` (HTML), `pubDate`, `guid`, `category`.
- No separate fields for company, salary or city.
- Duplicate key: the vacancy number from `link`.

### DOU (second)
- URL: `https://jobs.dou.ua/vacancies/feeds/?category=.NET`
- Fields: `title`, `link`, `description` (HTML), `pubDate`, `guid`.
- `title` contains everything in one line: `Position в Company, salary, cities, віддалено` ("в" is "at", "віддалено" is "remote"); the salary, cities and format are optional.
- The title is split into fields: the company goes from the last " в " to the first comma, the part with `$` is the salary, the rest is the location. A title of another form is kept as it is, so the vacancy is not lost. A company with a comma in its name is split wrongly (an intentional simplification).
- An old vacancy that is published again gets a new `pubDate` but keeps its number.
- `guid` contains a timestamp, so the duplicate key is the vacancy number from `link`.

### Languages
Vacancy texts are in Ukrainian, Russian or English. This matters for scoring rules (stage 2), database collation and full-text search (stage 5).

### Rules for accessing sites
- No more than once every 30 minutes, with a clear `User-Agent`. The time of the last reading is kept in the database, so the rule also holds after a restart and when two Collectors run by mistake: a Collector that starts too early waits for the rest of the time.
- In early stages, RSS only; vacancy pages are not opened.
- Check the site's rules before reading pages.
- Feed URLs are set in configuration.

### How to add a source
The `vacancies` table describes a vacancy in general, not a vacancy of one site. Each source is an adapter that maps its own format to the common `Vacancy` model, so adding a source does not change the table.

1. Check the site's rules and the allowed request rate (see above).
2. Add a class `XxxSource : IVacancySource` and define its `external_id` rule: a stable id from the source (for example, the number from the vacancy URL); if there is none, the normalized URL (without `utm_` parameters and the trailing `/`) or its hash. `external_id` only has to be unique within its source.
3. Add a fictional test feed and parsing tests.
4. Add a migration that allows the new name in the `CHECK` constraint on `vacancies.source`.
5. Put the feed URL in configuration.

Fields that only one source has are not stored for now. If they become useful, a `source_data jsonb` column is added by a migration.
The same vacancy published on two sites is stored as two rows; cross-source duplicates are not detected (an intentional simplification).

## 6. Data

| Table | Main fields | Stage |
|---|---|---|
| `vacancies` | id, source, external_id, url, title, company?, location?, salary?, description, published_at, collected_at; unique(source, external_id) | 1 |
| `tenants` | id, email (unique, case-insensitive) | 2 |
| `filters` | tenant_id (one filter per user), keywords and stop words (`jsonb`: word → points), work format?, city?, English level?, experience?, threshold | 2 |
| `matches` | tenant_id, vacancy_id, score, passed, reasons and requirements (`jsonb`), filter_updated_at (the version of the filter it was scored with), scored_at, notified_at? (email), telegram_notified_at?; one row per user and vacancy | 2 |
| `applications` | tenant_id, vacancy_id, status (`saved`, `applied`, `interview`, `offer`, `rejected`), note?, created_at, updated_at; one row per user and vacancy | 2 |

Vacancies are shared by everyone; filters, scores and applications belong to a user (`tenant_id`).
Deleting a user deletes their filter, scores and applications, but not vacancies. A vacancy with an application cannot be deleted.
Collector deletes vacancies published more than a year ago (`Collector:KeepVacanciesDays`, 365; 0 keeps everything) together with their scores, at startup and then once a day. A vacancy with an application of any user stays. Such old vacancies are not saved from a feed either, otherwise a deleted one would come back with the next reading. If the site publishes a deleted vacancy again with a new date, it counts as new.
An empty optional field of a filter means "any". An empty `notified_at` means the email has not been sent yet, an empty `telegram_notified_at` the same for Telegram. A vacancy sent by email while Telegram is off, or to a user without Telegram, gets both marks, so turning Telegram on does not send old vacancies.
The schema changes only through Flyway migrations. EF Core does not create or alter tables.
EF Core is used for regular operations, Dapper for search and reports.
The words for the search are in the column `vacancies.search_vector`, which PostgreSQL fills itself; no program writes to it.

## 7. Vacancy scoring

- Keywords add points, stop words subtract them. Points are whole numbers; the score is their sum. A vacancy passes when its score is not below the threshold of the filter.
- A word is searched for in the title and the description, ignoring case, and counts once, no matter how often it occurs. The title has no extra weight for now.
- Only whole words count: `Java` is not found in `JavaScript`, nor `C` in `C#` or `C++`, while `.NET` is found in `ASP.NET`. Word forms are not recognized.
- Work format, city, English level and experience are extracted from the text (for DOU, also from the title).
- Work format and city are requirements, not points. A vacancy that names another format or another city does not pass, whatever its score. If the vacancy offers several formats or cities, one suitable is enough; remote and office offered together also count as hybrid.
- The city does not matter to a user who looks for remote work, nor when any format suits the user and the vacancy offers remote work.
- English level and experience are only flagged: a mismatch does not reject the vacancy, because these requirements are often negotiable and harder to recognize.
- Experience is the number of years that the text asks for, not any number of years: the age of the company does not count. From "7 to 10 years" the lower number is taken; if several requirements are named, the largest.
- An English level (A1–C2) counts only next to the word "English". Level names are converted: Intermediate is B1, Upper-Intermediate B2, Advanced and Fluent C1; from "B1/B2" the lower one is taken. "Good English" names no level, so the value is unknown.
- If a value cannot be determined, the vacancy is not discarded but flagged.
- Reasons are stored for every score, so it is clear why a vacancy passed or failed.
- A new vacancy is scored as soon as the message about it comes. At startup and every 30 minutes all vacancies without a score and those scored with an older version of the filter are scored too, so a changed filter applies within 30 minutes. A vacancy that was already sent through every channel that is on is never scored again.
- Only vacancies published within the last 7 days are scored (`Matching:MaxVacancyAgeDays`, read again on every run). After a filter change this keeps old vacancies out of the email and limits the work.

### Emails
- After every scoring run (from stage 3: 30 seconds after the first message about a suitable vacancy) each user gets at most one email with all suitable vacancies that were not sent yet, the highest score first. If there are none, no email is sent.
- For each vacancy the email shows the title, link, company, location and salary (if the source gives them), the points with their reasons, and flags: what the vacancy asks for beyond the filter and what it does not say.
- Vacancies are marked as sent after the mail server has accepted the email. If sending fails, they go out with the next run, however old they are by then: the age of a vacancy is checked only when it is scored. If the program stops between the two steps, the email is repeated: a rare repeat is better than a lost vacancy.
- Emails are sent via SMTP (MailKit). The server, sender and credentials are settings (`Smtp`); a password is allowed only over an encrypted connection.

### Telegram (stage 3)
- A second way of delivery next to email, added to Notifier after it becomes a service of its own. It reaches the phone without a mail server and without access to the mailbox of the user.
- Messages are sent through the Telegram Bot API with `HttpClient`, without a separate library: one method is enough.
- The bot token is a secret (`.env` or user secrets, never the repository or logs; the token is part of the request address, so addresses of these requests are not logged). Without a token the channel is off, and email works as before.
- The chat id is a setting next to the token, and so is the email of the user this chat belongs to (`Telegram:UserEmail`, in Docker Compose the same `TENANT_EMAIL`). Only this user gets Telegram messages, the others get emails: vacancies of one user must not come to the chat of another.
- Each channel has its own mark in `matches`, so a failure of one neither stops nor repeats the other. A vacancy is scored again after a filter change until both channels have it.
- One message has the whole list. Telegram allows 4096 characters, so a longer list is split between vacancies, and every part is marked right after it is sent: a failure in the middle repeats nothing.

## 8. API

| Method | Purpose | Stage |
|---|---|---|
| `GET /vacancies` | newest vacancies, filter by source, `limit` up to 100 | 1 |
| `GET /vacancies` | `search` in the title and the description (PostgreSQL full-text search): all words must occur, only whole words are found, the newest vacancies come first | 5 |
| `GET /vacancies` | pages: the answer has `next`, and `after` with this value gives the vacancies after it (keyset pagination, no page numbers) | 5 |
| `GET /vacancies/{id}` | a single vacancy | 1 |
| `GET /health` | health check with the database | 1 |
| `GET /health/live` | only shows that the process answers | 6 |
| `GET /filters`, `PUT /filters` | user filters | 2 |
| `GET /applications`, `PUT /applications/{vacancyId}` | applications of the user, filter by status | 2 |

FastEndpoints is used; request validation uses FluentValidation, which FastEndpoints includes. Errors are returned as Problem Details (RFC 9457), including unhandled ones (500, without a stack trace).
The list returns short items without the description; `GET /vacancies/{id}` returns the full vacancy.
`PUT /filters` replaces the whole filter and answers 204; `GET /filters` answers 404 until a filter is saved. Invalid filters are answered with 400 before the database is reached: points are whole numbers above zero, a word may occur only once regardless of case, and the threshold is not above the sum of the keyword points, because no vacancy could reach it.
`PUT /applications/{vacancyId}` creates the application or replaces its status and note, and answers 204; repeating the same request changes nothing. There is no `POST`, because the address is known in advance: one application per vacancy. An unknown vacancy is answered with 404. Any status may follow any other, so a mistake can be corrected. `GET /applications` returns the applications with the title, company and link of the vacancy, the last changed first.
The Api has two modes, `Tenant:Mode`. `Single` (the default) has no login and serves one user, whose email is set in `Tenant:Email` (user secrets, never the repository). In `Multi` every endpoint except `/health` and `/health/live` needs a token from Keycloak: without one the answer is 401, without a confirmed email in it 403. The user is found by the email in the token, so in both modes the same email means the same data, and is created on the first request. Endpoints get the user only through `ICurrentTenant` and do not know the mode.
Read endpoints query `DbContext` directly with a projection to the response (no repository): reading has no rules to protect. The list of vacancies with its search is written in SQL and run with Dapper. Writes go through ports in Core.
`GET /health` uses the built-in ASP.NET Core health checks with a database check: 200 when PostgreSQL is reachable, 503 when it is not. `GET /health/live` does not ask the database: a restart of the Api would not repair PostgreSQL.
`FastEndpoints.OpenApi` (based on `Microsoft.AspNetCore.OpenApi`) generates the OpenAPI description at `/openapi/v1.json`; Swagger UI at `/swagger` shows it. Only the UI package is taken from Swashbuckle (`Swashbuckle.AspNetCore.SwaggerUI`), not its generator. Both the description and the UI are enabled in Development; elsewhere the setting `Swagger:Enabled` turns them on. Docker Compose leaves them off, Kubernetes turns them on: the code is public, so the description is no secret, and every request needs a token. In the mode `Multi` the button "Authorize" opens the login page of Keycloak. The health checks are not described: they are probes for Docker and Kubernetes, not part of the API for clients.

## 9. Non-functional requirements

### Security
- Secrets only in `dotnet user-secrets` and `.env`; the repository contains `.env.example`.
- HTML from feeds is converted to plain text with AngleSharp (an HTML parser): no HTML is stored, so there is nothing to execute. Regular expressions are not used for this.
- SQL is parameterized only.
- XML is parsed with DTD processing prohibited.
- Rate limiting in Api: every user may send 100 requests at once and then 10 per second (`RateLimit`, a token bucket). More is answered with 429 and `Retry-After`. Requests without a token of a user with a confirmed email are counted by address. The health checks have no limit.
- Without a login the Api is available only on `localhost`.
- With the login (OIDC, Keycloak) a user sees only their own data. The user is taken only from the token, never from the request.

### Reliability
- A failure of one source does not stop the others.
- Reprocessing does not create duplicates or repeated emails.
- From stage 3: retries, a dead-letter queue, idempotent consumers.

### Logging
- Built-in `ILogger` (Microsoft.Extensions.Logging), structured messages with parameters, no string concatenation.
- In Docker, logs go to the console as JSON; during development, as plain text. The format is chosen by configuration (`Logging:Console:FormatterName`): JSON in `appsettings.json` (Production, the default in Docker), plain text in `appsettings.Development.json`.
- Analyzer CA2254 is a warning (and therefore a build error): a log message template must be a constant.
- Logs never contain passwords, email addresses or full vacancy texts. Mail server errors may quote the address, so only the failed step and the status code are logged.

### Concurrency
- A service handles several messages at once: they go through a bounded `Channel` to a fixed number of workers (`RabbitMq:Workers`). Matcher has 4, because each message waits for the database and RabbitMQ; Notifier has 1, because a message is only a signal there. The order of messages is not kept, and nothing depends on it.
- `CancellationToken` is supported everywhere.
- A unique index and `ON CONFLICT` protect against duplicates during concurrent writes.
- Statements that change several rows of `vacancies` or `matches` lock them in the order of the key. Without a common order two of them can wait for each other (a deadlock), and PostgreSQL cancels one.

### Performance (stage 5)
- One million fictional vacancies in a database of its own (`docker-compose.load.yml`), so the working system never sees them. They are made by a small program (`tools/VacancyRadar.LoadData`) and loaded via `COPY`. The same command always gives the same data: otherwise "before" and "after" could not be compared.
- k6 load tests in Docker next to that database. The Api, PostgreSQL and k6 have fixed limits of processors and memory, the same before and after. The load is a number of requests per second, not a number of users: users who wait for a slow server send less and hide the problem.
- Optimization based on measurements: `EXPLAIN (ANALYZE, BUFFERS)`, GIN index, keyset pagination.
- Before/after results in `docs/performance.md`.

## 10. Tests

- Framework: xUnit v3 (assertions via the built-in `Assert`) on Microsoft.Testing.Platform, enabled in `global.json` (`test.runner`). The .NET 10 SDK no longer runs xUnit v3 through VSTest.
- Unit: feed parsing and scoring rules.
- Architecture: `NetArchTest.Rules` checks that `Core` does not reference Infrastructure, Api, EF Core or Npgsql.
- Concurrent writes: several threads save the same vacancy at the same time; one row remains in the database.
- Integration: PostgreSQL in Testcontainers with the same migrations, applied by the same Flyway image as in Docker Compose. Api endpoints are tested through `WebApplicationFactory` (Microsoft.AspNetCore.Mvc.Testing) against that database.
- Emails: the real SMTP code sends to Mailpit in Testcontainers, the same image as in Docker Compose.
- Messages: the real code talks to RabbitMQ in Testcontainers, the same image as in Docker Compose; the tests also restart the server, delete a queue and stop a consumer in the middle of a message. The whole way from a scored vacancy to an email in Mailpit is tested with the real Notifier, and the way from a collected vacancy to the message for Notifier with the real Matcher, also when it is stopped in the middle of the work. One more test runs Collector, Matcher and Notifier together, with fictional feeds and a local server instead of Telegram: every suitable vacancy must come exactly once by email and once in Telegram.
- Login: Keycloak in Testcontainers, the same image as in Docker Compose, with the settings from the repository; the test goes through the login page like a browser.
- Separate data: two users with a login save their data, and every address of the running Api must give the second one the same answers as before. The addresses are read from the program, so a new endpoint is checked without changing the test. One more test runs the services for two users with different filters: each gets only the vacancies of their own filter.
- Test feeds in the repository are fictional. Copies of real feeds are kept only locally, in a folder listed in `.gitignore`.

## 11. Out of scope

Kafka, Redis, gRPC: not in the job posting.
Automatic collection from LinkedIn.
Web UI.
