# NewsAggregator

[![CI](https://github.com/Maximikik/NewsAggregator/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/Maximikik/NewsAggregator/actions/workflows/ci.yml)

A news aggregation backend built with **ASP.NET Core (.NET 10)**, **PostgreSQL**, **RabbitMQ** and **Redis**. It imports articles from RSS sources in the background, rates them with an LLM, and serves them through a REST API with JWT authentication and a personalised feed.

The project follows **Clean Architecture** and **CQRS**, and is the backend for a companion Angular client (in progress).

## Quick start

You only need [Docker](https://www.docker.com/products/docker-desktop/).

```bash
git clone https://github.com/Maximikik/NewsAggregator.git
cd NewsAggregator
cp .env.example .env
docker compose up -d --build
```

Change the values in `.env` before using this anywhere except your own machine.

| What | Where |
|---|---|
| Swagger UI | http://localhost:8080/swagger |
| Hangfire dashboard | http://localhost:8080/hangfire |
| RabbitMQ management | http://localhost:15672 (guest / guest) |

To see it working: register and log in through Swagger, click **Authorize** and paste the access token, then add a source with `POST /sources`:

```json
{ "name": "BBC News", "baseUrl": "https://feeds.bbci.co.uk/news/rss.xml" }
```

Its articles appear in `GET /articles` within 5 minutes, or right away if you trigger the `import-articles` job in the Hangfire dashboard.

## Features

- **Background import:** every 5 minutes a Hangfire job queues one RabbitMQ message per source, and a separate Worker service imports the articles
- **AI rating:** new articles are scored from 1 to 10 by Anthropic's Claude; without an API key this step is simply switched off
- **Reliable messaging:** failed messages are retried 3 times with a 30-second delay, then moved to a dead-letter queue
- **Personalised feed:** liking an article raises the weight of its categories, and the feed puts those categories first
- **Authentication:** JWT access tokens and revocable refresh tokens; passwords hashed with BCrypt
- **Caching:** query results cached in Redis or in memory, selected by configuration
- **Observability:** structured logging with Serilog, plus performance and error logging for every request
- **API docs:** Swagger UI in development and a Postman collection in `postman/`

## How it works

```mermaid
flowchart LR
    Client -->|REST| API[Web API]
    API --> DB[(PostgreSQL)]
    API --> Cache[(Redis)]
    API -->|import job, every 5 min| MQ[[RabbitMQ]]
    MQ -->|import and rating messages| Worker
    Worker -->|rating messages| MQ
    Worker -->|fetch| RSS[RSS feeds]
    Worker -->|rate| LLM[Anthropic API]
    Worker --> DB
    Worker --> Cache
```

Each queue has a `.retry` queue for delayed retries and a `.dead` queue for messages that could not be processed.

## Architecture

Dependencies point inwards:

```
NewsAggregator.WebAPI            Minimal API endpoints, request contracts, auth/CORS/Swagger setup
NewsAggregator.Worker            RabbitMQ consumers that import and rate articles
NewsAggregator.Infrastructure    EF Core, migrations, JWT, cache, RabbitMQ, RSS parser, Anthropic client, Hangfire jobs
NewsAggregator.Application       Use cases (commands/queries), validators, pipeline behaviours, interfaces
NewsAggregator.Domain            Entities, domain events, EF Core configurations
NewsAggregator.Tests             Automated tests
```

Key design decisions:

- **CQRS with pipeline behaviours:** validation, caching, performance monitoring and error logging live in one place instead of in every handler.
- **Result pattern:** handlers return explicit success or error results for expected failures instead of throwing exceptions.
- **Import and rating are separate messages:** a slow or failing LLM never blocks or repeats an import.
- **Safe to repeat:** RabbitMQ can deliver a message twice, so imports skip articles that already exist and rated articles are not rated again.
- **Untrusted input:** source URLs that point to private networks are rejected, and the LLM prompt treats article text as data, not instructions.

## Tech stack

| Area | Technology |
|---|---|
| Runtime | .NET 10, ASP.NET Core Minimal APIs, Worker Service |
| Data | PostgreSQL, Entity Framework Core 10 |
| CQRS | Mediator (source generator), FluentValidation |
| Messaging | RabbitMQ |
| Background jobs | Hangfire |
| Caching | Redis or in-memory |
| AI | Anthropic API |
| Auth | JWT bearer, refresh tokens, BCrypt |
| Mapping | Mapperly (compile-time) |
| Logging | Serilog |
| Tests | xUnit |
| Delivery | Docker Compose, GitHub Actions |

## API overview

| Method | Endpoint | Description | Auth |
|---|---|---|---|
| POST | `/users/register` | Register a user | no |
| POST | `/users/login` | Log in, receive access and refresh tokens | no |
| POST | `/users/refresh` | Exchange a refresh token for new tokens | no |
| POST | `/users/logout` | Revoke a refresh token | no |
| GET | `/users/feed` | Personalised article feed | yes |
| GET | `/articles` | List articles, page by page | no |
| GET | `/articles/{id}` | Get an article | no |
| POST | `/articles` | Create an article | yes |
| POST | `/articles/import` | Import articles from a source now | yes |
| POST | `/articles/{articleId}/like` | Like an article | yes |
| GET | `/categories/{id}` | Get a category | no |
| POST | `/categories` | Create a category | yes |
| GET | `/sources` | List sources | no |
| GET | `/sources/{id}` | Get a source | no |
| POST | `/sources` | Create a source | yes |

## Configuration

Docker Compose reads these from `.env`, which is not committed:

| Variable | Purpose |
|---|---|
| `POSTGRES_PASSWORD` | Database password |
| `JWT_SECRET_KEY` | Signs access tokens, at least 32 characters |
| `LLM_API_KEY` | Anthropic API key; leave empty to turn rating off |

## Development

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Start only the infrastructure in Docker:

```bash
docker compose up -d postgres redis rabbitmq
```

Set the secrets once, using the password from your `.env`:

```bash
dotnet user-secrets --project NewsAggregator.WebAPI set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=newsaggregator;Username=postgres;Password=<password>"
dotnet user-secrets --project NewsAggregator.WebAPI set "ConnectionStrings:Redis" "localhost:6379"
dotnet user-secrets --project NewsAggregator.WebAPI set "UseRedisCache" "true"
dotnet user-secrets --project NewsAggregator.WebAPI set "RabbitMq:HostName" "localhost"
dotnet user-secrets --project NewsAggregator.WebAPI set "RabbitMq:UserName" "guest"
dotnet user-secrets --project NewsAggregator.WebAPI set "RabbitMq:Password" "guest"
dotnet user-secrets --project NewsAggregator.WebAPI set "Jwt:Issuer" "newsaggregator"
dotnet user-secrets --project NewsAggregator.WebAPI set "Jwt:Audience" "newsaggregator-clients"
dotnet user-secrets --project NewsAggregator.WebAPI set "Jwt:SecretKey" "<random-text-of-at-least-32-characters>"
dotnet user-secrets --project NewsAggregator.WebAPI set "Jwt:ExpirationMinutes" "30"
dotnet user-secrets --project NewsAggregator.WebAPI set "Cors:AllowedOrigins:0" "http://localhost:4200"
dotnet user-secrets --project NewsAggregator.Worker set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=newsaggregator;Username=postgres;Password=<password>"
```

Run the API first, because it applies the database migrations, then the Worker in a second terminal:

```bash
dotnet run --project NewsAggregator.WebAPI
```

```bash
dotnet run --project NewsAggregator.Worker
```

Swagger is then at http://localhost:5041/swagger.

Run the tests (no database or Docker needed):

```bash
dotnet test
```

GitHub Actions runs the same tests on every pull request and also starts the whole Docker Compose stack.

## Roadmap

- Return article ratings from the API and use them in the feed
- Angular client (in progress)

## Author

**Maksim Rudalouski**, C#/.NET and Angular developer, Minsk, Belarus
[LinkedIn](https://www.linkedin.com/in/maksim-rudalouski-441a63221) · mrudalovskiy@gmail.com