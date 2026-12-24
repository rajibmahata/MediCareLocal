---
name: start-task
description: Plans and builds one task from the backlog on its own branch.
argument-hint: <TASK-ID>
disable-model-invocation: true
---

Task: $ARGUMENTS

1. **Read.** Run `node scripts/tasks.mjs show $ARGUMENTS`. Stop if it is waiting for another task or is blocked. Read only the listed documents, and search for the QA ids in `docs/QA_TESTING_STRATEGY.md`.
2. **Check.** If `git status` shows other work, stop and ask. If the requirement is unclear or depends on an OPEN decision, ask now.
3. **Plan.** For a task that changes the data model, the API contract or a business flow, ask the `solution-architect` agent. For a smaller task, write the plan yourself. Show at most 15 lines: files, tests first, risks. **Wait for the owner to agree.**
4. **Branch.** From an up to date `main`, create `feature/<ID>-<short-name>` with `git switch -c`. Then run `node scripts/tasks.mjs start $ARGUMENTS`.
5. **Build.** Give the work to the agent named in the task, with the task id, the agreed plan and the document names. Use one engineer agent. Do not split the task between several.
6. **Check the result yourself.** Read the diff and run the tests. Do not rely on the summary of the agent.

Finish with: what was built, the real test result, what is missing, and the command `/verify-task $ARGUMENTS`.

If the same problem fails twice, stop and explain the cause instead of trying again.
