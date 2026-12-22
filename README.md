# VacancyRadar

VacancyRadar reads new vacancies from two job sites, [Djinni](https://djinni.co) and
[DOU](https://jobs.dou.ua), scores them against your filter and sends you one email with those that suit you.
Every vacancy comes with the reasons for its score, so you can see why it was chosen.

It is a pet project with two goals: a tool that I use myself, and a demonstration of typical
.NET Developer skills. [REQUIREMENTS.md](REQUIREMENTS.md) lists these skills and shows where each one is in the code.

## How it works

```mermaid
flowchart LR
    djinni[Djinni RSS] --> collector
    dou[DOU RSS] --> collector
    collector[Collector: collect, score, notify] <--> db[(PostgreSQL)]
    collector -->|SMTP| mail[Mail server, Mailpit by default]
    user([User]) --> api[Api]
    api <--> db
    flyway[Flyway] -->|migrations| db
```

- **Collector** runs every 30 minutes. It reads the feeds, saves new vacancies, scores them and sends one email.
  If nothing new suits you, no email is sent.
- **Api** shows the vacancies, stores your filter and tracks your applications.
- **Flyway** creates and updates the database from plain SQL files in [db/migrations](db/migrations), then exits.

The code is divided into layers, and [tests](tests/VacancyRadar.Tests/Architecture/DependencyTests.cs) check the dependencies between them:

| Project | Contents |
|---|---|
| [Core](src/VacancyRadar.Core) | models, scoring rules, the text of the email; no database, no HTTP |
| [Infrastructure](src/VacancyRadar.Infrastructure) | PostgreSQL, RSS, SMTP |
| [Api](src/VacancyRadar.Api) | HTTP endpoints, one folder per feature |
| [Collector](src/VacancyRadar.Collector) | the background service |

**Built with:** .NET 10, PostgreSQL 18, EF Core, FastEndpoints, Flyway, MailKit, Docker, xUnit v3, Testcontainers, GitHub Actions.

## Run it

You need [Docker](https://docs.docker.com/get-started/get-docker/) with Compose. The commands work in PowerShell and in Bash;
on Linux and macOS write `curl` instead of `curl.exe`.

1. Get the code and create the settings file. The values in it are enough to try the project.

   ```
   git clone https://github.com/pugdevgit/VacancyRadar.git
   cd VacancyRadar
   cp .env.example .env
   ```

2. Start the Api with the database and save a filter. Change [the example](docs/filter.example.json) as you like.

   ```
   docker compose up -d api
   curl.exe -i -X PUT http://localhost:5080/filters -H "Content-Type: application/json" -d "@docs/filter.example.json"
   ```

   The answer is `204`. If the Api is not ready yet, repeat the second command after a few seconds.

3. Start everything else. Collector reads the sites at once and then every 30 minutes.

   ```
   docker compose up -d
   ```

4. Open the results:

   | What | Where |
   |---|---|
   | Emails | http://localhost:8025 |
   | Vacancies | http://localhost:5080/vacancies |
   | Collector log | `docker compose logs -f collector` |

`docker compose down` stops everything and keeps the data.

**Emails in a real mailbox.** By default emails go to Mailpit, which only shows them. To receive them, set your address and your mail
server in `.env` ([.env.example](.env.example) has a sample) and run `docker compose up -d` again.

### Filter

| Field | Meaning |
|---|---|
| `keywords`, `stopWords` | points that a word adds or subtracts |
| `threshold` | the lowest score that still suits you |
| `workFormat`, `city` | a vacancy that names something else is rejected |
| `englishLevel`, `experienceYears` | a vacancy that asks for more is only flagged |

What the text does not say is flagged, not rejected.

## Develop

You need the .NET SDK from [global.json](global.json) and Docker.

```
dotnet build VacancyRadar.slnx
dotnet test --solution VacancyRadar.slnx
```

Integration tests start PostgreSQL, Flyway, Mailpit and RabbitMQ in containers, with the same versions as in
[docker-compose.yml](docker-compose.yml). Vacancies in the tests are made up.

To run Api or Collector outside Docker, set the connection string and the email once:

```
docker compose up -d flyway rabbitmq mailpit
dotnet user-secrets set "ConnectionStrings:VacancyRadar" "Host=localhost;Port=5432;Database=vacancyradar;Username=vacancyradar;Password=change-me" --project src/VacancyRadar.Api
dotnet user-secrets set "Tenant:Email" "you@example.com" --project src/VacancyRadar.Api
dotnet run --project src/VacancyRadar.Api
```

Swagger UI is then at http://localhost:5256/swagger. Collector needs only the connection string.
Stop its container first (`docker compose stop collector`), otherwise the sites are read twice.

## Intentional simplifications

The project follows KISS: something is added when it is needed. This is what was left out on purpose.

| Simplification | Why | Changes in |
|---|---|---|
| Collecting, scoring and sending run in one process | Two sites and one user do not need more; separate services come together with a message queue | stage 3 |
| One user, no login; the ports are open only to this computer | Login is a task of its own; the code already gets the user through one interface | stage 4 |
| RabbitMQ keeps the default user `guest` | Its ports are open only to this computer, and there is nothing to set before the first start | stage 6 |
| The list of vacancies has a limit but no pages and no search | They are worth adding when there is enough data to measure them | stage 5 |
| A vacancy published on both sites comes twice | Titles are too similar to compare: equal ones may belong to different vacancies | – |
| Later changes of a vacancy on the site are not picked up | The first version is enough to decide whether to open the link | – |
| Words are compared as they are, without word forms; the title has no extra weight | Simple rules are easy to explain and to correct in the filter | – |
| Work format, city, English and experience are found by text patterns and may be missed | Unknown values are flagged, so a mistake rarely hides a vacancy | – |
| A DOU company with a comma in its name is split wrongly | It is rare, and only the company and the city in the email look wrong | – |
| If the program stops right after sending, the email comes again | A repeated email is better than a lost vacancy ([D27](docs/decisions.md#d27-send-first-then-mark-as-sent)) | stage 3 |
| Bounced emails are not tracked | The only recipient is the owner of the program | – |
| Applications have no history of statuses and cannot be deleted | The current status is enough for a personal list | – |
| Collector reads the sites every time it starts | Restarts are rare; frequent ones could break the rule of one request in 30 minutes | – |

## More

- [docs/decisions.md](docs/decisions.md): technical decisions, their alternatives and reasons
- [TZ.md](TZ.md): the specification
- [PLAN.md](PLAN.md): stages, progress and a log with what went wrong. Next: RabbitMQ and separate services, login, a load test with a million vacancies, Kubernetes
