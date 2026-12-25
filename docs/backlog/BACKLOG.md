# Backlog

Generated from `tasks.json` by `node scripts/tasks.mjs render`. Do not edit.

## Phase 1

| ID | Task | Agent | Needs | QA | Status |
|---|---|---|---|---|---|
| INFRA-01 | Create backend solution | backend-engineer | - | QA-INFRA-01 | Done |
| INFRA-02 | Move the existing app to frontend/ | frontend-engineer | - | QA-INFRA-02, QA-MIG-01 | Done |
| INFRA-03 | Run the full local stack | devops-engineer | INFRA-01, INFRA-02 | QA-INFRA-01 | Done |
| INFRA-04 | Make CI pass on the real projects | devops-engineer | INFRA-01, INFRA-02 | QA-INFRA-02 | Done |
| INFRA-05 | Errors, logs, audit and transactions | backend-engineer | INFRA-03 | QA-INFRA-03, QA-INFRA-04 | Done |
| DATA-01 | Import PIN codes and starting categories | backend-engineer | INFRA-05 | QA-DATA-01 | Done |
| AUTH-01 | Patient login with OTP | backend-engineer | INFRA-05 | QA-AUTH-01 | Done |
| AUTH-02 | Staff login with second factor and invitations | backend-engineer | INFRA-05 | QA-AUTH-02 | Done |
| AUTH-03 | Refresh tokens and logout | backend-engineer | AUTH-01, AUTH-02 | QA-AUTH-03 | Done |
| AUTH-04 | Policies and tenant isolation | backend-engineer | AUTH-02 | QA-AUTH-04 | Done |
| CLINIC-01 | Clinic registration and profile | backend-engineer | AUTH-04, DATA-01 | QA-CLINIC-01, QA-CLINIC-03 | Done |
| CLINIC-02 | Clinic approval, suspension and admin creation | backend-engineer | CLINIC-01 | QA-CLINIC-02 | Done |
| DOC-01 | Doctor categories | backend-engineer | AUTH-04, DATA-01 | QA-DOC-01 | Done |
| DOC-02 | Add doctor and link to clinics | backend-engineer | CLINIC-01, DOC-01 | QA-DOC-02, QA-DOC-04 | Done |
| DOC-03 | Certificate upload and verification | backend-engineer | DOC-02 | QA-DOC-03 | Done |
| SEARCH-01 | Search by PIN, area or location | backend-engineer | CLINIC-02, DOC-03 | QA-SEARCH-01, QA-SEARCH-04 | Done |
| SEARCH-02 | Filters and ranking | backend-engineer | SEARCH-01, BOOK-01 | QA-SEARCH-02, QA-SEARCH-03 | Done |
| BOOK-01 | Weekly pattern, sessions and slots | backend-engineer | DOC-02 | QA-BOOK-01 | Done |
| BOOK-02 | Hold a slot | backend-engineer | BOOK-01, AUTH-01 | QA-BOOK-02 | Done |
| BOOK-03 | Confirm a booking with serial number | backend-engineer | BOOK-02 | QA-BOOK-03 | Done |
| BOOK-04 | Cancel and reschedule | backend-engineer | BOOK-03 | QA-BOOK-04 | Done |
| BOOK-05 | Day queue and day end job | backend-engineer | BOOK-03 | QA-BOOK-05, QA-BOOK-07 | Done |
| BOOK-06 | Doctor changes a session | backend-engineer | BOOK-04 | QA-BOOK-06 | Done |
| BOOK-07 | Suspension flags future bookings | backend-engineer | BOOK-06, CLINIC-02 | QA-CLINIC-04 | To do |
| NOTIF-01 | Outbox publisher and consumer | backend-engineer | INFRA-05 | QA-NOTIF-01 | Done |
| NOTIF-02 | Channels, consent and fallback | backend-engineer | NOTIF-01, BOOK-03, PRIV-01 | QA-NOTIF-02 | Done |
| NOTIF-03 | Templates and reminders | backend-engineer | NOTIF-02, BOOK-06 | QA-NOTIF-03 | To do |
| REV-01 | Submit a review | backend-engineer | BOOK-05 | QA-REV-01 | Done |
| REV-02 | Reply, hide and show | backend-engineer | REV-01 | QA-REV-02, QA-REV-03 | Done |
| PRIV-01 | Consent records | backend-engineer | AUTH-01 | QA-PRIV-01, QA-PRIV-02 | Done |
| PRIV-02 | Export and erasure | backend-engineer | PRIV-01, REV-01, NOTIF-01 | QA-PRIV-03, QA-PRIV-04 | To do |
| PRIV-03 | Practise the breach runbook | security-privacy-reviewer | OPS-01 | QA-PRIV-05 | To do |
| ADMIN-01 | Admin queues, settings and admins | backend-engineer | CLINIC-02, DOC-03 | QA-ADMIN-01, QA-ADMIN-02, QA-ADMIN-03 | Done |
| ADMIN-02 | Audit search and failed messages | backend-engineer | ADMIN-01, NOTIF-02 | QA-ADMIN-04 | To do |
| MIG-01 | Remove medical data and demo shortcuts | frontend-engineer | INFRA-02 | QA-MIG-02 | Done |
| MIG-02 | Data layer that can use the real API | frontend-engineer | MIG-01, AUTH-03 | QA-MIG-03 | Done |
| MIG-03 | Delete the Express server and browser database | frontend-engineer | UI-03, UI-04, UI-05, UI-06, UI-07 | QA-MIG-04 | To do |
| UI-01 | Shared components and languages | frontend-engineer | MIG-01 | QA-UI-01, QA-I18N-01, QA-I18N-02 | Done |
| UI-02 | Connect patient search, clinic and doctor screens | frontend-engineer | UI-01, MIG-02, SEARCH-02 | QA-UI-01 | Done |
| UI-03 | Connect booking, my bookings and review screens | frontend-engineer | UI-02, BOOK-04, REV-01, AUTH-03 | QA-UI-02 | To do |
| UI-04 | Connect the clinic portal | frontend-engineer | UI-01, MIG-02, BOOK-05, DOC-03, REV-02, AUTH-03 | QA-UI-03 | To do |
| UI-05 | Connect the doctor portal | frontend-engineer | UI-01, MIG-02, BOOK-06, REV-02, AUTH-03 | QA-UI-04 | To do |
| UI-06 | Connect the admin portal | frontend-engineer | UI-01, MIG-02, ADMIN-02, AUTH-03 | QA-ADMIN-01, QA-ADMIN-03 | To do |
| UI-07 | Privacy screens and PWA | frontend-engineer | UI-03, PRIV-02 | QA-PWA-01 | To do |
| OPS-01 | Prepare the server and first deployment | devops-engineer | INFRA-04 | QA-OPS-01, QA-OPS-03 | To do |
| OPS-02 | Backup, restore and monitoring | devops-engineer | OPS-01 | QA-OPS-02 | To do |
| LAUNCH-01 | Load test | qa-engineer | UI-03, OPS-01 | QA-LAUNCH-01 | To do |
| LAUNCH-02 | Security check | security-privacy-reviewer | MIG-03, OPS-01 | QA-LAUNCH-02 | To do |
| LAUNCH-03 | Human check and go live | qa-engineer | LAUNCH-01, LAUNCH-02, OPS-02, PRIV-03, BOOK-07, NOTIF-03 | QA-LAUNCH-03 | To do |

