# Running VacancyRadar

The first start is in the [README](../README.md#run-it). Here is everything else: settings, Kubernetes, development and what to do when something fails.

- [Filter](#filter)
- [Emails in a real mailbox](#emails-in-a-real-mailbox)
- [Telegram](#telegram)
- [Login](#login)
- [Old vacancies](#old-vacancies)
- [Failed messages](#failed-messages)
- [Kubernetes](#kubernetes)
- [From the code](#from-the-code)
- [Load tests](#load-tests)

## Filter

The filter is saved with `PUT /filters`; [filter.example.json](filter.example.json) is an example.

| Field | Meaning |
|---|---|
| `keywords`, `stopWords` | points that a word adds or subtracts |
| `threshold` | the lowest score that still suits you |
| `workFormat`, `city` | a vacancy that names something else is rejected |
| `englishLevel`, `experienceYears` | a vacancy that asks for more is only flagged |

What the text does not say is flagged, not rejected.

## Emails in a real mailbox

By default emails go to Mailpit, which only shows them. To receive them, set your address and your mail
server in `.env` ([.env.example](../.env.example) has a sample) and run `docker compose up -d` again.

## Telegram

Telegram is off until you connect a bot of your own:

1. In Telegram open [@BotFather](https://t.me/BotFather), send `/newbot` and answer its questions. It gives you a token.
   The token is a secret: whoever has it controls the bot.
2. Open your new bot and press **Start**. A bot cannot write to you first.
3. Open `https://api.telegram.org/bot<token>/getUpdates` in a browser. The number after `"chat":{"id":` is your chat id.
   If the list is empty, write something to the bot and reload the page.
4. Set `TELEGRAM_BOT_TOKEN` and `TELEGRAM_CHAT_ID` in `.env` and run `docker compose up -d` again.

Vacancies that already came by email are not sent to Telegram again.

## Login

By default the Api asks for no login and everything belongs to `TENANT_EMAIL`. With `TENANT_MODE=Multi` in `.env` every
request needs a token from Keycloak, and each user has a filter and applications of their own. The easiest way to try it is Swagger UI:
start the Api [from the code](#from-the-code) with `dotnet run --project src/VacancyRadar.Api --launch-profile "http with login"`,
open http://localhost:5256/swagger, press **Authorize** and log in as `owner` or `tester` with the password `KEYCLOAK_USER_PASSWORD`.

## Old vacancies

Once a day Collector deletes vacancies published more than 365 days ago, except those with an application. To change the number,
add `Collector__KeepVacanciesDays` to the environment of `collector` in [docker-compose.yml](../docker-compose.yml): from 30 to 3650, or 0 to keep everything.

## Failed messages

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

## Kubernetes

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

## From the code

You need the .NET SDK from [global.json](../global.json) and Docker.

```
dotnet build VacancyRadar.slnx
dotnet test --solution VacancyRadar.slnx
```

Integration tests start PostgreSQL, Flyway, Mailpit, RabbitMQ and Keycloak in containers, with the same versions as in
[docker-compose.yml](../docker-compose.yml). Vacancies in the tests are made up.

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

## Load tests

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

The results, what was changed and why, the limit and the price: [performance.md](performance.md).
