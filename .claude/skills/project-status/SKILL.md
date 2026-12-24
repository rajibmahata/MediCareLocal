---
name: project-status
description: Gives the owner a short progress report in plain language. Use when the owner asks how the project is going.
---

Run `node scripts/tasks.mjs status`, `node scripts/tasks.mjs next`, and `git log --oneline -10 main`. Read the table in `docs/DECISIONS.md` and the open boxes in `docs/OWNER_CHECKLIST.md`.

Write at most 15 lines, for a reader who has not looked at the code:
1. What works today that a patient, clinic or doctor could use.
2. What is being built now.
3. What waits for the owner, the most urgent first. Name the task that it stops.
4. Tasks done out of the total for the phase.

Take everything from the files and git. Do not guess a finish date.