## Phase 2

| ID | Task | Agent | Needs | QA | Status |
|---|---|---|---|---|---|
| BOOK-08 | Token queue mode and walk-in tokens | backend-engineer | BOOK-05 | QA-BOOK-08 | To do |
| SUP-01 | Support tickets | backend-engineer | AUTH-04, NOTIF-03 | QA-SUP-01 | To do |
| UI-08 | Support screens | frontend-engineer | UI-06, UI-03, SUP-01 | QA-SUP-01 | To do |

## Phase 3

| ID | Task | Agent | Needs | QA | Status |
|---|---|---|---|---|---|
| AI-01 | AI service with sentence to filters | ai-engineer | SEARCH-02 | QA-AI-01, QA-AI-02 | To do |
| AI-02 | Anonymous analytics | ai-engineer | AI-01, ADMIN-02 | QA-AI-03 | To do |

## Acceptance criteria

### INFRA-01: Create backend solution

- [x] Solution and projects match APPLICATION_STRUCTURE.md on .NET 10, with nullable on and warnings as errors
- [x] Architecture test proves the layer directions
- [x] /health/live and /health/ready exist, and ready checks MongoDB and RabbitMQ
- [x] Worker connects, and dotnet MediCareLocal.Worker.dll --health returns 0 only when it is ready

