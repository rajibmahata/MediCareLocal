# MediCareLocal

Hyperlocal clinic and doctor discovery and booking platform for India. A patient enters a PIN code or area, finds approved clinics and verified doctors, books, and gets a serial number. Built by RajibLabs. MediCareLocal is a working name, so the display name always comes from configuration.

## Current state

`frontend/` holds a **prototype**: good screens for all four portals, with data in the browser and an Express API without login checks. We keep the screens and replace the rest with .NET and MongoDB, task by task. Read `docs/EXISTING_APP.md` before touching it.

- Run it today: `cd frontend && bun install --frozen-lockfile && bun run dev`, then http://localhost:3000. This is the demo build. Use bun, not npm: the lockfile is `bun.lock`.
- With the real API: start the local stack, then `bun run dev:api` in `frontend/`. Screens without an endpoint say "Not ready yet".
- `backend/` and `ai-service/` do not exist until their tasks create them.
- Do not copy patterns from `frontend/src/services/db.ts` or `frontend/src/server/`. They are the part that goes away.

## How to work here

1. Get work with `node scripts/tasks.mjs next`. Read one task with `node scripts/tasks.mjs show <ID>`. Do not read the whole of `tasks.json`.
2. Work on one task at a time, on branch `feature/<ID>-<short-name>`. Use `/start-task <ID>`.
3. Read only the documents listed in the task. Do not load all of `docs/`.
4. Write the failing test first for every rule in the task.
5. Run `/verify-task <ID>` before calling anything finished. Show the real command output. Never claim a test passed without running it.
6. If a document and the code disagree, or a requirement is unclear, stop and ask. Do not guess on a business rule.

## Stack

| Part | Technology | Folder |
|---|---|---|
| API and worker | .NET 10, ASP.NET Core, C# | `backend/` |
| Web app | React, TypeScript, Vite, PWA, Node 24 | `frontend/` |
| AI service (Phase 3) | Python 3.13, FastAPI, Qdrant | `ai-service/` |
| Data | MongoDB 8.0, single node replica set `rs0` | Docker |
| Queue | RabbitMQ 4 | Docker |
| Edge | Nginx, Certbot | `infra/` |

## Commands

```bash
docker compose up -d --build --wait      # local stack, reads .env in the repo root
dotnet test backend                      # backend unit and integration tests
dotnet format backend --verify-no-changes
bun run --cwd frontend lint
bun run --cwd frontend typecheck
bun run --cwd frontend test
bun run --cwd frontend e2e            # needs the local stack
node scripts/tasks.mjs next | show | start | done | status | render
node scripts/validate-setup.mjs          # checks docs, tasks, agents and skills
```

## Rules that must never be broken

1. **No medical data.** No symptoms, diagnosis, prescription, allergies, blood group, reason for visit, or free text notes about a patient. MIG-01 removed them from the prototype, and `privacyRules.test.ts` keeps them out. If a request needs one, stop and ask.
2. **One slot, one patient.** Every slot change is a single conditional atomic update. Never read and then write. Load the `booking-integrity` skill first.
3. **No registration number, no doctor.** Enforced in the domain and in the database.
4. **Nothing goes public without approval.** Search returns only ACTIVE clinics and VERIFIED doctors.
5. **Hidden reviews still count in the rating.** At most 10 hides per doctor, enforced on the server. No delete.
6. **Tenant isolation.** `clinicId` and `doctorId` come from the token, never from the request body.
7. **Every write is audited**, with no personal data in the log text.
8. **Notifications go through the outbox**, never directly from a request handler.
9. **Text shown to people uses translation keys.** No hardcoded strings.
10. **No secrets in git.** Never open or print `.env`.

## Boundaries

- Out of scope: health records, prescriptions, payments, telemedicine.
- Decisions marked PROPOSED in `docs/DECISIONS.md` are defaults that the owner has not confirmed. Build them as written, keep them easy to change, and mention it in the PR.
- Never push to `main`, deploy, or touch the production server unless the owner asks for it in this session.

## Where things are

`docs/INDEX.md` lists every document and when to read it. Rules for each folder load automatically from `.claude/rules/`.
