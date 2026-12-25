# Deployment

## 1. Files

| File | Purpose |
|---|---|
| `compose.yaml` | All services, no published ports |
| `compose.override.yaml` | Local ports, only on 127.0.0.1. Loaded by itself |
| `compose.prod.yaml` | Ports 80 and 443, memory limits, certificate volumes |
| `infra/scripts/server-setup.sh` | New server: user, SSH, firewall, Docker, cron |
| `infra/scripts/check-local.sh` | Tests the local stack. Never for a server |
| `infra/scripts/tls.sh` | First certificate and renewal |
| `infra/scripts/deploy.sh` | Deploy a version, go back if unhealthy |
| `infra/scripts/backup.sh`, `restore.sh` | Encrypted backup and restore |
| `.github/workflows/ci.yml` | Checks, images, deployment |

## 2. Local

```bash
cp .env.example .env
docker compose up -d --build --wait
```

| Address | What |
|---|---|
| http://localhost:8080 | App and API together, as in production |
| http://localhost:5080 | API alone |
| http://localhost:15672 | RabbitMQ |
| mongodb://localhost:27017/?directConnection=true | MongoDB |

The app here is the standard build, so it has no clinics and no sign-in until the real API exists. For the screens with invented people, run `bun run dev` in `frontend/`.

Check the whole stack with `bash infra/scripts/check-local.sh`. It tests the addresses, the open ports, a MongoDB transaction, what happens when MongoDB stops, and that data survives `down` and `up`. It restarts the stack and keeps your data.

`docker compose down` keeps the data. `docker compose down -v` deletes it. MongoDB and RabbitMQ read their user names and passwords from `.env` only on the first start, so after changing those values, delete the data or change the users by hand.

### PIN codes

1. Download the "All India Pincode Directory" as CSV from data.gov.in. It needs the columns `pincode`, `officename`, `district`, `statename`, `latitude` and `longitude`.
2. Save it as `import/pincodes.csv` in the repo root. Git ignores that folder.
3. With the stack running:

```bash
docker compose run --rm --user "$(id -u):$(id -g)" -v ./import:/import worker import-pin-codes /import/pincodes.csv
```

On Windows, leave out the `--user` part. On the server, add `-f compose.yaml -f compose.prod.yaml` after `docker compose`.

The PIN codes without a location are in `import/pincodes.csv.without-location.csv`. Fill in the ones of the launch area, delete the other lines, save it under another name, and import that file in the same way. The command can be run again at any time.

### First root admin

```bash
docker compose exec worker dotnet MediCareLocal.Worker.dll create-root-admin you@example.com
```

It prints a link that sets the password and works once, for 72 hours. Keep it secret. Until the link is used, run the command again for a new link or to correct the email. After that it refuses. On the server, add `-f compose.yaml -f compose.prod.yaml` after `docker compose`.

### A root admin lost the authenticator app

The app refuses this for the only root admin. Use the command on the server:

```bash
docker compose exec worker dotnet MediCareLocal.Worker.dll reset-root-admin-totp you@example.com
```

It ends the old password and all sessions, and prints a link that sets a new password and works once, for 1 hour. If the link is lost, run the command again. After that, log in and set up the authenticator app again.

## 3. Production server

- 4 CPU, 8 GB memory, 100 GB disk, Ubuntu 24.04, **India region**.
- Only ports 22, 80 and 443 are open.
- **Docker goes around ufw.** A port published by Docker is open to the internet even when ufw blocks it. This is why MongoDB and RabbitMQ publish nothing in production.

### First time

1. Point the domain to the server.
2. As root: `bash server-setup.sh "<public ssh key>"`. Test the deploy login before closing the root window.
3. Create `/opt/medicarelocal/.env` from `.env.example`, with new secrets and `chmod 600`. Set `PUBLIC_URL`, `DOMAIN_NAME`, `ACME_EMAIL`, `IMAGE_PREFIX=ghcr.io/<owner>/<repo>` in lower case, and the backup values.
4. As deploy: `docker login ghcr.io` with a token that can only read packages.
5. As deploy: `rclone config` for the backup storage.
6. Copy `compose.yaml`, `compose.prod.yaml` and `infra/` to the folder.
7. `bash infra/scripts/tls.sh init`
8. In GitHub, add the values below, then set `DEPLOY_ENABLED` to `true`.
9. Create the root admin, see "First root admin" above.
10. Scan the server from another network: `nmap -Pn -p- <server>`. Expect 22, 80 and 443 only.

| GitHub setting | Type | Value |
|---|---|---|
| `VPS_HOST` | Secret | Server address |
| `VPS_SSH_KEY` | Secret | Private key of the deploy user |
| `VPS_KNOWN_HOSTS` | Secret | Output of `ssh-keyscan <server>`, checked against the console of the provider |
| `DOMAIN_NAME` | Variable | Domain |
| `DEPLOY_ENABLED` | Variable | `true` when ready |
| `production` | Environment | Owner as required reviewer |

## 4. From change to live

```mermaid
flowchart LR
  A[Pull request] --> B[Format, build, tests, contract]
  B --> C[End to end tests]
  C --> D[Owner merges]
  D --> E[Images with git version]
  E --> F[Owner approves]
  F --> G[Backup]
  G --> H[New version]
  H -->|healthy| I[Live]
  H -->|not healthy| J[Previous version]
```

There is a short break of a few seconds while containers are replaced. That is accepted for the MVP.

**Database changes must work with the previous version too**, because a return to the old version does not undo data changes. Add first, remove in a later release.

## 5. Go back by hand

```bash
cd /opt/medicarelocal
bash infra/scripts/deploy.sh <previous git version>
```

## 6. Backup and restore

- Every night at 20:40 server time (02:10 in India when the server uses UTC), and before each deployment.
- Encrypted with `BACKUP_PASSPHRASE`. **Keep the passphrase outside the server as well. Without it, backups are useless.**
- 7 daily and 4 weekly copies outside the server.
- Certificate images are not in the backup. They live for 30 days only and can be uploaded again.

Restore, first on a practice server:
```bash
rclone copy "<remote>/daily/<file>" .
bash infra/scripts/restore.sh <file>
```
Then apply the erasure list with the command made in PRIV-02, so that erased people stay erased. Practise every quarter and write down the time.

## 7. Monitoring

- Uptime check of the site and `/api/v1/categories` from an outside service.
- Alerts: service unhealthy, disk over 80 percent, no backup in 26 hours, messages in the dead letter queue `notifications.dead`, certificate with less than 14 days.
- Logs: `docker compose -f compose.yaml -f compose.prod.yaml logs -f api`. Access logs must be kept for 12 months, so OPS-02 sends them to storage outside the server.

## 8. Before each release

- [ ] CI is green
- [ ] Human check in `QA_TESTING_STRATEGY.md` section 5
- [ ] Data change works with the previous version
- [ ] One real test booking after the release, then cancel it