### INFRA-02: Move the existing app to frontend/

- [x] Moved with git mv, so that history stays, and all 115 existing tests still pass
- [x] Express server and browser database still run as the demo, and nothing else changes for the person
- [x] Scripts lint (ESLint), typecheck, test, build, e2e and api:types exist. TypeScript is strict
- [x] Known problems from bun audit are fixed: no high or critical
- [x] API types are generated from docs/api/openapi.yaml

### INFRA-03: Run the full local stack

- [x] docker compose up -d --build --wait works from a clean clone with .env.example copied
- [x] MongoDB starts as replica set rs0 and a transaction works
- [x] Only development ports are open, and only on 127.0.0.1
- [x] Data survives docker compose down and up

### INFRA-04: Make CI pass on the real projects

- [x] Backend, frontend and setup jobs run and pass on a pull request
- [x] A broken format, layer rule or test makes CI fail, shown with a test branch
- [x] Contract check compares the running API with openapi.yaml

### INFRA-05: Errors, logs, audit and transactions

- [x] One error shape with code, message and traceId
- [x] JSON logs with a filter that removes personal fields
- [x] Unit of work that saves changes, audit and outbox in one transaction
- [x] Index and data migrations run once at startup and are recorded
- [x] Rate limiting middleware with named policies

### DATA-01: Import PIN codes and starting categories

- [x] Command imports the India Post file and can be run again safely
- [x] PIN codes without a location are listed in a report
- [x] Starter doctor categories exist in English, Hindi and Bengali

### AUTH-01: Patient login with OTP

- [x] Limits from SECURITY_PRIVACY.md section 6 are enforced
- [x] First login needs name, email, adult confirmation and consent
- [x] The code is stored only as a hash
- [x] Outside production the code goes to the fake sender

### AUTH-02: Staff login with second factor and invitations

- [x] Email and password, TOTP for admin roles and clinic admin
- [x] Invitation link works once and ends after 72 hours
- [x] Password reset gives the same answer for unknown emails
- [x] Seed command creates the first root admin

### AUTH-03: Refresh tokens and logout

- [x] Rotation, reuse detection, HttpOnly cookie
- [x] Logout and logout everywhere
- [x] Suspending a user ends sessions within 15 minutes
- [x] Refresh tokens of a CLOSED patient are revoked at the withdrawal, and a refresh is refused

### AUTH-04: Policies and tenant isolation

- [x] Default policy denies
- [x] Tenant filter lives in the repository layer and reads the token
- [x] A shared test helper checks every tenant endpoint with a second clinic
- [x] A test fails when any endpoint has no policy

### CLINIC-01: Clinic registration and profile

- [x] Fields from FR-CLN-1, status PENDING
- [x] Distance between map pin and PIN centre is calculated and flagged above 10 km
- [x] Resubmit after rejection
- [x] Own profile, hours and radius can be edited
- [x] The owner of a clinic can give and withdraw the consent staff_account, and the withdrawal ends the listing, instead of the 409 of SetConsentHandler
- [x] A clinic admin can invite the front desk

### CLINIC-02: Clinic approval, suspension and admin creation

- [x] All arrows of WORKFLOWS section 1 and no others
- [x] Reject and suspend need a reason
- [x] Admin can create a clinic and invite its owner
- [x] Events are saved in the outbox, also CLINIC_SUBMITTED when a clinic registers or sends itself again
- [x] Approval is refused until the owner has opened the invitation, because anyone can type an email at the registration
- [x] An invitation that nobody accepted does not block its email for ever

### DOC-01: Doctor categories

- [x] Two level tree with name and description by language
- [x] Admin only changes, public read
- [x] A used category cannot be deleted

