---
name: privacy-check
description: Checks the current change against the privacy rules of the project. Use when a change adds or moves personal data.
context: fork
agent: security-privacy-reviewer
---

Review `git diff main` and new files from `git status`.

List every personal field that the change adds, reads, moves or shows. For each one answer the six questions in `docs/SECURITY_PRIVACY.md` section 8, with file and line as proof.

Then run these searches in the changed files and explain every hit:
- names of fields that could hold medical information: symptom, diagnosis, reason, complaint, condition, prescription, notes
- log and exception calls that include name, phone, email, code or token
- new collections or fields that are missing from export or erasure
