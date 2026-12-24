# How to Use This With Claude Code

## 1. First time

On Windows, WSL Ubuntu is the easiest place to run this. You need git, Node 24, bun, Docker, the .NET 10 SDK and Claude Code.

```bash
cd /mnt/<drive>/<folder>/MediCareLocal   # your clone, as seen from WSL
cp .env.example .env                 # then change every value that says change-me
node scripts/validate-setup.mjs
claude
```

To see the app as it is today: `cd frontend && bun install --frozen-lockfile && bun run dev`, then open http://localhost:3000

Claude Code asks you to trust the folder and to allow the Playwright tool. Accept both. Type `/agents` and `/skills` to see that everything loaded.

## 2. Build one task

```
/next-task                 what should be done now, and why
/start-task INFRA-02       plan, branch, tests, code
/verify-task INFRA-02      run the checks and review the change
/ship-task INFRA-02        commit and open a pull request
```

Then run `/clear` before the next task. This matters: a fresh start keeps each task cheap and accurate, because old conversation is not sent again.

**Worked example, BOOK-02 (hold a slot).**
1. `/start-task BOOK-02` reads that one task, loads the `booking-integrity` skill, and shows a short plan. You say yes or correct it.
2. The backend engineer first writes a test where 50 people try to take the same slot. It fails, because there is no code.
3. It writes the atomic update until exactly one person wins.
4. `/verify-task BOOK-02` runs all tests, and two reviewers read the change: one for code, one for security and privacy.
5. `/ship-task BOOK-02` opens the pull request. You read it and merge.

## 3. What is inside

| Part | What it does |
|---|---|
| `CLAUDE.md` | Short rules, loaded every time |
| `.claude/rules/` | Rules for one folder, loaded only when files there are used |
| `.claude/agents/` | Eight specialists. Each works in its own context |
| `.claude/skills/` | The commands above, and deep knowledge loaded when needed |
| `.claude/hooks/` | Scripts that run every time and block dangerous actions |
| `.claude/settings.json` | What is allowed, asked or refused |

**Agents**

| Agent | Job | Can edit |
|---|---|---|
| solution-architect | Plans and design questions | No |
| backend-engineer | .NET API and worker | Yes |
| frontend-engineer | React PWA | Yes |
| ai-engineer | FastAPI service, Phase 3 | Yes |
| devops-engineer | Docker, CI, server scripts | Yes |
| qa-engineer | Tests and evidence | Yes |
| code-reviewer | Finds bugs in the change | No |
| security-privacy-reviewer | Finds access and data problems | No |

**Skills you type:** `/next-task`, `/start-task`, `/verify-task`, `/ship-task`, `/project-status`, `/record-decision`, `/privacy-check`.

**Skills Claude loads by itself:** `booking-integrity`, `api-contract`, `notification-flow`.

## 4. What the hooks block

- Opening or changing `.env`, keys and certificates.
- Writing something that looks like a real secret into any file.
- Pushing to `main`, force push, deleting Docker volumes, dropping the database, and similar commands.
- Editing `BACKLOG.md` by hand.

They catch accidents. They are not a security wall, so still read what Claude asks to run.

## 5. Keeping the cost down

- One task, then `/clear`.
- Small tasks use one engineer. Do not ask for all agents at once.
- Reviewers run at the end, not after every edit.
- If a task fails twice in the same way, stop and look at the cause yourself. Repeating costs more than thinking.
- `/usage` shows how much you have used.

## 6. Order of work

`node scripts/tasks.mjs status` shows progress. Phase 1 order is: move and clean the existing app, infrastructure, login, clinics and doctors, search, booking, notifications, reviews, privacy, admin, connect the screens, launch checks. The script never offers a task before the tasks it depends on are done.

## 7. If something goes wrong

| Problem | Do this |
|---|---|
| Commands do not appear | Start `claude` from the repo root, then check `/skills` |
| Hook error about node | Install Node, and check `node -v` in the same terminal |
| Playwright tool fails on Windows outside WSL | In `.mcp.json` use `"command": "cmd"` and put `"/c", "npx"` first in `args` |
| MongoDB does not become healthy | `docker compose logs mongodb` |
| Claude guesses a rule | Tell it to stop, then use `/record-decision` so the answer is kept |

## 8. Using OpenCode as well

The documents, `tasks.json` and scripts work with any agent. The hooks and `/` skills are for Claude Code. For OpenCode, tell it to read `CLAUDE.md` first.