### DOC-02: Add doctor and link to clinics

- [x] BR-1 in the domain, the validator and the unique index
- [x] An existing registration creates a link request, without showing private data to the clinic
- [x] Doctor accepts or refuses links
- [x] Doctor sees all linked clinics
- [x] A doctor can give and withdraw the consent staff_account, and the withdrawal ends the listing, instead of the 409 of StaffConsent

### DOC-03: Certificate upload and verification

- [x] Type checked by content, 5 MB limit, encrypted, random name
- [x] Admin only view, with an audit record
- [x] Verify or reject with reason
- [x] Deleted 30 days after the decision
- [x] Changing the registration number returns the doctor to PENDING
- [x] Verification is refused until the doctor has given the consent staff_account (D-20)
- [x] The admin sees other doctors with the same registration number, because a clinic can write the name of a council in another way

### SEARCH-01: Search by PIN, area or location

- [x] Only ACTIVE clinics and VERIFIED doctors
- [x] Distance and doctor count for each clinic
- [x] Empty result returns the nearest areas
- [x] explain() shows that an index is used
- [x] An approved clinic is found within 5 seconds, and a suspended or closed one is gone (rest of QA-CLINIC-02)

### SEARCH-02: Filters and ranking

- [x] Filters of FR-SRC-4 for Phase 1: specialty, availability, rating, fee. Add categoryId, available, maxFee and minRating to searchClinics, and nextFreeAt to ClinicCard
- [x] Public pages of a clinic and a doctor, and the free slots of a doctor (FR-SRC-3): getPublicClinic, getPublicDoctor, listFreeSlots
- [x] Ranking formula BR-9, stored in rankScore
- [x] Next free time for each doctor, using the India date

### BOOK-01: Weekly pattern, sessions and slots

- [x] Pattern for each clinic, days off, one-time sessions
- [x] Worker creates 30 days ahead and can run twice safely
- [x] Overlap across clinics is refused, also for parallel requests
- [x] The mode field exists, and only SLOT is accepted

### BOOK-02: Hold a slot

- [x] One conditional atomic update
- [x] An expired hold can be taken without the sweeper
- [x] The token is returned once and stored as a hash
- [x] One active hold for a person, with rate limit
- [x] Release endpoint and sweeper
- [x] A hold of a patient who is not ACTIVE is refused

### BOOK-03: Confirm a booking with serial number

- [x] Slot, counter, booking, outbox and audit in one transaction
- [x] Idempotency-Key is required
- [x] Transient transaction errors are retried
- [x] The hold owner is removed in the same transaction, so the patient can hold another slot
- [x] Refused when the doctor, clinic or link is no longer visible since the hold
- [x] My bookings list
- [x] A booking of a patient who is not ACTIVE is refused, and withdrawing the consent account_booking cancels future bookings in the same transaction

### BOOK-04: Cancel and reschedule

- [x] Cancel frees the slot in the same transaction
- [x] Reschedule needs a hold on the new slot and is all or nothing
- [x] A signed link from a message opens the booking after an OTP
- [x] A limit stops one phone from booking and cancelling again and again, because each time sends paid messages to the clinic

### BOOK-05: Day queue and day end job

- [x] Queue for one session, sorted by time and serial number
- [x] Only allowed status changes, with undo for 10 seconds
- [x] Day end job uses the India date and can run twice
- [x] queueVersion of the session (booking-integrity skill) is raised by every status change, also in BookingCancellation of BOOK-03

### BOOK-06: Doctor changes a session

- [x] Preview gives the number of affected bookings
- [x] Change, slots, bookings and events in one transaction
- [x] Refused while a patient is waiting or in progress
- [x] A session that is cancelled here gets the cancelReason BY_HAND, so that the worker does not create it again
- [x] A new weekly pattern or a day off can cancel sessions with bookings and flags them, instead of the SESSION_IN_USE of BOOK-01

### BOOK-07: Suspension flags future bookings

- [ ] Suspending a clinic or doctor blocks open slots and flags bookings, and so does closing a clinic or doctor by withdrawing the consent, and ending the link between a doctor and a clinic
- [ ] It raises scheduleVersion of each doctor first, so that no session is created at the same moment
- [ ] Patients are told

