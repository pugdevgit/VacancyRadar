# VacancyRadar

[![CI](https://github.com/pugdevgit/VacancyRadar/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/pugdevgit/VacancyRadar/actions/workflows/ci.yml)

VacancyRadar reads new vacancies from two job sites, [Djinni](https://djinni.co) and
[DOU](https://jobs.dou.ua), scores them against your filter and sends you one email with those that suit you,
and a Telegram message if you connect a bot.
Every vacancy comes with the reasons for its score, so you can see why it was chosen:

<img src="docs/images/email.png" width="500" alt="An email with three vacancies: the title, company, salary, points for every word, and notes about what to check">

*An email made by the program; the vacancies are fictional.*

It is a pet project with two goals: a tool that I use myself, and a demonstration of typical
.NET Developer skills. [REQUIREMENTS.md](REQUIREMENTS.md) lists these skills and shows where each one is in the code.

**Built with:** .NET 10, PostgreSQL 18, RabbitMQ, Keycloak, EF Core, Dapper, FastEndpoints, Flyway, MailKit, Docker, Kubernetes, xUnit v3, Testcontainers, k6, GitHub Actions.

## Highlights

- **Messages are not lost.** A message is saved in the same transaction as its vacancy ([outbox](src/VacancyRadar.Infrastructure/Messaging/Outbox.cs)),
  failed messages are tried again and then wait in a dead-letter queue. The [tests](tests/VacancyRadar.Tests/Services/WholeChainTests.cs)
  run the services together with a real PostgreSQL, RabbitMQ and mail server, also when only one of them runs at a time.
- **Fast with a million vacancies.** At 20 requests per second the search answered nothing within 10 seconds; now the median is 2 to 14 ms,
  without a cache or another server. [What was changed and how it was measured](docs/performance.md).
- **More than 700 tests.** PostgreSQL, RabbitMQ, Keycloak and the mail server are real ones in containers, not fakes.
  Tests also check [the dependencies between the layers](tests/VacancyRadar.Tests/Architecture/DependencyTests.cs) and that users never see each other's data.
- **Kubernetes.** The whole system runs in a [local cluster](docs/running.md#kubernetes) with the login turned on. An update of the Api
  under load lost none of 1000 requests ([D51](docs/decisions.md#d51-kubernetes-with-kustomize-migrations-before-every-start)).
- **Every decision is written down.** [More than 50 of them](docs/decisions.md), each with its alternatives and reasons.

## How it works

```mermaid
flowchart LR
    djinni[Djinni RSS] --> collector
    dou[DOU RSS] --> collector
    collector[Collector: collect] --> db[(PostgreSQL)]
    collector -->|vacancy.collected| queue1[[RabbitMQ]]
    queue1 --> matcher[Matcher: score]
    matcher <--> db
    matcher -->|vacancy.matched| queue2[[RabbitMQ]]
    queue2 --> notifier[Notifier: send]
    notifier <--> db
    notifier -->|SMTP| mail[Mail server, Mailpit by default]
    notifier -.->|HTTPS, optional| telegram[Telegram]
    user([User]) --> api[Api]
    api <--> db
    flyway[Flyway] -->|migrations| db
```

- **Collector** runs every 30 minutes, also when it was restarted in between. It reads the feeds, saves new vacancies and sends a message about each one.
  The message is saved together with the vacancy and deleted only after RabbitMQ has confirmed it (an outbox), so none is lost.
  Once a day it deletes vacancies older than a year, except those with an application.
- **Matcher** scores a new vacancy as soon as its message comes and sends a message if it suits you. Every 30 minutes
  it also looks for vacancies without an up-to-date score, so a changed filter applies to those already collected.
- **Notifier** waits 30 seconds after the first message and sends all new suitable vacancies in one email
  and, if it is set up, to Telegram. Each channel remembers what it has sent, so a failure of one does not affect the other.
  The messages only wake it up: what to send is read from the database, so a lost or repeated message does no harm.
- **Api** shows the vacancies, stores your filter and tracks your applications. If the login is on, it checks the tokens of Keycloak.
- **Flyway** creates and updates the database from plain SQL files in [db/migrations](db/migrations), then exits.

The code is divided into layers, and [tests](tests/VacancyRadar.Tests/Architecture/DependencyTests.cs) check the dependencies between them:

| Project | Contents |
|---|---|
| [Core](src/VacancyRadar.Core) | models, scoring rules, the text of the messages; no database, no HTTP |
| [Infrastructure](src/VacancyRadar.Infrastructure) | PostgreSQL, RSS, SMTP, Telegram, RabbitMQ |
| [Api](src/VacancyRadar.Api) | HTTP endpoints, one folder per feature |
| [Collector](src/VacancyRadar.Collector) | the background service that collects vacancies |
| [Matcher](src/VacancyRadar.Matcher) | the background service that scores them |
| [Notifier](src/VacancyRadar.Notifier) | the background service that sends emails and Telegram messages |

## Run it

You need [Docker](https://docs.docker.com/get-started/get-docker/) with Compose. The commands work in PowerShell and in Bash;
on Linux and macOS write `curl` instead of `curl.exe`.

1. Get the code and create the settings file. The values in it are enough to try the project.

   ```
   git clone https://github.com/pugdevgit/VacancyRadar.git
   cd VacancyRadar
   cp .env.example .env
   ```

2. Start the Api with the database and save a filter. Change [the example](docs/filter.example.json) as you like, the fields are explained [here](docs/running.md#filter).

   ```
   docker compose up -d api
   curl.exe -i -X PUT http://localhost:5080/filters -H "Content-Type: application/json" -d "@docs/filter.example.json"
   ```

   The answer is `204`. If the Api is not ready yet, repeat the second command after a few seconds.

3. Start everything else. Collector reads the sites at once and then every 30 minutes.
   The first email comes about half a minute later.

   ```
   docker compose up -d
   ```

4. Open the results:

   | What | Where |
   |---|---|
   | Emails | http://localhost:8025 |
   | Vacancies | http://localhost:5080/vacancies |
   | Logs | `docker compose logs -f collector matcher notifier` |
   | Queues | http://localhost:15672, user and password `guest` |
   | Login server (Keycloak) | http://localhost:8180, user `admin`, password from `.env` |

`docker compose down` stops everything and keeps the data.

**More:** [filter](docs/running.md#filter) · [emails in a real mailbox](docs/running.md#emails-in-a-real-mailbox) ·
[Telegram](docs/running.md#telegram) · [login](docs/running.md#login) · [failed messages](docs/running.md#failed-messages) ·
[Kubernetes](docs/running.md#kubernetes) · [run from the code](docs/running.md#from-the-code) · [load tests](docs/running.md#load-tests)

To build it and run the tests you need the .NET SDK from [global.json](global.json) and Docker:

```
dotnet build VacancyRadar.slnx
dotnet test --solution VacancyRadar.slnx
```

## Intentional simplifications

The project follows KISS: something is added when it is needed. This is what was left out on purpose.

| Simplification | Why |
|---|---|
| All services share one database | Separate databases would need copies of the same vacancies, too much for four small services of one author |
| Only one Notifier may run at a time | One is enough for a few emails a day; two could send the same email |
| No login by default in Docker Compose; the ports are open only to this computer | The first steps stay simple; `TENANT_MODE=Multi` turns the login on, in Kubernetes it is always on |
| Every copy of the Api would count requests by itself | There is one copy; a common counter needs one more server, for example Redis |
| In Kubernetes there is one PostgreSQL and one RabbitMQ, each with one volume | Copies need several machines; on a server backups come first |
| In Docker Compose RabbitMQ keeps the default user `guest` | Its ports are open only to this computer, and there is nothing to set before the first start; in Kubernetes it has its own user |
| The search finds whole words as they are written, without word forms | PostgreSQL has no Ukrainian dictionary, and the texts are in three languages |
| A vacancy published on both sites comes twice | Titles are too similar to compare: equal ones may belong to different vacancies |
| Later changes of a vacancy on the site are not picked up | The first version is enough to decide whether to open the link |
| Words are compared as they are, without word forms; the title has no extra weight | Simple rules are easy to explain and to correct in the filter |
| Work format, city, English and experience are found by text patterns and may be missed | Unknown values are flagged, so a mistake rarely hides a vacancy |
| A DOU company with a comma in its name is split wrongly | It is rare, and only the company and the city in the email look wrong |
| If the program stops right after sending, the email comes again | A repeated email is better than a lost vacancy ([D27](docs/decisions.md#d27-send-first-then-mark-as-sent)) |
| Only one user, `TENANT_EMAIL`, gets Telegram messages, the others get emails | There is one real user; a chat for each one needs one-time codes and reading the messages of the bot |
| Bounced emails are not tracked | The only recipient is the owner of the program |
| Applications have no history of statuses and cannot be deleted | The current status is enough for a personal list |

## Status

The system runs on my own computer, in Docker Compose, and in a local Kubernetes cluster. There is no public server yet:
it would cost money every month. The deployment is the last open part of the [plan](PLAN.md).

## More

- [docs/running.md](docs/running.md): settings, Kubernetes, development, failed messages
- [docs/decisions.md](docs/decisions.md): technical decisions, their alternatives and reasons
- [docs/performance.md](docs/performance.md): load tests with a million vacancies
- [TZ.md](TZ.md): the specification
- [PLAN.md](PLAN.md): stages, progress and a log with what went wrong
