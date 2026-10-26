# ExampleEnvironment

A .NET 10 minimal API plus infrastructure in Docker Compose:

| Service  | Image                       | Port (host → container) | Login  | Password (env)      |
|----------|-----------------------------|-------------------------|--------|---------------------|
| webapi   | build `src/ExampleEnvironment.WebApi`          | 8090 → 8080             | —      | —                   |
| postgres | `pgvector/pgvector:pg17`    | 3306 → 5432             | `app`  | `POSTGRES_PASSWORD` |
| redis    | `redis:8-alpine`            | 6381 → 6379             | —      | `REDIS_PASSWORD`    |
| rabbitmq | build (4.2-management + delayed_message_exchange) | 5672, 15672 (UI) | `admin` | `RABBITMQ_PASSWORD` |
| mongodb  | `mongo:8`                   | 27017                   | `root` | `MONGO_PASSWORD`    |
| seq      | `datalust/seq`              | 8091 → 80 (UI), 5341 (ingest) | `admin` | `SEQ_ADMIN_PASSWORD_HASH` |

Host ports are chosen so they don't clash with ports already in use on the VPS
(80, 443, 5432, 6379–6380, 8000, 8080–8087, 9090 and others). Ports 3306 (Postgres)
and 6381 (Redis) reuse firewall ports that were already open for a previous project
(MySQL and Valkey). The VPS also needs these ports open: 5341, 5672, 8090, 8091,
15672, 27017.

The PostgreSQL `vector` extension is enabled automatically by an init script
(`infrastructure/postgres/init/01-pgvector.sql`). The RabbitMQ plugins
(`rabbitmq_management`, `rabbitmq_delayed_message_exchange`) are enabled when the image is built.

## Running locally

```bash
cp .env.example .env   # fill in the passwords (or use an existing .env)
docker compose up -d --build
```

- API: http://localhost:8090 (health: `/health`)
- RabbitMQ UI: http://localhost:15672 (admin / `RABBITMQ_PASSWORD`)
- Seq UI: http://localhost:8091 (admin; the password is stored as a hash, generate it with
  `echo 'pw' | docker run --rm -i datalust/seq config hash` → `SEQ_ADMIN_PASSWORD_HASH`)

## Test routes

| Route | Methods | Storage |
|---|---|---|
| `/redis/cache/{key}` | POST `{"value","ttlSeconds?"}` / GET | Redis via `IDistributedCache` |
| `/redis/db/{dbIndex}/{key}` | POST `{"value"}` / GET | Redis directly (`StackExchange.Redis`), database 0–15 |
| `/postgres`, `/postgres/{id}` | POST `{"title","content"}` / GET | PostgreSQL, EF Core, `Notes` table |
| `/mongo`, `/mongo/{id}` | POST `{"title","content"}` / GET | MongoDB (`MongoDB.Driver`), `notes` collection |
| `/rabbit/direct` | POST `{"text","delaySeconds?"}` | MassTransit `Send` to the `direct-message` queue, received by one consumer |
| `/rabbit/fanout` | POST `{"text","delaySeconds?"}` | MassTransit `Publish`, received by both broadcast consumers (fanout) |
| `/mediator/echo` | POST `{"text"}` | MassTransit Mediator, in-process request/response without a broker |

`delaySeconds` > 0 turns on delayed delivery through `IMessageScheduler`.
It is backed by the `rabbitmq_delayed_message_exchange` plugin (an exchange of type
`x-delayed-message`; the delay is stored in the broker, so Quartz or Hangfire are not needed).
MassTransit v8 (Apache 2.0).

This is a test environment: every time the app starts, all storage is reset.
Postgres runs `EnsureDeleted` + `EnsureCreated` (+ `CREATE EXTENSION vector`), Mongo
drops the database, and Redis runs FLUSHALL. There are no EF migrations on purpose.

## Logging

The WebApi writes structured logs with Serilog (`Serilog.AspNetCore` +
`Serilog.Sinks.Seq`) to the console and to Seq (`Seq__ServerUrl`; in compose it already points
to `http://seq:5341`). Request logging is enabled with `UseSerilogRequestLogging()`.
Log through the regular `ILogger<T>` with message-template parameters; they
become fields in Seq.

Every event is enriched with `MachineName` (host or container name) and
`Environment` (from `ASPNETCORE_ENVIRONMENT`), so in Seq you can tell
local logs from server logs with a filter like `Environment = 'Development'` or
`MachineName like '...'`. HTTP request duration is already logged in the
`Elapsed` field (ms), so you can filter with `Elapsed > 500`.

## Infrastructure only: docker-compose.infra.yml

A self-contained compose file with only the infrastructure (no webapi). It needs no
build contexts or local files, so you can **paste it into Coolify as an
empty Docker Compose resource** (without a git repository):

- rabbitmq uses the community image `heidiks/rabbitmq-delayed-message-exchange:4.2.0-management`
  (RabbitMQ 4.2 with the plugin already included) instead of building from `infrastructure/rabbitmq`;
- the pgvector init script is inlined with the standard compose `configs.content` mechanism;
- ports, logins, passwords and volumes are the same as in the main file.

To run it locally: `docker compose -f docker-compose.infra.yml up -d`,
then start the webapi from your IDE or with `dotnet run` (use the infrastructure host ports from the table above).

## Deploying to Coolify

1. New project → Add Resource → **Docker Compose** (from the repository or pasted).
2. Coolify picks up the `POSTGRES_PASSWORD`, `REDIS_PASSWORD`,
   `RABBITMQ_PASSWORD` and `MONGO_PASSWORD` variables from the compose file. Set their values
   in Environment Variables (`.env` is not committed to the repository).
3. Deploy. Coolify builds the `webapi` and `rabbitmq` images and starts the whole stack.
4. Domains: for `webapi` use port 8080 (the container port, not the host port),
   for the RabbitMQ UI use 15672, and for the Seq UI use 80.

The `ports` sections are for local development; in Coolify, external access
to HTTP services goes through its proxy and the assigned domains.
