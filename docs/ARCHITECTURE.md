# Architecture

## 1. System view

```mermaid
flowchart TB
  U[Patient, clinic, doctor, admin browsers] -->|HTTPS 443| N[Nginx]
  N -->|/| F[Frontend static PWA]
  N -->|/api/| A[Core API, .NET 10]
  A --> M[(MongoDB rs0)]
  A -->|internal only, Phase 3| I[AI service, FastAPI]
  I --> Q[(Qdrant)]
  W[Worker, .NET 10] -->|reads outbox| M
  W <-->|publish and consume| R[[RabbitMQ]]
  W --> P[WhatsApp, SMS, email provider]
```

Only Nginx has public ports. Everything else talks on the internal Docker network.

## 2. Components

| Component | Responsibility | Must not |
|---|---|---|
| Frontend | One React PWA, four portals by role | Hold business rules that the API does not also enforce |
| Core API | All rules, all writes from users | Send messages directly |
| Worker | Outbox publishing, notifications, hold sweeper, ranking of doctors, day end closing, retention jobs | Expose HTTP, apart from health |
| AI service | Turns text into search filters | Write to MongoDB, or read personal data |
| MongoDB | Single source of truth | Be reachable from the internet |
| RabbitMQ | Work queue between worker parts | Be treated as storage |

## 3. Backend layers

```
Api -> Application -> Domain
Worker -> Application -> Domain
Infrastructure -> Application, Domain
```

- **Domain:** entities, state machines, rules. No package dependencies.
- **Application:** use cases and interfaces such as `ISlotRepository` and `INotificationSender`.
- **Infrastructure:** MongoDB, RabbitMQ, providers, file storage.
- **Api and Worker:** wiring only.

An architecture test fails the build if a layer points the wrong way.

**Writes:** a use case runs in `IUnitOfWork.RunAsync`. The changes, audit records and outbox events are saved in one transaction, or not at all. A write without an audit record is refused.

## 4. Key flow: booking

```mermaid
sequenceDiagram
  participant P as Patient
  participant A as API
  participant D as MongoDB
  participant W as Worker
  P->>A: POST /slots/{id}/hold
  A->>D: findOneAndUpdate if OPEN or hold expired
  D-->>A: updated slot, or nothing
  A-->>P: 200 holdToken, or 409 SLOT_UNAVAILABLE
  P->>A: OTP login, only if needed
  P->>A: POST /bookings with holdToken
  A->>D: transaction: slot BOOKED, serial +1, booking, outbox, audit
  A-->>P: 201 with serial number
  W->>D: read outbox
  W->>W: publish, consume, send with fallback
```

The rules behind this are in the `booking-integrity` skill and in `WORKFLOWS.md`.

## 5. API conventions

- Base path `/api/v1`. Nginx passes the path through unchanged.
- The contract is `docs/api/openapi.yaml`. Change it first, then the code.
- Errors: `{ "error": { "code": "SLOT_UNAVAILABLE", "message": "...", "traceId": "..." } }`. The frontend branches on `code` only. `traceId` is `@tr` in the logs and `traceId` in the audit log. `VALIDATION_FAILED` also has `fields`.
- Rate limits have the named policies `search`, `otp`, `login`, `hold`, `booking` and `support`, and count requests from one address. Change one with a setting such as `RateLimits__search__Requests`.
- Lists use cursor paging: `?cursor=&limit=`, limit 50 at most.
- `Idempotency-Key` is required on `POST /bookings` and `POST /bookings/{bookingId}/reschedule`.
- Times are stored in UTC and shown in Asia/Kolkata. A `serviceDate` is the local calendar date.

## 6. Identity and access

| Role | Login | Second factor |
|---|---|---|
| Patient | Phone OTP | Not needed |
| Doctor | Email and password | Optional |
| Clinic admin, front desk | Email and password | Required for clinic admin |
| Platform admin, root admin | Email and password | Required |