### BOOK-08: Token queue mode and walk-in tokens

- [ ] D-01 is confirmed by the owner before starting
- [ ] TOKEN sessions with a limit, no slots
- [ ] Tokens given by one conditional atomic update
- [ ] Front desk can give a walk-in token with name and phone only
- [ ] Estimated wait shown as a range

### NOTIF-01: Outbox publisher and consumer

- [x] Lease based reading, safe with two workers
- [x] Publisher confirms are on, consumers acknowledge after saving
- [x] Retry delays and dead letter queue
- [x] Fake sender is the default outside production

### NOTIF-02: Channels, consent and fallback

- [x] WhatsApp, SMS and email senders for the provider in D-11
- [x] Fallback rules of section 1
- [x] Delivery webhook with signature check
- [x] If D-11 is still open, build against the fake sender and say so
- [x] Every planner for patients asks PhoneChannel, proven again by QA-PRIV-02

### NOTIF-03: Templates and reminders

- [ ] All events of section 2 in three languages, with versions
- [ ] Missing variable fails a test, not a message
- [ ] Reminder the evening before, inside allowed hours

### REV-01: Submit a review

- [x] Own DONE booking, once, within 30 days
- [x] The review link (REVIEW_REQUEST) is sent for every way to DONE: the tap, the correction of a no-show and the day end. It waits until the 10 seconds to undo are over, and is not sent when the booking is no longer DONE
- [x] Rating totals and rankScore change in the same transaction
- [x] Public name is first name and last initial
- [x] Withdrawing the consent public_review removes the text and keeps the rating, in SetConsentHandler

### REV-02: Reply, hide and show

- [x] Limit enforced by a conditional atomic update on the doctor
- [x] Rating does not change on hide
- [x] Profile returns the hidden count
- [x] No delete endpoint
- [x] The public list, GET /public/doctors/{slug}/reviews, shows only visible reviews of a visible doctor, and the reply

### PRIV-01: Consent records

- [x] Purposes of section 3, versioned notices by language
- [x] Withdraw works at once and starts the right effect

### PRIV-02: Export and erasure

- [ ] OTP again before a request
- [ ] ERASE requests that a withdrawal of account_booking created are carried out too
- [ ] A test fails when a new personal field is missing from export or erasure
- [ ] Erasure list can be applied after a restore
- [ ] Retention jobs of DATA_MODEL section 5
- [ ] Slots and sessions that are over or cancelled and never had a booking are deleted, after a period that the owner sets
- [ ] sessionTemplates and daysOff of a doctor are part of export and erasure
- [ ] A period, set by the owner and the lawyer, after which closed clinics, registrations and invitations that nobody accepted are erased, also the certificate of a doctor about whom no admin ever decided

### PRIV-03: Practise the breach runbook

- [ ] Names are filled by the owner
- [ ] One practice is recorded with times

### SUP-01: Support tickets

- [ ] Create, reply, close, own tickets only
- [ ] Included in export and erasure

### ADMIN-01: Admin queues, settings and admins

- [x] Queue with age
- [x] The queue shows which clinics cannot be approved yet, because their owner has not opened the invitation or accepted the notice
- [x] Settings with limits, read by the features
- [x] Admins with permissions, last root admin protected

### ADMIN-02: Audit search and failed messages

- [ ] Filter by actor, entity and date with cursor paging
- [ ] Failed messages can be sent again
- [ ] The log says which permission of an admin was given or taken away, not only that the list changed
- [ ] Admins can list and search clinics and doctors in every status (screen A3). No endpoint does that yet

### MIG-01: Remove medical data and demo shortcuts

- [x] Every line of EXISTING_APP.md section 4 is done
- [x] Specialty helper follows D-14
- [x] Demo tools and demo people are only in a demo build, marked on the screen as a demo
- [x] One product name, read from configuration

### MIG-02: Data layer that can use the real API

- [x] Screens call feature hooks, never dbService
- [x] Hooks use the .NET API. The demo data stays behind the same interface until MIG-03
- [x] Router with real addresses, and role guards from the login
- [x] Session handling: token in memory, refresh, logout

