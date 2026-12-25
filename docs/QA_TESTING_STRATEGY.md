# QA and Testing Strategy

## 1. How something becomes finished

1. The engineer writes tests from the QA case **before** the code.
2. CI runs format, build, unit, integration and contract checks.
3. The `qa-engineer` agent runs the QA case and pastes real output.
4. The two reviewer agents read the change.
5. The owner reads the pull request and merges.

An engineer agent does not approve its own work.

## 2. Test layers

| Layer | Tools | When |
|---|---|---|
| Unit | xUnit, Vitest, pytest | Every pull request |
| Architecture | Reference checks in xUnit | Every pull request |
| Integration | xUnit with Testcontainers, real MongoDB and RabbitMQ | Every pull request |
| Contract | `openapi.yaml` against the running API | Every pull request |
| End to end | Playwright with axe | Pull requests that touch the app, and nightly |
| Load | k6 | Before launch, and after booking changes |
| Security | Dependency audit in CI, ZAP baseline on staging | Every pull request, and before release |
| Human | Section 5 | Before each release |

**Rules**
- Never mock MongoDB in a test about booking, tenant isolation or indexes.
- Coverage: Domain and Application 80 percent lines. No gate on wiring code.
- Time comes from `TimeProvider`. No sleeping in tests.
- A flaky test is a bug. Fix it or remove it the same day, never only retry.
- Test data is invented. Phones use a fixed fake range.

## 3. QA cases

### Foundation
| ID | Given, when, then |
|---|---|
| QA-INFRA-01 | A clean clone, when the stack starts, then `docker compose up --wait` succeeds and `/health/ready` is 200. When MongoDB is stopped, then ready is 503 and live is 200 |
| QA-INFRA-02 | A change that breaks format, a layer rule or a test, when CI runs, then it fails |
| QA-INFRA-03 | An unexpected error, when the API answers, then the body has code, message and traceId and no stack trace. Logs of a full booking contain no phone, email or name |
| QA-INFRA-04 | Any write, when it succeeds, then an audit record exists with field names and no values. When the write rolls back, there is no audit record |
| QA-DATA-01 | The PIN import, when run twice, then there are no duplicates, and PIN codes without a location are reported |

### Existing app
| ID | Given, when, then |
|---|---|
| QA-MIG-01 | The app after the move, when its 115 tests, build and start are run, then all work as before |
| QA-MIG-02 | **Critical.** All screens, forms, types and saved data, when searched, then no blood group, allergy, record, symptom, note, age or gender is found. A new visitor sees empty fields, no OTP and no ticked consent |
| QA-MIG-03 | **Critical.** A booking made in one browser, when the clinic portal is open in another browser, then it appears there. No component imports dbService. A patient who opens an admin address is sent away |
| QA-MIG-04 | The production build, when searched, then 123456, 999999, 894021 and demo people are not found |

### Login
| ID | Given, when, then |
|---|---|
| QA-AUTH-01 | A phone, when the right OTP is given, then login works. Wrong 5 times, expired, reused, or a 4th send in 15 minutes: refused. Known and unknown phones get the same answer |
| QA-AUTH-02 | A clinic admin or admin with a right password and no TOTP, when logging in, then no access token is given. 5 failures lock the account for 15 minutes |
| QA-AUTH-03 | A refresh token used twice, when the second use arrives, then the whole family is ended |
| QA-AUTH-04 | **Critical.** Clinic A, when it asks for any record of clinic B by id, then 404, for every tenant endpoint. A test lists all endpoints and fails if one has no policy |

