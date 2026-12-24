---
name: record-decision
description: Saves a product or technical decision and updates every document that it changes. Use when the owner settles a question or changes a rule.
argument-hint: <decision in one sentence>
---

Decision: $ARGUMENTS

1. Look in `docs/DECISIONS.md` for an entry on the same subject. Update it, or add the next free number.
2. Write the status, the decision, the reason in one or two sentences, and what it would take to reverse it. Only the owner can make a decision ACCEPTED. If the owner did not clearly say it, use PROPOSED.
3. Search `docs/`, `CLAUDE.md`, `.claude/` and `tasks.json` for text that is now wrong. List those places for the owner, then change them.
4. If finished tasks are affected, add a new task to `tasks.json` instead of reopening the old one.
5. Run `node scripts/tasks.mjs render` and `node scripts/validate-setup.mjs`.