### MIG-03: Delete the Express server and browser database

- [ ] A Playwright test on the local stack: a booking made in one browser appears in the clinic portal in another browser. This is the part of QA-MIG-03 that MIG-02 could not test, because the booking API did not exist
- [ ] server.ts, src/server, db.ts, seedData.ts, authService.ts demo users and unused packages are gone
- [ ] No test code or demo login is left in the production build
- [ ] Old browser databases of people are deleted at start

### UI-01: Shared components and languages

- [x] Components of section 5 with all states, on one preview page
- [x] All text of the existing screens uses translation keys, in English, Hindi and Bengali, with a switch that is remembered
- [x] Tokens replace fixed colours in shared components

### UI-02: Connect patient search, clinic and doctor screens

- [x] Screens P1 to P4 with all states
- [x] Location refused still works by PIN
- [x] Filters are kept in the address, but never the location of the person. A location is sent with at most 3 decimals
- [x] The area that a name was matched with is shown (matchedArea)

### UI-03: Connect booking, my bookings and review screens

- [ ] Screens P5 to P8
- [ ] Hold timer uses the server time
- [ ] Time taken and hold expired both offer the next times
- [ ] Playwright test from PIN to serial number
- [ ] The link of a message, /bookings#token=..., opens the booking after the login (getBookingByLink)
- [ ] The review link /bookings?review={bookingId} opens the review form after the login
- [ ] The review form shows the notice of public_review and saves the consent before the review, and a review without a name shows a translated text instead

### UI-04: Connect the clinic portal

- [ ] Screens C1 to C7
- [ ] The reviews screen uses GET /reviews, warns against names of patients and medical details in a reply, and offers no reply when canReply is false
- [ ] Day screen refreshes at least every 15 seconds and shows when it is out of date
- [ ] In for a patient who was not marked as waiting: the API needs WAITING before IN_PROGRESS, so decide how one tap does both and how undo works then

### UI-05: Connect the doctor portal

- [ ] Screens D1 to D5, with DoctorPortal.tsx split into parts
- [ ] The reviews screen uses GET /reviews, warns against names of patients and medical details in a reply, and offers no reply when canReply is false
- [ ] Affected patients shown before saving
- [ ] Calendar file for the calendar of the doctor
- [ ] After the first login the doctor is asked for the consent staff_account, and link requests of clinics can be accepted and refused

### UI-06: Connect the admin portal

- [ ] Screens A1 to A6 and A8
- [ ] Data requests part of A7. Support comes with SUP-01
- [ ] The language picker of all portals offers only the languages of GET /public/settings

### UI-07: Privacy screens and PWA

- [ ] Screen P9
- [ ] Install, offline and update behaviour of section 6
- [ ] Logout clears personal data on the device

### UI-08: Support screens

- [ ] Screen P10 and the support part of A7

### OPS-01: Prepare the server and first deployment

- [ ] The owner approves before anything touches the server
- [ ] Certificate, deploy and return to previous version all work
- [ ] Port scan from outside shows 22, 80 and 443 only

### OPS-02: Backup, restore and monitoring

- [ ] Nightly encrypted backup outside the server
- [ ] Restore practised and timed
- [ ] Alert for service down, disk over 80 percent, failed backup and dead letters

### AI-01: AI service with sentence to filters

- [ ] Returns filters only, checked by a schema
- [ ] Falls back to normal search when slow or down
- [ ] Test set of 50 sentences in the repo

### AI-02: Anonymous analytics

- [ ] Totals made by the API, no personal rows
- [ ] Groups under 10 are hidden

### LAUNCH-01: Load test

- [ ] k6 script in the repo and results recorded
- [ ] No double booking under load

### LAUNCH-02: Security check

- [ ] ZAP baseline on staging
- [ ] Every line of SECURITY_PRIVACY section 7 has a passing test
- [ ] The owner has decided on a limit for slots held from one address (section Abuse)
- [ ] The owner has decided if the Nginx access log masks the doctor in the address of a doctor page (section Logs)

### LAUNCH-03: Human check and go live

- [ ] Section 5 of the QA document is done by a person
- [ ] Owner checklist is complete
- [ ] The owner says go
