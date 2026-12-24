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
│   │   ├── app/                  router, providers, role guards
│   │   ├── features/             search, clinic, doctor, booking, account,
│   │   │                         clinic-portal, doctor-portal, admin-portal, support
│   │   ├── shared/               api (generated), components, hooks, styles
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

## Import rules

- Backend: Domain depends on nothing. Application depends on Domain. Checked by ArchitectureTests.
- Frontend: a feature never imports from another feature. Shared code goes to `shared/`. Checked by ESLint.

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
