---
name: next-task
description: Shows which task should be done next and why. Use when the owner asks what to do next.
---

1. Run `node scripts/tasks.mjs next` and `node scripts/tasks.mjs status`.
2. If a task is in progress, suggest finishing it first.
3. Otherwise pick one ready task. Prefer the one that opens the most other work, and run `node scripts/tasks.mjs show <ID>` for it.
4. Check `docs/DECISIONS.md` for an OPEN or PROPOSED decision that this task depends on.

Answer in a few lines: the task, why this one, any decision the owner should make first, and the command `/start-task <ID>`. Do not start the work.