### Clinics and doctors
| ID | Given, when, then |
|---|---|
| QA-CLINIC-01 | A new clinic, when registered, then it is PENDING and not in search |
| QA-CLINIC-02 | A pending clinic, when a non-admin approves it, then refused. When rejected without a reason, then refused. When approved, then it is in search within 5 seconds |
| QA-CLINIC-03 | A map pin far from the PIN centre, when submitted, then the admin sees a warning. Longitude and latitude are stored in the right order |
| QA-CLINIC-04 | An active clinic with future bookings, when suspended, then it leaves search and the bookings are flagged |
| QA-DOC-01 | A category in use, when deleted, then refused. It can be made inactive |
| QA-DOC-02 | **Critical.** A doctor without a registration number, or with only spaces, when saved, then `REGISTRATION_NUMBER_REQUIRED`. The same number and council written differently, then no duplicate |
| QA-DOC-03 | A certificate, when a clinic or anonymous user opens its address, then refused. When an admin opens it, then an audit record exists. A program file renamed to .png is refused. The file is gone 30 days after the decision |
| QA-DOC-04 | A doctor at two clinics, when one link ends, then the other still works. A doctor sees only linked clinics |

### Search
| ID | Given, when, then |
|---|---|
| QA-SEARCH-01 | Clinics that are pending, active, suspended and out of range, when searching a PIN, then only the active one in range is returned |
| QA-SEARCH-02 | Filters, when combined, then results match all of them. "Available today" uses the India date near midnight |
| QA-SEARCH-03 | One doctor with a single 5.0 and one with forty ratings of 4.8, when ranked, then the second is first |
| QA-SEARCH-04 | An empty PIN, when searched, then the nearest areas are offered |

### Booking
| ID | Given, when, then |
|---|---|
| QA-BOOK-01 | A session of 3 hours with 15 minutes, when created, then 12 slots exist. An overlapping session at another clinic, also when both are sent at once, then only one is saved |
| QA-BOOK-02 | **Critical.** One slot, when 50 requests hold it at once, then exactly one succeeds and 49 get `SLOT_UNAVAILABLE`. Repeat 20 times. When the hold expires, another person can take it even with the sweeper switched off. A second active hold by the same person is refused |
| QA-BOOK-03 | **Critical.** A valid hold, when confirmed, then slot, booking, serial number, outbox and audit are all saved. When a failure is forced at each step, then none is saved. Wrong or expired token: refused. The same Idempotency-Key twice: one booking, same answer. 20 bookings at once in one session: serials 1 to 20 with no repeats |
| QA-BOOK-04 | A cancelled booking, when done, then the slot can be booked again and the serial is not reused. Reschedule is all or nothing |
| QA-BOOK-05 | Every status pair, when tried, then only the arrows in WORKFLOWS section 5 work |
| QA-BOOK-06 | A session with 3 bookings, when the doctor cancels it, then 3 bookings need a new time, and patient, doctor, clinic and admin each get one message. With a patient in progress the change is refused |
| QA-BOOK-07 | Open bookings at day end, when the job runs, or runs twice, then the result is as in WORKFLOWS |
| QA-BOOK-08 | A token session with a limit of 30, when 40 people ask at once, then 30 get tokens 1 to 30 |

### Notifications
| ID | Given, when, then |
|---|---|
| QA-NOTIF-01 | The queue is down, when a booking is confirmed, then the booking works and the message goes out after recovery. Two workers running: one message |
| QA-NOTIF-02 | WhatsApp fails, when sending, then SMS is sent and both attempts are stored. Without WhatsApp consent, SMS is used first. An invalid number is not retried |
| QA-NOTIF-03 | Every template, when checked, then it exists in every language with the same variables, and no message contains the specialty |

### Reviews
| ID | Given, when, then |
|---|---|
| QA-REV-01 | A booking that is not DONE, or belongs to someone else, or is already reviewed, when reviewed, then refused. Script text is shown as plain text |
| QA-REV-02 | A reply, when sent by an unrelated clinic, then refused |
| QA-REV-03 | **Critical.** Ratings 5, 5, 1, when the 1 is hidden, then the rating stays 3.67 (shown as 3.7), and the profile says 1 hidden. After 10 hides the 11th is `HIDE_LIMIT_REACHED`, also when two arrive at once. Showing one again does not give a hide back. No delete endpoint exists |

