#!/usr/bin/env bash
# Deploys one image tag. Goes back to the previous tag when the new one is not healthy.
# Usage: bash infra/scripts/deploy.sh <git-sha>
set -euo pipefail
# shellcheck source=infra/scripts/common.sh
source infra/scripts/common.sh

new=${1:?Give the image tag}
old=$(cat .current-tag 2>/dev/null || true)
[[ -n $(env_value IMAGE_PREFIX) ]] || { echo "Set IMAGE_PREFIX in .env"; exit 1; }

release() {
  export IMAGE_TAG=$1
  compose pull --quiet api worker frontend && compose up -d --no-build --wait --wait-timeout 180
}

if [[ -n $old ]]; then
  IMAGE_TAG=$old bash infra/scripts/backup.sh
fi

if release "$new"; then
  echo "$new" > .current-tag
  echo "Version $new is live"
  docker image prune -af --filter "until=336h" >/dev/null
  exit 0
fi

echo "Version $new is not healthy"
compose ps
if [[ -n $old ]] && release "$old"; then
  echo "Went back to $old"
else
  echo "Could not go back. The site may be down. Act now."
fi
exit 1
