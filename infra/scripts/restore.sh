#!/usr/bin/env bash
# Replaces the database with a backup. Practise this on another server first.
# Usage: bash infra/scripts/restore.sh <file.enc>
set -euo pipefail
# shellcheck source=infra/scripts/common.sh
source infra/scripts/common.sh

file=${1:?Give the backup file}
export IMAGE_TAG=${IMAGE_TAG:-$(cat .current-tag 2>/dev/null || echo none)}
BACKUP_PASSPHRASE=$(env_value BACKUP_PASSPHRASE)
export BACKUP_PASSPHRASE

decrypt() { openssl enc -d -aes-256-cbc -pbkdf2 -iter 200000 -pass env:BACKUP_PASSPHRASE -in "$file"; }
# Reads the whole file once to prove the passphrase, then checks the mongodump signature.
decrypt > /dev/null || { echo "Cannot read this backup. Wrong passphrase or damaged file"; exit 1; }
signature=$({ decrypt 2>/dev/null || true; } | head -c 4 | od -An -tx1 | tr -d ' ')
[[ $signature == 6de29981 ]] || { echo "This is not a mongodump archive"; exit 1; }

read -r -p "This REPLACES all data. Type RESTORE to go on: " answer
[[ $answer == RESTORE ]] || { echo "Stopped"; exit 1; }

compose stop api worker
# shellcheck disable=SC2016
decrypt | compose exec -T mongodb bash -c \
  'mongorestore --archive --gzip --drop -u "$MONGO_INITDB_ROOT_USERNAME" -p "$MONGO_INITDB_ROOT_PASSWORD" --authenticationDatabase admin'
compose up -d --no-build --wait
echo "Restored. Now apply the erasure list, see docs/DEPLOYMENT.md section 6."
