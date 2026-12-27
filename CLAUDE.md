# Instructions for Claude Code

Before starting work, read [TZ.md](TZ.md), [PLAN.md](PLAN.md) and [REQUIREMENTS.md](REQUIREMENTS.md).

## How we work
- Chat with the user in Russian.
- Everything in code and documentation files is in English, including comments. Another language only where TZ.md requires it (for example, Ukrainian words like "віддалено" when parsing DOU titles).
- Follow PLAN.md one item at a time. Before each stage, briefly explain what will be done and why, and wait for approval.
- Explain decisions so that they can be retold in a job interview.
- Do not add technologies that are not in TZ.md without discussing them first.
- If a decision changes, update TZ.md first.
- A plan item should fit into roughly 500 lines of code, excluding tests. If it is bigger, first split it into parts in PLAN.md. Each part is best done in a new chat.
- Small fixes (typos, clarifications in documents that do not change decisions) are made right away, without separate approval. If code is touched, building and running tests are still mandatory.

## After each item
1. Build the project and run the tests.
2. Only if everything passes, mark `[x]` in PLAN.md.
3. Update the status, evidence and counter in REQUIREMENTS.md.
4. Add an entry to the PLAN.md log.
5. If a technical decision was made, add an entry to [docs/decisions.md](docs/decisions.md): decision, alternatives, why.

## After each stage
Add a retrospective to the PLAN.md log: what went wrong and what we change in the process or in TZ.md.

## Constraints
- The repository will be public: no passwords, personal data or copies of real job postings.
- Commit and push only when asked.
- Commit messages: one short line in English with a Conventional Commits prefix (`feat:`, `fix:`, `docs:`, `test:`, `build:`, `ci:`, `refactor:`, `chore:`), no Co-Authored-By line. Show the message and the staged files to the user and wait for approval before committing.
- Git author email is the GitHub noreply address; never commit a personal email.
- Database schema changes only through Flyway migrations in `db/migrations/`, named `V<number>__<description>.sql`. Never edit a migration that has been committed: fix mistakes with a new migration. One migration is one logical change.

## Commands
Extend this section as build, test and run commands appear.

- Build: `dotnet build VacancyRadar.slnx`
- Test: `dotnet test VacancyRadar.slnx` (Docker Desktop must be running: integration tests start PostgreSQL, Flyway, Mailpit, RabbitMQ and Keycloak in Testcontainers)
- Run Api: `dotnet run --project src/VacancyRadar.Api` (http://localhost:5256, Swagger UI at `/swagger` in Development; needs the connection string once, like Collector: `dotnet user-secrets set "ConnectionStrings:VacancyRadar" "..." --project src/VacancyRadar.Api`, and your email: `dotnet user-secrets set "Tenant:Email" "<your email>" --project src/VacancyRadar.Api`; with a login: add `--launch-profile "http with login"`, Keycloak must be running: `docker compose up -d keycloak`)
- Run Collector: `dotnet run --project src/VacancyRadar.Collector` (in Development the first run waits 30 minutes; set `Collector__RunOnStartup=true` to run at once, if 30 minutes have passed since the last reading: its time is in the table `last_collection`; needs the connection string once: `dotnet user-secrets set "ConnectionStrings:VacancyRadar" "Host=localhost;Port=5432;Database=vacancyradar;Username=vacancyradar;Password=<from .env>" --project src/VacancyRadar.Collector`)
- Run Matcher: `dotnet run --project src/VacancyRadar.Matcher` (scores what has no up-to-date score at once and every 30 minutes, new vacancies as soon as their messages come; vacancies older than `Matching:MaxVacancyAgeDays` in its `appsettings.json` are not scored, a changed value applies without a restart; needs the connection string once, like Collector, with `--project src/VacancyRadar.Matcher`)
- Run Notifier: `dotnet run --project src/VacancyRadar.Notifier` (sends unsent vacancies at once, then 30 seconds after a message and every 30 minutes; needs the connection string once, like Collector, with `--project src/VacancyRadar.Notifier`; to send to a real mailbox instead of Mailpit set `Smtp:Host`, `Smtp:Port`, `Smtp:Security` (`StartTls` or `Tls`), `Smtp:UserName`, `Smtp:Password` and `Smtp:From` the same way; Telegram is off until `Telegram:BotToken`, `Telegram:ChatId` and `Telegram:UserEmail` (whose chat it is) are set, also the same way)
- Everything in Docker: copy `.env.example` to `.env` once and set `TENANT_EMAIL`, then `docker compose up -d` (add `--build` after a code change); Api at http://localhost:5080 (no Swagger UI: Production), logs: `docker compose logs -f collector matcher notifier`; a real mail server is set in `.env`; stop with `docker compose down` (data stays in the `postgres-data` volume); emails sent during development are shown at http://localhost:8025 and disappear when Mailpit restarts
- Before running a service from Rider, stop its container: `docker compose stop collector` (otherwise only one of the two reads the sites), `docker compose stop notifier` (otherwise an email may come twice), `docker compose stop matcher` (otherwise the container may take the message you are waiting for in the debugger). Only the infrastructure: `docker compose up -d flyway rabbitmq mailpit`
- Migrations: `docker compose up -d` applies new ones automatically; status `docker compose run --rm flyway info`; apply manually `docker compose run --rm flyway migrate`
- Load tests: `docker compose -f docker-compose.load.yml run --rm flyway` starts a separate PostgreSQL on port 5433 with all tables, `dotnet run --project tools/VacancyRadar.LoadData -c Release -- 1000000` fills it (only an empty one), `docker compose -f docker-compose.load.yml up -d --build api` and then `docker compose -f docker-compose.load.yml run --rm k6` measures the Api (port 5081; `-e RATE=1`, `-e ONLY=newest,rare` before `k6` change the load), `docker compose -f docker-compose.load.yml stop` stops it, `down -v` instead of `stop` deletes it with the data
- Keycloak admin console: http://localhost:8180 (user `admin`, password `KEYCLOAK_ADMIN_PASSWORD` from `.env`); test users `owner` and `tester`. `keycloak/vacancyradar-realm.json` is read only while the realm does not exist: to apply a change, delete the realm in the console and run `docker compose restart keycloak`
- Kubernetes on this computer: copy `deploy/k8s/local/.env.example` to `.env` in the same folder once, `k3d cluster create --config deploy/k8s/local/k3d.yaml`, `k3d image import vacancyradar-api:latest vacancyradar-collector:latest vacancyradar-matcher:latest vacancyradar-notifier:latest --cluster vacancyradar`, `kubectl apply -k deploy/k8s/local`; Api with Swagger UI at http://localhost:5090/swagger (login as `owner` or `tester`, password `KEYCLOAK_USER_PASSWORD` from that `.env`), Keycloak at http://keycloak.localhost:5090. Never import a downloaded image together with ours: nothing is imported then, although k3d reports success. After a code change, for example in Api: `docker compose build api`, import it again, `kubectl -n vacancyradar rollout restart deployment/api`. Logs: `kubectl -n vacancyradar logs -f deployment/matcher`. Emails: `kubectl -n vacancyradar port-forward service/mailpit 8026:8025`, then http://localhost:8026. Collector is off there; before `kubectl -n vacancyradar scale deployment/collector --replicas=1` stop the one of Docker Compose and wait until 30 minutes have passed since its last reading. Stop with `k3d cluster stop vacancyradar`, delete with the data `k3d cluster delete vacancyradar`. A new migration must also be added to `db/kustomization.yaml` (a test checks it)
- RabbitMQ management panel: http://localhost:15672 (user `guest`, password `guest`)
- psql: `docker compose exec postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"'`
