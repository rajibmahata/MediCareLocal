#!/usr/bin/env bash
# Starts MongoDB as a single node replica set with login turned on.
# A replica set with login needs a key file, readable by its owner only.
set -euo pipefail
key=/data/configdb/replica.key
printf '%s' "$MONGO_REPLICA_KEY" > "$key"
chown mongodb:mongodb "$key"
chmod 400 "$key"
exec docker-entrypoint.sh mongod --replSet rs0 --keyFile "$key" --bind_ip_all
