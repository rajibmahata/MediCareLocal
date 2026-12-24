---
paths:
  - "backend/**"
---

# Backend rules

- Layers: Api and Worker use Application. Application uses Domain. Infrastructure implements interfaces of Application. Domain uses nothing.
- One use case in one file: command, validator, handler.
- Expected failures return a `Result` with an error code. Exceptions are for things that should never happen.
- Status changes go through methods of the entity, such as `booking.MarkWaiting()`. No public setters for status.
- Times are UTC, from `TimeProvider`. `serviceDate` is a `DateOnly` in Asia/Kolkata.
- MongoDB: always a projection for lists, always a limit, and an index for every query. GeoJSON is longitude first.
- Every write in a use case uses the session of the unit of work.
- A query that serves a patient, doctor or clinic staff has `TenantFilter`, in the same query as the id and never with an upsert. Never load a record first and compare the owner after. A record of one login, such as a support ticket, is filtered on `ICaller.Actor`. Login, public reads and slots reached with a hold token have no tenant.
- Logs use templates with ids: `LogInformation("Booking {BookingId} confirmed", id)`. Never a name, phone, email or token.
- Package versions live only in `Directory.Packages.props`.
- Test names say the rule: `Hold_WhenFiftyRequestsAtOnce_OnlyOneSucceeds`.
