# shellcheck shell=bash
# Shared by the server scripts. Run them from the repo root.
[[ -f compose.yaml && -f .env ]] || { echo "Run this from the folder with compose.yaml and .env"; exit 1; }

# Reads one value from .env without running the file as a script.
env_value() { sed -n "s/^$1=//p" .env | tail -n 1; }

compose() { docker compose -f compose.yaml -f compose.prod.yaml "$@"; }
