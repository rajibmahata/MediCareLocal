---
name: api-contract
description: Steps and rules for adding or changing an HTTP endpoint so that the contract, backend, frontend types and tests stay together. Load before changing openapi.yaml, a controller or the API client.
---

# API contract

Order: contract, test, backend, generated types, frontend.

1. Search `docs/api/openapi.yaml` for the path. Do not read the whole file.
2. Change the contract. Every operation has `operationId`, `x-policy`, and all error responses. A new error code goes into `ErrorCode`.
3. Check it: `pipx run openapi-spec-validator docs/api/openapi.yaml`.
4. Write the integration test through HTTP, including no login and wrong role. For every policy except the admin ones, add a `TenantCase` to `TenantCases.All`: it checks another clinic, doctor, patient or login, and the build fails without it.
5. Write the endpoint. The policy name is the same as `x-policy`, the route name is the `operationId` (`[HttpPost(Name = "requestOtp")]`), and every status has a `[ProducesResponseType]`. Then remove its line from `docs/api/not-built-yet.txt`. The contract check (`ContractTests`) compares all of this with `openapi.yaml`, on every pull request.
6. Generate the types again: `bun run --cwd frontend api:types`.

## Rules

- `clinicId`, `doctorId` and `patientId` of the caller come from the token. If one is in the path, it is still checked against the token.
- A record of another tenant gives 404.
- Requests refuse unknown fields where the schema says `additionalProperties: false`. This keeps notes about health out of a booking.
- Public answers have their own response classes. Never return a domain object.

| Status | Use |
|---|---|
| 400 | The request cannot be read, or an OTP is wrong |
| 401 | No valid login |
| 403 | Logged in, but this role may never do this |
| 404 | Not there, or belongs to someone else |
| 409 | Conflict with the current state: slot taken, status, limit |
| 410 | The hold has expired |
| 422 | A field is not valid. Fill `fields` |
| 429 | Too many requests, with `Retry-After` |

## Changes that break others

Removing or renaming a field, a new required request field, and a narrower value list all break an installed PWA that has not updated yet. Add the new field, move the frontend, then remove the old one in a later release.