### Privacy and support
| ID | Given, when, then |
|---|---|
| QA-PRIV-01 | A first login, when finished, then a consent record has purpose, version, language and time. No box is ticked in advance |
| QA-PRIV-02 | WhatsApp consent withdrawn, when the next message is sent, then it uses SMS |
| QA-PRIV-03 | An export, when opened, then it holds all data of that person and nothing of anyone else |
| QA-PRIV-04 | An erasure, when finished, then a search of every collection finds no name, email or phone, the rating number is unchanged, and restoring an old backup followed by the erasure list gives the same result |
| QA-PRIV-05 | The breach runbook, when practised, then all steps are done in time and recorded. Human test |
| QA-SUP-01 | A ticket, when another user opens it, then 404 |

### Admin
| ID | Given, when, then |
|---|---|
| QA-ADMIN-01 | The queue, when opened, then the oldest is first and items over 48 hours are marked |
| QA-ADMIN-02 | The hold time changed to 3 minutes, when a new hold is made, then it uses 3. The change is audited |
| QA-ADMIN-03 | An admin without a permission, when calling that endpoint directly, then refused. The last root admin cannot be removed |
| QA-ADMIN-04 | The audit log, when an update or delete is tried, then no endpoint exists |

### App
| ID | Given, when, then |
|---|---|
| QA-UI-01 | Every screen, when checked by axe, then there are no serious problems. Works at 320 px, at 200 percent zoom and by keyboard |
| QA-UI-02 | PIN to confirmed booking on a phone size, when done, then it finishes with a serial number. The hold timer reaching zero gives a clear way back |
| QA-UI-03 | The clinic day screen, when In is tapped, then one tap is enough and undo works |
| QA-UI-04 | A doctor changing a session, when saving, then the number of affected patients is shown first |
| QA-PWA-01 | No network, when opened, then saved bookings are shown and booking says that it needs a connection. After logout nothing personal is left |
| QA-I18N-01 | A hardcoded text, when CI runs, then lint fails. Missing keys fail the build |
| QA-I18N-02 | A language chosen by hand, when the location changes, then the choice stays |

### AI
| ID | Given, when, then |
|---|---|
| QA-AI-01 | "Child doctor near 700091 this evening", when parsed, then filters are right. A set of 50 sentences in 3 languages reaches 90 percent |
| QA-AI-02 | "What medicine for fever", when asked, then no advice is given. The service has no database access and logs no text |
| QA-AI-03 | Analytics, when a group has fewer than 10 people, then it is not shown |

### Operations and launch
| ID | Given, when, then |
|---|---|
| QA-OPS-01 | **Critical.** The production server, when scanned from outside, then only 22, 80 and 443 answer |
| QA-OPS-02 | Last backup, when restored to an empty server, then the counts match and a booking works. Record the time |
| QA-OPS-03 | A release with a broken health check, when deployed, then the script returns to the previous version |
| QA-LAUNCH-01 | 50 users, when searching and booking for 10 minutes, then NFR-1 and NFR-2 hold and no slot is double booked |
| QA-LAUNCH-02 | Staging, when scanned, then no high or critical problem is open |
| QA-LAUNCH-03 | Section 5, when done by a person on a real phone, then every line passes |

## 4. Severity

| Level | Meaning | Action |
|---|---|---|
| Blocker | Double booking, data leak, login broken | Stop all merges |
| Critical | A main journey fails | Fix before the next release |
| Major | Wrong result with a way around it | Next batch |
| Minor | Cosmetic | Backlog |

## 5. Human check before each release

- [ ] Patient: PIN, clinic, doctor, time, OTP, serial number, message received, cancel.
- [ ] Clinic: register, rejected with reason, correct, approved, add doctor, first booking on the day screen.
- [ ] Doctor: accept invitation, set week, cancel a session with a booking, everyone is told.
- [ ] Admin: approve a clinic, verify a doctor, find both in the audit log.
- [ ] Review: visit done, review, reply, hide, rating unchanged.
- [ ] Privacy: export, withdraw, erase.
- [ ] All of the patient journey in Bengali and Hindi.
- [ ] Two phones: book on one, see it at the clinic on the other.
- [ ] One low cost Android phone on mobile data.
