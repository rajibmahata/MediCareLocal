---
name: verify-task
description: Runs every check for a task and has it reviewed by agents that did not write it.
argument-hint: <TASK-ID>
disable-model-invocation: true
---

Task: $ARGUMENTS

1. **Automatic checks**, only for the parts that changed. Stop at the first failure.
   - Backend: `dotnet format backend --verify-no-changes`, `dotnet build backend -c Release`, `dotnet test backend -c Release`
   - Frontend: `bun run --cwd frontend lint`, `typecheck`, `test`, `build`
   - AI service: `ruff check`, `pytest`
   - Infrastructure: `docker compose config --quiet`, the same with `-f compose.yaml -f compose.prod.yaml`, and `shellcheck -x` on the scripts
   - Always: `node scripts/validate-setup.mjs`
2. **QA.** Ask the `qa-engineer` agent to prove each QA case of the task.
3. **Review**, both at the same time when both are needed:
   - `code-reviewer` for every code change.
   - `security-privacy-reviewer` when the change touches login, endpoints, personal data, uploads, logs, messages or infrastructure.
4. **Fix.** Check that each Blocker and Critical finding is real, fix it, and run steps 1 to 3 again for that part. After two rounds, stop and show the owner what is left.

Finish with a table: check, result, evidence. Then list Major and Minor findings that were not fixed. Say `READY` only when everything passed, and give the command `/ship-task $ARGUMENTS`. Never say READY with a check that was not run.
