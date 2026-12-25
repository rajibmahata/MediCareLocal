# Application Structure

One git repository. Folders marked * are created by tasks.

```
medicarelocal/
├── CLAUDE.md                     project instructions for Claude Code
├── .claude/                      agents, skills, rules, hooks, settings
├── .mcp.json                     Playwright browser tool
├── compose.yaml                  shared service definitions, no public ports
├── compose.override.yaml         local development, loaded automatically
├── compose.prod.yaml             production additions
├── .env.example
├── docs/
├── infra/                        Dockerfiles, Nginx, MongoDB, server scripts
├── scripts/                      tasks.mjs, validate-setup.mjs
├── .github/workflows/
├── backend/ *
│   ├── MediCareLocal.slnx
│   ├── Directory.Build.props     nullable on, warnings as errors
│   ├── Directory.Packages.props  one place for package versions
│   ├── src/
│   │   ├── MediCareLocal.Domain/
│   │   ├── MediCareLocal.Application/
│   │   ├── MediCareLocal.Infrastructure/
│   │   ├── MediCareLocal.Api/
│   │   └── MediCareLocal.Worker/
│   └── tests/
│       ├── MediCareLocal.UnitTests/
│       ├── MediCareLocal.IntegrationTests/
│       └── MediCareLocal.ArchitectureTests/
├── frontend/                     the existing app, see EXISTING_APP.md
│   ├── src/
│   │   ├── app/                  addresses, pages, role guards
│   │   ├── components/           screens of the prototype, moved to features/ by the UI tasks
│   │   ├── features/             search, clinic, doctor, booking, account,
│   │   │                         clinic-portal, doctor-portal, admin-portal, support
│   │   ├── demo/                 the demo behind the hooks, deleted by MIG-03
│   │   ├── shared/               api, session, query, consent, components, i18n
│   │   └── locales/              en, hi, bn, ta, te, mr
│   └── e2e/
└── ai-service/ *                 Phase 3
    ├── app/
    └── tests/
```

## Backend feature folders

Application code is grouped by feature, and the same names are used in Domain and Infrastructure: `Auth`, `Clinics`, `Doctors`, `Search`, `Scheduling`, `Bookings`, `Notifications`, `Reviews`, `Privacy`, `Support`, `Admin`, `Audit`.

```
Application/Bookings/
├── HoldSlot.cs            command, validator, handler
├── ConfirmBooking.cs
├── CancelBooking.cs
└── IBookingRepository.cs
```

## Frontend feature folders

```
features/booking/
├── data.ts     what the feature needs, as an interface, and its two versions: API and demo
└── hooks.ts    TanStack Query hooks. Screens use only these
```

To connect a feature to the API, replace `notConnected('UI-0x')` in its `data.ts` with calls through `api` or `publicApi`, and change the types to the ones of the contract. Until then the standard build shows "Not ready yet" on that screen.

## Import rules

- Backend: Domain depends on nothing. Application depends on Domain. Checked by ArchitectureTests.
- Frontend: a feature never imports from another feature. Shared code goes to `shared/`. Checked by ESLint.
- Frontend: only `src/demo/` uses `services/db.ts` and `services/authService.ts`. Checked by ESLint.

## Names

| Item | Style | Example |
|---|---|---|
| C# class, method | PascalCase | `HoldSlotHandler` |
| React component file | PascalCase | `SlotGrid.tsx` |
| Hook | camelCase with use | `useHoldTimer` |
| Python | snake_case | `parse_query` |
| JSON and MongoDB fields | camelCase | `serviceDate` |
| Error code | UPPER_SNAKE | `SLOT_UNAVAILABLE` |
| Translation key | feature.screen.item | `booking.hold.expired` |
| Branch | feature/ID-name | `feature/BOOK-02-slot-hold` |
| Commit | Conventional Commits with task | `feat(booking): hold slot atomically (BOOK-02)` |
