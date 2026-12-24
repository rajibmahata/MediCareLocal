---
paths:
  - "ai-service/**"
---

# AI service rules

- Python 3.13 with full type hints. `ruff` for lint and format.
- Input and output are Pydantic models with `extra="forbid"`.
- No MongoDB driver in requirements. The API sends what is needed.
- Every outside call has a timeout and a fallback.
- Never log the text of a person.
- No medical advice in any answer.
