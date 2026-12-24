#!/usr/bin/env bash
# Encrypted MongoDB backup, copied off the server. Keeps 7 daily and 4 weekly.
set -euo pipefail
# shellcheck source=infra/scripts/common.sh
source infra/scripts/common.sh

export IMAGE_TAG=${IMAGE_TAG:-$(cat .current-tag 2>/dev/null || echo none)}
dir=${BACKUP_DIR:-/var/backups/medicarelocal}
remote=$(env_value BACKUP_REMOTE)
BACKUP_PASSPHRASE=$(env_value BACKUP_PASSPHRASE)
export BACKUP_PASSPHRASE
[[ -n $remote && -n $BACKUP_PASSPHRASE ]] || { echo "Set BACKUP_REMOTE and BACKUP_PASSPHRASE in .env"; exit 1; }

name="clinic-$(date -u +%Y%m%dT%H%M%SZ).archive.gz.enc"
tmp="$dir/$name.part"
trap 'rm -f "$tmp"' EXIT

# The quotes keep the password inside the container. pipefail stops on any broken step.
# shellcheck disable=SC2016
compose exec -T mongodb bash -c \
  'mongodump --quiet --archive --gzip --db medicarelocal -u "$MONGO_INITDB_ROOT_USERNAME" -p "$MONGO_INITDB_ROOT_PASSWORD" --authenticationDatabase admin' \
  | openssl enc -aes-256-cbc -pbkdf2 -iter 200000 -salt -pass env:BACKUP_PASSPHRASE > "$tmp"

[[ $(stat -c %s "$tmp") -gt 200 ]] || { echo "Backup is empty"; exit 1; }
mv "$tmp" "$dir/$name"

rclone copyto "$dir/$name" "$remote/daily/$name"
if [[ $(date -u +%u) -eq 7 ]]; then
  rclone copyto "$dir/$name" "$remote/weekly/$name"
fi
find "$dir" -name 'clinic-*.enc' -mtime +7 -delete
rclone delete "$remote/daily" --min-age 7d
rclone delete "$remote/weekly" --min-age 28d
echo "Backup $name saved"
