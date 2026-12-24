---
paths:
  - "infra/**"
  - "compose*.yaml"
  - ".github/**"
---

# Infrastructure rules

- `compose.yaml` has no ports. Local ports go to `compose.override.yaml` and are bound to 127.0.0.1. Production publishes 80 and 443 only.
- `ports: []` in an override file does **not** remove ports. Compose joins the lists.
- A new variable is added to `.env.example` too, and is required with `${NAME:?}` when the app cannot work without it.
- Scripts start with `set -euo pipefail`, pass `shellcheck -x`, and run from the repo root.
- Containers do not run as root when the image allows it.
- Workflows use the smallest `permissions`, a timeout, and no secret in a log.
- Nginx passes `/api/` through unchanged. Do not add a slash at the end of `proxy_pass`.
