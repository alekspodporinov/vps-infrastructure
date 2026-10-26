#!/usr/bin/env bash
# Run local WebApi against remote (VPS) infrastructure and smoke-test all routes.
# All host/credential values come from the .env file in the repo root.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"

if [[ ! -f "$ROOT/.env" ]]; then
    echo "ERROR: $ROOT/.env not found. Copy .env.example to .env and fill in the values." >&2
    exit 1
fi
set -a; source "$ROOT/.env"; set +a

: "${VPS_HOST:?VPS_HOST is not set in .env}"
: "${POSTGRES_PASSWORD:?}" "${REDIS_PASSWORD:?}" "${MONGO_PASSWORD:?}" "${RABBITMQ_PASSWORD:?}"
SEQ_INGEST_URL="${SEQ_INGEST_URL:-http://$VPS_HOST:5341}"

BASE=http://localhost:5200
LOG=/tmp/webapi-vps.log

cd "$ROOT/src/ExampleEnvironment.WebApi"

# stop leftovers from previous runs
pkill -f "ExampleEnvironment.WebApi|dotnet run" 2>/dev/null || true
sleep 1

ConnectionStrings__Postgres="Host=$VPS_HOST;Port=3306;Database=app;Username=app;Password=$POSTGRES_PASSWORD" \
ConnectionStrings__Redis="$VPS_HOST:6381,password=$REDIS_PASSWORD" \
ConnectionStrings__MongoDb="mongodb://root:$MONGO_PASSWORD@$VPS_HOST:27017" \
RabbitMq__Host=$VPS_HOST RabbitMq__Port=5672 RabbitMq__Username=admin RabbitMq__Password=$RABBITMQ_PASSWORD \
Seq__ServerUrl=$SEQ_INGEST_URL \
nohup dotnet run > "$LOG" 2>&1 &

echo "WebApi starting (pid $!), log: $LOG"
for i in $(seq 1 60); do curl -sf -m 2 $BASE/health > /dev/null 2>&1 && break; sleep 2; done

echo "--- health:";        curl -s $BASE/health; echo
echo "--- redis cache:";   curl -s -X POST $BASE/redis/cache/greet -H 'Content-Type: application/json' -d '{"value":"hello vps"}'; curl -s $BASE/redis/cache/greet; echo
echo "--- redis db3:";     curl -s -X POST $BASE/redis/db/3/key1 -H 'Content-Type: application/json' -d '{"value":"vps db3"}'; curl -s $BASE/redis/db/3/key1; echo
echo "--- postgres:";      PG=$(curl -s -X POST $BASE/postgres -H 'Content-Type: application/json' -d '{"title":"vps note","content":"via EF"}' | python3 -c 'import json,sys;print(json.load(sys.stdin)["id"])'); curl -s $BASE/postgres/$PG; echo
echo "--- mongo:";         MG=$(curl -s -X POST $BASE/mongo -H 'Content-Type: application/json' -d '{"title":"vps note","content":"via driver"}' | python3 -c 'import json,sys;print(json.load(sys.stdin)["id"])'); curl -s $BASE/mongo/$MG; echo
echo "--- rabbit direct:"; curl -s -X POST $BASE/rabbit/direct -H 'Content-Type: application/json' -d '{"text":"vps direct"}'; echo
echo "--- rabbit fanout delayed 3s:"; curl -s -X POST $BASE/rabbit/fanout -H 'Content-Type: application/json' -d '{"text":"vps fanout","delaySeconds":3}'; echo
echo "--- mediator:";      curl -s -X POST $BASE/mediator/echo -H 'Content-Type: application/json' -d '{"text":"vps mediator"}'; echo
sleep 6
echo "--- consumers (from log):"; grep -E "consumer .*received" "$LOG" | tail -4
