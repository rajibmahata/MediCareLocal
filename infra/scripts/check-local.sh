#!/usr/bin/env bash
# Proves that the running local stack works (QA-INFRA-01). Keeps your data.
# It stops MongoDB for a moment and restarts the whole stack, so never use it on a server.
# Usage: docker compose up -d --build --wait && bash infra/scripts/check-local.sh
set -euo pipefail
[[ -f compose.override.yaml && -f .env ]] || { echo "Run this in the repo root, with .env, on a development computer"; exit 1; }

app=http://localhost:8080
api=http://localhost:5080
mark="stack-check-$$"

pass() { echo "ok    $1"; }
fail() { echo "FAIL  $1"; exit 1; }

status() { curl -s -o /dev/null -m 10 -w '%{http_code}' "$1" || true; }

# Waits up to a minute, because health changes a few seconds after a container does.
expect_status() {
  local got
  for _ in $(seq 30); do
    got=$(status "$2")
    [[ $got == "$1" ]] && { pass "$2 is $1"; return; }
    sleep 2
  done
  fail "$2 is $got, expected $1"
}

# Runs a script as the app user, which is not the root user of MongoDB.
mongo() {
  # The variables belong to the container.
  # shellcheck disable=SC2016
  docker compose exec -T -e MARK="$mark" mongodb bash -c \
    'mongosh --quiet "mongodb://$MONGO_APP_USER:$MONGO_APP_PASSWORD@mongodb:27017/medicarelocal?replicaSet=rs0&authSource=medicarelocal" --eval "$1"' _ "$1"
}

clean_up() {
  mongo 'db.stackCheck.drop()' >/dev/null 2>&1 || true
  docker compose exec -T rabbitmq rabbitmqctl -q delete_vhost "$mark" >/dev/null 2>&1 || true
}
trap clean_up EXIT

echo "== Addresses"
expect_status 200 "$api/health/ready"
expect_status 200 "$app/"
page=$(curl -fsS "$app/")
[[ $page == *'id="root"'* ]] || fail "$app shows another page, not the app"
pass "the page is the app"
[[ $(curl -s "$app/server.cjs") == "$page" ]] || fail "server code can be downloaded from $app/server.cjs"
pass "no server code is public"
# The API has no such address and says 404. The web app would answer 200 with its page.
expect_status 404 "$app/api/stack-check"

echo "== Ports"
# shellcheck disable=SC2046
open=$(docker inspect --format '{{range .NetworkSettings.Ports}}{{range .}}{{println .HostIp .HostPort}}{{end}}{{end}}' \
  $(docker compose ps -q) | sed '/^$/d' | sort -u)
other=$(grep -v '^127\.0\.0\.1 ' <<<"$open" || true)
[[ -z $other ]] || fail "open to the network: $other"
ports=$(cut -d' ' -f2 <<<"$open" | sort -n | xargs)
[[ $ports == "5080 5672 8080 15672 27017" ]] || fail "unexpected ports: $ports"
pass "only on 127.0.0.1: $ports"

echo "== MongoDB transaction"
# shellcheck disable=SC2016
result=$(mongo '
  if (db.hello().setName !== "rs0") throw new Error("not replica set rs0");
  db.createCollection("stackCheck");
  const run = (end) => {
    const session = db.getMongo().startSession();
    session.startTransaction();
    session.getDatabase("medicarelocal").stackCheck.insertOne({ _id: process.env.MARK + "-" + end });
    if (end === "commit") session.commitTransaction(); else session.abortTransaction();
    session.endSession();
  };
  run("commit");
  run("abort");
  print(db.stackCheck.find({ _id: { $regex: process.env.MARK } }).toArray().map((d) => d._id).join());
')
[[ $result == "$mark-commit" ]] || fail "transaction left: $result"
pass "rs0 saves a committed transaction and drops an aborted one"
docker compose exec -T rabbitmq rabbitmqctl -q add_vhost "$mark"

echo "== MongoDB stops"
docker compose stop mongodb >/dev/null 2>&1
expect_status 503 "$api/health/ready"
expect_status 200 "$api/health/live"
docker compose start mongodb >/dev/null 2>&1
expect_status 200 "$api/health/ready"

echo "== Down and up"
docker compose down >/dev/null 2>&1
docker compose up -d --wait --wait-timeout 180 >/dev/null 2>&1 || fail "the stack does not start again"
[[ $(mongo 'print(db.stackCheck.countDocuments({ _id: process.env.MARK + "-commit" }))') == 1 ]] || fail "MongoDB lost data"
pass "MongoDB kept its data"
# Not in a pipe: grep -q stops at the first match, and docker compose then fails on the next line.
vhosts=$(docker compose exec -T rabbitmq rabbitmqctl -q list_vhosts)
grep -qx "$mark" <<<"$vhosts" || fail "RabbitMQ lost data"
pass "RabbitMQ kept its data"
expect_status 200 "$app/"

echo "The local stack works"