- Access token lives 15 minutes, in memory in the browser. Refresh token lives 7 days, in an HttpOnly, Secure, SameSite=Strict cookie, and changes on every use. Reuse of an old one ends the whole session family.
- One login starts one session family, on one device. The 7 days start again at every refresh. Role, clinic, permissions and status are read again too, so a suspended or closed account gets no new token.
- The browser must refresh one at a time, also with several tabs open. Two refreshes with the same cookie look like a theft, and end the session.
- Logout needs an access token that still works. The browser refreshes first when it is older, and never says "logged out" after a 401, because the cookie is then still valid.
- `frontend/src/shared/session/apiSession.ts` does this. Login, refresh and logout run in one Web Lock for all tabs, and a `BroadcastChannel` message, without a token, tells the other tabs. When the answer of a refresh is lost on the way, the next refresh uses the old cookie and the person must log in again.
- The role guards in `frontend/src/app/` only keep people out of screens. They protect no data.
- Suspending staff (`StaffSuspension`), a new password, turning on the second factor and closing a patient account end all sessions (`UserSessions.EndAllAsync`). An access token that was given before works until it ends, 15 minutes at most.
- The staff login answers `TOTP_SETUP_REQUIRED` or `TOTP_REQUIRED` until the second factor is there, and no token is given before. So the setup asks for the password again and not for a token. A second factor that is set up cannot be replaced with a password.
- `LOGIN_FAILED` is the one answer for an unknown email, a wrong password, a wrong code and a locked account.
- An invitation and a password reset are links to `/set-password#token=...`. The token is calculated from the id of the link and the field key, so it is stored nowhere. After `#` it reaches no server log.
- The access token holds the id, the role, `clinicId`, `doctorId` and the permissions of an admin. A change counts at the next token, 15 minutes later at most.
- Every endpoint names its policy. The default policy denies access.
- Tenant filters are applied in the repository layer from the token. Another clinic gets 404, not 403, so that ids do not leak.
- `ICaller.Tenant` says whose data the caller may reach: one patient, one doctor, one clinic, everything (admins and the worker), or nothing. A use case takes the ids for new records from it. A repository adds `TenantFilter.Of(...)` to the same query as the id. It names the owner fields of the collection, and an owner that is not named finds nothing.
- Admins are not limited by the filter, so an endpoint for them depends on its policy alone.
- Consents, data requests and support tickets belong to one login and not to a clinic or doctor. They are filtered on `ICaller.Actor`, for admins too.
- A record that names no clinic, such as a certificate or a weekly pattern, is reached through the affiliation: find that with the filter first, then use its ids.
- Every endpoint without an admin policy or `public` has a `TenantCase` in the integration tests, or the build fails. The test calls it as every role of its policy, first as a stranger with the same doctor or patient, and then as the owner. `TenantCases.Exempt` lists the exceptions with a reason.

## 7. Technology choices

| Need | Choice | Note |
|---|---|---|
| API | ASP.NET Core minimal APIs or controllers, one style only | INFRA-01 picks controllers |
| Validation | FluentValidation | |
| API document | `Microsoft.AspNetCore.OpenApi` | Compared with `openapi.yaml` in CI |
| Mongo | Official `MongoDB.Driver` | |
| Password hash | ASP.NET Core Identity `PasswordHasher` | 210,000 rounds |
| Leaked passwords | Pwned Passwords range API | Gets 5 characters of a hash, never the password |
| Logs | Serilog JSON to console | No personal data |
| Backend tests | xUnit, Testcontainers | Plain xUnit asserts |
| Frontend data | TanStack Query, generated API types | |
| Forms | React Hook Form, Zod | |
| Languages | i18next | |
| Styles | Tailwind CSS with design tokens | See `DESIGN_BRIEF.md` |
| Frontend tests | Vitest, Testing Library, Playwright, axe | |
| Maps | OpenStreetMap data, MapLibre | Check tile usage terms |
| PIN codes | India Post PIN directory import | See DATA_MODEL |

## 8. Growth path

1. MVP: everything on one VPS.
2. First pressure point: move MongoDB to its own server or a managed cluster.
3. Then run more API and worker containers. Both keep no state, and the outbox lease stops double sending.
4. Do not split the API into microservices until a team needs it.

## 9. Integrations

| Integration | Phase | Note |
|---|---|---|
| Messaging provider | 1 | Behind `INotificationSender` |
| Geocoding | 1 | PIN centre plus a map pin moved by the clinic |
| HPR, HFR | 3 | `hprId` and `hfrId` fields are reserved. Access rules must be checked with ABDM |
| Consent Manager | Later | Consent records already hold purpose, version and time |
