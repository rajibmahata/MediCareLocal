---
name: ship-task
description: Commits a verified task and opens a pull request. Never merges.
argument-hint: <TASK-ID>
disable-model-invocation: true
---

Task: $ARGUMENTS

1. `/verify-task $ARGUMENTS` must have ended with READY in this session, with no change since. If not, stop and say so.
2. Check `git diff` for secrets, debug code and files that do not belong to the task.
3. Update documents that the change made wrong.
4. Run `node scripts/tasks.mjs done $ARGUMENTS`.
5. Commit with Conventional Commits and the task id, such as `feat(booking): hold slot atomically (BOOK-02)`.
6. Push the task branch and open a pull request with `gh pr create`. If `gh` is missing, give the owner the text and the link.

Pull request text:
- What changed, in two or three sentences.
- QA cases, each with the name of the test that proves it.
- How to try it by hand.
- PROPOSED decisions it depends on, known gaps, and text that needs a native reader.

**Do not merge and do not deploy.** The owner does both. Then suggest `/clear` and `/next-task`.
