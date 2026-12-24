# MediCareLocal

Find and book local clinics and doctors in India by PIN code. No medical records. By RajibLabs.

The app in `frontend/` is a clickable prototype with demo data. It is being turned into the real product task by task: the screens stay, and the server becomes .NET with MongoDB. **Do not put the prototype online for real people.** It has no real login.

Run the prototype: `cd frontend && bun install --frozen-lockfile && bun run dev`, then open http://localhost:3000

**Start here:** [docs/HOW_TO_USE_CLAUDE_CODE.md](docs/HOW_TO_USE_CLAUDE_CODE.md)
**What needs the owner:** [docs/OWNER_CHECKLIST.md](docs/OWNER_CHECKLIST.md)
**All documents:** [docs/INDEX.md](docs/INDEX.md)
**Tasks:** [docs/backlog/BACKLOG.md](docs/backlog/BACKLOG.md)

```bash
node scripts/validate-setup.mjs   # check the setup
node scripts/tasks.mjs next       # first task
claude                            # then type /next-task
```
