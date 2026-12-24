#!/usr/bin/env bash
# Creates the replica set on the first run. Healthy means that this node accepts writes.
set -euo pipefail
mongosh --quiet --host 127.0.0.1 \
  -u "$MONGO_INITDB_ROOT_USERNAME" -p "$MONGO_INITDB_ROOT_PASSWORD" --authenticationDatabase admin \
  --eval '
    try { rs.status(); }
    catch (e) {
      if (e.codeName === "NotYetInitialized") {
        rs.initiate({ _id: "rs0", members: [{ _id: 0, host: "mongodb:27017" }] });
      } else { throw e; }
    }
    if (!db.hello().isWritablePrimary) { quit(1); }
  '
