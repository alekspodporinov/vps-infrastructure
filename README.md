# ExampleEnvironment

.NET 10 minimal API + инфраструктура в Docker Compose:

| Сервис   | Образ                       | Порт (host → контейнер) | Логин  | Пароль (env)        |
|----------|-----------------------------|-------------------------|--------|---------------------|
| webapi   | build `src/ExampleEnvironment.WebApi`          | 8090 → 8080             | —      | —                   |
| postgres | `pgvector/pgvector:pg17`    | 3306 → 5432             | `app`  | `POSTGRES_PASSWORD` |
| redis    | `redis:8-alpine`            | 6381 → 6379             | —      | `REDIS_PASSWORD`    |
| rabbitmq | build (4.2-management + delayed_message_exchange) | 5672, 15672 (UI) | `admin` | `RABBITMQ_PASSWORD` |
| mongodb  | `mongo:8`                   | 27017                   | `root` | `MONGO_PASSWORD`    |
| seq      | `datalust/seq`              | 8091 → 80 (UI), 5341 (ingest) | `admin` | `SEQ_ADMIN_PASSWORD_HASH` |

Host-порты подобраны так, чтобы не пересекаться с занятыми на VPS
(80, 443, 5432, 6379–6380, 8000, 8080–8087, 9090 и др.). Порты 3306 (Postgres)
и 6381 (Redis) переиспользуют открытые в файрволе порты бывшего ConveyClub
(MySQL и Valkey). Дополнительно на VPS нужно открыть: 5341, 5672, 8090, 8091,
15672, 27017.

Расширение `vector` в PostgreSQL включается автоматически init-скриптом
(`infrastructure/postgres/init/01-pgvector.sql`), плагины RabbitMQ
(`rabbitmq_management`, `rabbitmq_delayed_message_exchange`) — на этапе сборки образа.

## Локальный запуск

```bash
cp .env.example .env   # заполнить пароли (или использовать существующий .env)
docker compose up -d --build
```

- API: http://localhost:8090 (health: `/health`)
- RabbitMQ UI: http://localhost:15672 (admin / `RABBITMQ_PASSWORD`)
- Seq UI: http://localhost:8091 (admin; пароль хранится хэшем — сгенерировать:
  `echo 'pw' | docker run --rm -i datalust/seq config hash` → `SEQ_ADMIN_PASSWORD_HASH`)

## Тестовые роуты

| Роут | Методы | Хранилище |
|---|---|---|
| `/redis/cache/{key}` | POST `{"value","ttlSeconds?"}` / GET | Redis через `IDistributedCache` |
| `/redis/db/{dbIndex}/{key}` | POST `{"value"}` / GET | Redis напрямую (`StackExchange.Redis`), база 0–15 |
| `/postgres`, `/postgres/{id}` | POST `{"title","content"}` / GET | PostgreSQL, EF Core, таблица `Notes` |
| `/mongo`, `/mongo/{id}` | POST `{"title","content"}` / GET | MongoDB (`MongoDB.Driver`), коллекция `notes` |
| `/rabbit/direct` | POST `{"text","delaySeconds?"}` | MassTransit `Send` в очередь `direct-message` — получает один консюмер |
| `/rabbit/fanout` | POST `{"text","delaySeconds?"}` | MassTransit `Publish` — получают оба broadcast-консюмера (fanout) |
| `/mediator/echo` | POST `{"text"}` | MassTransit Mediator, in-process request/response без брокера |

`delaySeconds` > 0 включает отложенную доставку через `IMessageScheduler` —
бэкендом служит плагин `rabbitmq_delayed_message_exchange` (exchange типа
`x-delayed-message`, задержка хранится в брокере; Quartz/Hangfire не нужны).
MassTransit v8 (Apache 2.0).

Тестовое окружение: при каждом старте приложения все хранилища сбрасываются —
Postgres `EnsureDeleted`+`EnsureCreated` (+ `CREATE EXTENSION vector`), Mongo
drop database, Redis FLUSHALL. Миграций EF нет намеренно.

## Логирование

WebApi пишет структурированные логи через Serilog (`Serilog.AspNetCore` +
`Serilog.Sinks.Seq`): консоль + Seq (`Seq__ServerUrl`, в compose уже указывает
на `http://seq:5341`). Request-логи включены через `UseSerilogRequestLogging()`.
Пишите через обычный `ILogger<T>` с message-template параметрами — они
становятся полями в Seq.

Каждое событие обогащается полями `MachineName` (имя хоста/контейнера) и
`Environment` (из `ASPNETCORE_ENVIRONMENT`) — по ним в Seq можно отличать
локальные логи от серверных: фильтр `Environment = 'Development'` или
`MachineName like '...'`. Длительность HTTP-запросов уже пишется полем
`Elapsed` (мс) — можно фильтровать `Elapsed > 500`.

## Инфраструктура без API: docker-compose.infra.yml

Самодостаточный compose только с инфраструктурой (без webapi) — не требует
build-контекстов и локальных файлов, его можно **вставить в Coolify как
Docker Compose Empty** (без git-репозитория):

- rabbitmq: community-образ `heidiks/rabbitmq-delayed-message-exchange:4.2.0-management`
  (rabbitmq 4.2 + плагин уже внутри) вместо сборки из `infrastructure/rabbitmq`;
- pgvector-init инлайнится через стандартный механизм compose `configs.content`;
- порты, логины, пароли и volumes — те же, что в основном файле.

Локальный запуск: `docker compose -f docker-compose.infra.yml up -d`,
затем webapi из IDE/`dotnet run` (порты инфры — host-порты из таблицы выше).

## Деплой в Coolify

1. Новый проект → Add Resource → **Docker Compose** (репозиторий или paste).
2. Coolify сам подхватит переменные `POSTGRES_PASSWORD`, `REDIS_PASSWORD`,
   `RABBITMQ_PASSWORD`, `MONGO_PASSWORD` из compose-файла — задать значения
   в Environment Variables (`.env` в репозиторий не коммитится).
3. Deploy — Coolify соберёт образы `webapi` и `rabbitmq` и поднимет весь стек.
4. Домены: для `webapi` указать порт 8080 (порт контейнера, не host-порт),
   для RabbitMQ UI — 15672, для Seq UI — 80.

Секции `ports` нужны для локальной разработки; в Coolify внешний доступ
к HTTP-сервисам идёт через его прокси и назначенные домены.
