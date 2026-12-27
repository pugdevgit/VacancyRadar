# VacancyRadar

VacancyRadar reads new vacancies from two job sites, [Djinni](https://djinni.co) and
[DOU](https://jobs.dou.ua), scores them against your filter and sends you one email with those that suit you,
and a Telegram message if you connect a bot.
Every vacancy comes with the reasons for its score, so you can see why it was chosen.

It is a pet project with two goals: a tool that I use myself, and a demonstration of typical
.NET Developer skills. [REQUIREMENTS.md](REQUIREMENTS.md) lists these skills and shows where each one is in the code.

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
  Once a day it deletes vacancies older than a year, except those with an application (`Collector:KeepVacanciesDays`, 0 keeps everything).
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

**Built with:** .NET 10, PostgreSQL 18, RabbitMQ, Keycloak, EF Core, FastEndpoints, Flyway, MailKit, Docker, xUnit v3, Testcontainers, GitHub Actions.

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

**Emails in a real mailbox.** By default emails go to Mailpit, which only shows them. To receive them, set your address and your mail
server in `.env` ([.env.example](.env.example) has a sample) and run `docker compose up -d` again.

**Login.** By default the Api asks for no login and everything belongs to `TENANT_EMAIL`. With `TENANT_MODE=Multi` in `.env` every
request needs a token from Keycloak, and each user has a filter and applications of their own. The easiest way to try it is Swagger UI:
start the Api from the code with `dotnet run --project src/VacancyRadar.Api --launch-profile "http with login"` (it needs the settings from
[CLAUDE.md](CLAUDE.md#commands)), open http://localhost:5256/swagger, press **Authorize** and log in as `owner` or `tester`
with the password `KEYCLOAK_USER_PASSWORD`.

**Telegram.** It is off until you connect a bot of your own:

1. In Telegram open [@BotFather](https://t.me/BotFather), send `/newbot` and answer its questions. It gives you a token.
   The token is a secret: whoever has it controls the bot.
2. Open your new bot and press **Start**. A bot cannot write to you first.
3. Open `https://api.telegram.org/bot<token>/getUpdates` in a browser. The number after `"chat":{"id":` is your chat id.
   If the list is empty, write something to the bot and reload the page.
4. Set `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` in `.env` and run `docker compose up -d` again.

Vacancies that already came by email are not sent to Telegram again.

### Failed messages

A message that cannot be handled is tried 10 times within about 20 minutes. Then the log gets a line with the level `Error`,
and the message waits in a queue whose name ends with `.dead`. Vacancies are not lost meanwhile: Matcher and Notifier also check
the database every 30 minutes.

1. Read the error in the log and fix the cause first, otherwise the message fails again.
2. In the [RabbitMQ panel](http://localhost:15672) open **Queues and Streams** and the `.dead` queue. **Get messages** shows
   what is inside; leave **Ack Mode** as it is, then the messages stay in the queue.
3. Open **Move messages**, enter the name of the queue without `.dead`, for example `matcher.vacancy-collected`, and press the
   button. All messages of the queue are moved and get 10 new attempts.

A message that the program cannot read at all goes to `.dead` at once and comes back there after a move. **Purge Messages** deletes
everything in the queue.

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

To run a service outside Docker, set the connection string and the email once:

```
docker compose up -d flyway rabbitmq mailpit
dotnet user-secrets set "ConnectionStrings:VacancyRadar" "Host=localhost;Port=5432;Database=vacancyradar;Username=vacancyradar;Password=change-me" --project src/VacancyRadar.Api
dotnet user-secrets set "Tenant:Email" "you@example.com" --project src/VacancyRadar.Api
dotnet run --project src/VacancyRadar.Api
```

Swagger UI is then at http://localhost:5256/swagger. Collector, Matcher and Notifier need only the connection string.
Stop the container of the same service first, for example `docker compose stop notifier`: two Notifiers may send the same email twice,
and of two Collectors or Matchers you do not know which one gets the work.

### Load tests

A million fictional vacancies live in a database of their own, on port 5433, so they never get to your mailbox:

```
docker compose -f docker-compose.load.yml run --rm flyway
dotnet run --project tools/VacancyRadar.LoadData -c Release -- 1000000
```

It takes about 15 minutes and 5 GB, because the words for the search are prepared for every text. The program refuses a database that already has data.
Then k6 sends requests to an Api next to this database and prints a table:

```
docker compose -f docker-compose.load.yml up -d --build api
docker compose -f docker-compose.load.yml run --rm k6
```

The most important results, at 20 requests per second:

| Request | Before | After |
|---|---|---|
| the newest vacancies | 1% answered within 10 seconds | all answered, median 1 ms |
| search for a common word | none answered | all answered, median 2 ms |
| search for a rare word | none answered | all answered, median 14 ms |

What was changed and why, the limit and the price: [docs/performance.md](docs/performance.md).
`docker compose -f docker-compose.load.yml down -v` deletes everything.

### Kubernetes

The same images run in Kubernetes, with the login turned on.
You need `kubectl`, which comes with Docker Desktop, and [k3d](https://k3d.io), which starts a small cluster in Docker.

Copy `deploy/k8s/local/.env.example` to `deploy/k8s/local/.env`, set the values, then:

```
docker compose build
k3d cluster create --config deploy/k8s/local/k3d.yaml
k3d image import vacancyradar-api:latest vacancyradar-collector:latest vacancyradar-matcher:latest vacancyradar-notifier:latest --cluster vacancyradar
kubectl apply -k deploy/k8s/local
kubectl -n vacancyradar get pods
```

Import only the images of this project: with a downloaded one, for example Keycloak, in the same command nothing is imported,
although k3d reports success.

The Api is at http://localhost:5090/swagger, with a database of its own, empty at first. Press **Authorize** and log in as `owner`
or `tester` with the password `KEYCLOAK_USER_PASSWORD`; the field `client_secret` stays empty. Keycloak itself is at
http://keycloak.localhost:5090, user `admin`.
Emails go to a Mailpit in the cluster: run `kubectl -n vacancyradar port-forward service/mailpit 8026:8025` and open http://localhost:8026.

Collector is off here: the cluster does not know when Docker Compose read the sites, and both together would read them too often.
To turn it on, stop the other one, wait until 30 minutes have passed since it last read the sites, and start this one:

```
docker compose stop collector
kubectl -n vacancyradar scale deployment/collector --replicas=1
```

`kubectl apply` turns it off again. Before `docker compose start collector` wait 30 minutes in the same way.
`k3d cluster delete vacancyradar` deletes everything, also the data.

## Intentional simplifications

The project follows KISS: something is added when it is needed. This is what was left out on purpose.

| Simplification | Why | Changes in |
|---|---|---|
| All services share one database | Separate databases would need copies of the same vacancies, too much for four small services of one author | – |
| Only one Notifier may run at a time | One is enough for a few emails a day; two could send the same email | – |
| No login by default in Docker Compose; the ports are open only to this computer | The first steps stay simple; `TENANT_MODE=Multi` turns the login on, in Kubernetes it is always on | – |
| Every copy of the Api would count requests by itself | There is one copy; a common counter needs one more server, for example Redis | stage 6 |
| In Kubernetes there is one PostgreSQL and one RabbitMQ, each with one volume | Copies on several machines need several machines; the server will need backups | stage 6 |
| In Docker Compose RabbitMQ keeps the default user `guest` | Its ports are open only to this computer, and there is nothing to set before the first start; in Kubernetes it has its own user | – |
| The search finds whole words as they are written, without word forms | PostgreSQL has no Ukrainian dictionary, and the texts are in three languages | – |
| A vacancy published on both sites comes twice | Titles are too similar to compare: equal ones may belong to different vacancies | – |
| Later changes of a vacancy on the site are not picked up | The first version is enough to decide whether to open the link | – |
| Words are compared as they are, without word forms; the title has no extra weight | Simple rules are easy to explain and to correct in the filter | – |
| Work format, city, English and experience are found by text patterns and may be missed | Unknown values are flagged, so a mistake rarely hides a vacancy | – |
| A DOU company with a comma in its name is split wrongly | It is rare, and only the company and the city in the email look wrong | – |
| If the program stops right after sending, the email comes again | A repeated email is better than a lost vacancy ([D27](docs/decisions.md#d27-send-first-then-mark-as-sent)) | – |
| Only one user, `TENANT_EMAIL`, gets Telegram messages, the others get emails | There is one real user; a chat for each one needs one-time codes and reading the messages of the bot | – |
| Bounced emails are not tracked | The only recipient is the owner of the program | – |
| Applications have no history of statuses and cannot be deleted | The current status is enough for a personal list | – |

## More

- [docs/decisions.md](docs/decisions.md): technical decisions, their alternatives and reasons
- [docs/performance.md](docs/performance.md): load tests with a million vacancies
- [TZ.md](TZ.md): the specification
- [PLAN.md](PLAN.md): stages, progress and a log with what went wrong. Next: Kubernetes
