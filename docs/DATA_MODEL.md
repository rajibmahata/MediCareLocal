# Data Model

MongoDB 8.0, database `medicarelocal`. Ids are ObjectId. Every document has `createdAt`, `updatedAt` (UTC) and `schemaVersion`. **P** marks personal data.

## 1. Relationships

```mermaid
erDiagram
  CLINIC ||--o{ AFFILIATION : has
  DOCTOR ||--o{ AFFILIATION : has
  CATEGORY ||--o{ DOCTOR : groups
  AFFILIATION ||--o{ SESSION : schedules
  SESSION ||--o{ SLOT : creates
  SLOT ||--o| BOOKING : holds
  PATIENT ||--o{ BOOKING : makes
  BOOKING ||--o| REVIEW : receives
  DOCTOR ||--o{ REVIEW : about
```

## 2. Collections

### clinics
`name`, `slug`, `email` P, `phone` P, `address { line1, line2, city, district, state }`, `pinCode`, `location` (GeoJSON Point, **longitude first**), `pinDistanceKm` (from the map pin to the centre of the PIN code, null when that is unknown), `serviceRadiusKm`, `openingHours[]` (`weekday` 1 to 7 from Monday, `opens`, `closes`), `languages[]`, `facilities[]`, `registrationNumber`, `status` (PENDING, ACTIVE, REJECTED, SUSPENDED, CLOSED), `statusReason`, `submittedAt` (since when it waits for a decision, or did so the last time), `decisionId`, `decision` (APPROVE, REJECT, SUSPEND, RESTORE), `decidedBy`, `decidedAt` (the latest decision of an admin), `hfrId` (null)

### doctors
`name`, `slug`, `categoryId`, `qualification`, `specialisation`, `experienceYears`, `registrationNumber`, `registrationCouncil`, `registrationKey` (council and number in upper case, without spaces and signs. A sign between two digits of the number stays, as `-`), `registrationNumberKey` (the part of the key without the council), `contactNumber` P (null), `contactPublic`, `consultationFee`, `bio`, `education[]`, `awards[]`, `links[]` (`label`, `url`), `languages[]`, `verificationStatus` (PENDING, VERIFIED, REJECTED, SUSPENDED, CLOSED), `verificationReason`, `submittedAt` (as for a clinic), `decisionId`, `decision` (APPROVE, REJECT, SUSPEND, RESTORE), `decidedBy`, `decidedAt` (the latest decision of an admin), `ratingSum`, `ratingCount`, `rankScore`, `hiddenReviewCount`, `hideActionsUsed`, `scheduleVersion` (section 4), `hprId` (null)

### affiliations
`clinicId`, `doctorId`, `status` (REQUESTED, ACTIVE, ENDED), `requestedBy` (staff user of the clinic). One document for each pair, so a clinic that asks again uses the old one

### categories
`name` (by language), `description` (by language), `parentId`, `active`, `sortOrder`, `lockVersion`

Two levels: a category with a `parentId` cannot be a parent. An inactive category is hidden from the public, together with its subcategories. A category that a doctor or a subcategory has cannot be deleted. A transaction that starts to refer to a category, such as a new doctor, first calls `ICategoryRepository.LockAsync`, which raises `lockVersion`. So a deletion at the same time collides with it.

### sessions
A block of time when a doctor sits at a clinic on one date.
`affiliationId`, `clinicId`, `doctorId`, `serviceDate` (YYYY-MM-DD), `startAt`, `endAt`, `mode` (SLOT, TOKEN), `slotMinutes`, `tokenLimit`, `status` (OPEN, CANCELLED), `cancelReason` (DAY_OFF, PATTERN_CHANGED, LINK_ENDED, BY_HAND), `changeId` (the same for all sessions that one change cancelled, for the message about it), `fromPattern` (false for a one-time session), `queueVersion` (raised by every change of the status of a booking, so that a change of the session at the same moment collides with it)

A session of a pattern is found again by its link and `startAt`, so it has no reference to a template. A session that was cancelled BY_HAND is not created again.

### sessionTemplates
Weekly pattern, one document for each line: `affiliationId`, `clinicId`, `doctorId`, `weekday` (1 to 7 from Monday), `startTime`, `endTime` (times in India, as text), `slotMinutes`, `validFrom`, `validTo`. A new pattern replaces all lines of the link. The worker creates sessions and slots 30 days ahead.

### daysOff
Days on which a doctor is not at one clinic: `affiliationId`, `clinicId`, `doctorId`, `date` (YYYY-MM-DD)

### slots
`sessionId`, `clinicId`, `doctorId`, `serviceDate`, `startAt`, `endAt`, `status` (OPEN, HELD, BOOKED, BLOCKED), `holdTokenHash`, `holdExpiresAt`, `bookingId`

A slot is free when it has not started and is OPEN, or HELD with `holdExpiresAt` in the past. `SlotFilters.FreeAt` is the one place with this rule.

### holdOwners
Who holds a slot, so that nobody holds two: `_id` = hash of the device, or of the patient when somebody is logged in, `slotId`, `holdTokenHash`, `expiresAt`. A hold of a patient has both documents. Written in the same transaction as the slot. Deleted when the hold ends.

### patients
`name` P, `email` P, `phone` P (E.164), `phoneVerifiedAt`, `locale`, `adultConfirmedAt` (no blood group, allergy or record), `status` (ACTIVE, CLOSED, ERASED). CLOSED: the consent for the account is withdrawn, and erasure follows

### bookings
`patientId`, `clinicId`, `doctorId`, `sessionId`, `slotId`, `serviceDate`, `startAt`, `serialNumber`, `bookingFor` (SELF, FAMILY), `status`, `statusHistory[]` (`status`, `at`), `slotActive` (section 3), `idempotencyKey`, `rescheduledFrom` (the booking whose place this one took, only when there is one). The names of the doctor and the clinic are not stored, so a corrected name counts for old bookings too

There is **no field for a reason, symptom, note, age or gender**. The prototype has them. Do not carry them over.

### counters
`_id` = `serial:{doctorId}:{clinicId}:{serviceDate}`, `value`. Increased inside the booking transaction.

### reviews
`bookingId`, `patientId`, `doctorId`, `clinicId`, `rating` (1 to 5), `text` P (null), `authorDisplayName` P (null), `visible`, `hiddenAt`, `hiddenBy`, `reply { text, by, at }` (null), `textRemovedAt` (null). The text, the name and the reply become null when the patient withdraws the consent `public_review`, and `textRemovedAt` then stops new replies

### staffUsers
`email` P, `passwordHash`, `role` (ROOT_ADMIN, ADMIN, CLINIC_ADMIN, FRONT_DESK, DOCTOR), `clinicId`, `doctorId`, `permissions[]`, `totpSecret` (encrypted), `totpConfirmedAt` (the second factor counts from here on), `totpLastStep` (no code works twice), `failedLogins`, `lockedUntil`, `status` (ACTIVE, SUSPENDED). The email is in lower case. `passwordHash` is empty until the invitation is accepted.

### staffLinks
`purpose` (INVITATION, PASSWORD_RESET), `staffUserId` (empty when a reset was asked for an unknown email), `expiresAt`, `usedAt`. The secret part of the link is not stored.

### refreshTokens
`userId`, `userType` (PATIENT, STAFF), `tokenHash`, `familyId`, `expiresAt`, `usedAt`, `revokedAt` (the whole family has ended). A used token stays until it expires, so that a second use is seen.

### otpChallenges
`phoneEncrypted` P, `codeHash`, `attempts`, `expiresAt`, `confirmedAt` (right code, but the profile was missing), `usedAt`. The phone is needed to create the patient, so it is encrypted and not only hashed.

### otpSendLimits
`_id` = hash of the phone, or of the staff email for a password reset or a front desk invitation, `sentAt[]`, `expiresAt`. Counts what was sent to one person in 15 minutes. A second hash of the phone counts its new bookings in 24 hours (`BookingLimit`).

### fakeMessages
What the fake sender wrote instead of sending. `channel`, `to` P, `template`, `locale`, `subject`, `text` P. A login code is in the `text`, so in production the login refuses to use the fake sender.

### verificationDocuments
`doctorId`, `storageKey`, `contentType`, `sha256`, `uploadedAt`, `deleteAfter` (empty until an admin decides). At most one for each doctor. The file lives outside the web root, encrypted, and its random name is the `storageKey`. A file without a record is left over from a crash, and the worker deletes it after an hour.

### consents
`subjectType` (PATIENT, STAFF), `subjectId`, `purpose`, `noticeVersion`, `locale`, `grantedAt`, `withdrawnAt`. A purpose is allowed while one of its records has no `withdrawnAt`.

### dataRequests
`subjectType`, `subjectId`, `type` (EXPORT, ERASE, CORRECT), `status` (RECEIVED, VERIFIED, PROCESSING, COMPLETED, REFUSED), `dueAt`, `completedAt`

### outbox
`eventId`, `type`, `payload` (ids only, no personal data), `status` (PENDING, SENT to the queue, FAILED when it is in the dead letter queue), `attempts`, `nextAttemptAt`, `leaseUntil`

### notifications
`eventId`, `recipientType`, `recipientId`, `channel`, `templateId`, `templateVersion`, `locale`, `status` (SENDING, RETRYING, SENT, DELIVERED, FAILED, SKIPPED), `skipReason`, `providerMessageId`, `fallbackAt` (when an SMS follows a WhatsApp message that is not DELIVERED), `attempts[]` (`at`, `error` as a code)

### fakeMessages
Only with the fake sender: `channel`, `to` P, `template`, `locale`, `subject` P, `text` P. Deleted after a day.

### templates
`key`, `channel`, `locale`, `version`, `subject`, `body`, `providerTemplateId`, `active`

### supportTickets
`requesterType`, `requesterId`, `subject` P, `status`, `messages[]` P

### auditLogs
`actorType` (ANONYMOUS, PATIENT, STAFF, SYSTEM), `actorId`, `action`, `entityType`, `entityId`, `changedFields[]`, `traceId`, `at`. Field names only, never values.

### pinCodes
`pinCode`, `area`, `district`, `state`, `location` (GeoJSON Point, or null). One document for each area, so a PIN code can have many.

### migrations, migrationLocks
`migrations` has one document for each migration that has run, with its id as `_id`. `migrationLocks` (`owner`, `leaseUntil`) lets one process migrate while the others wait.

### settings
One document for each setting that an admin has changed: `_id` = `booking.holdMinutes` (2 to 15, default 5), `booking.maxUpcoming` (1 to 20, default 5), `reviews.hideLimit` (0 to 10, default 10) or `app.locales` (default en, hi, bn), with `value` and `updatedBy`. A setting without a document has its default.

## 3. Indexes

| Collection | Index | Why |
|---|---|---|
| clinics | `location` 2dsphere | Nearby search |
| clinics | `status, pinCode` | PIN search |
| clinics | `slug` unique | URLs |
| clinics | `status, submittedAt, _id` | Queue of the admins |
| doctors | `registrationKey` unique | BR-1, no duplicates |
| doctors | `slug` unique | URLs |
| doctors | `verificationStatus, submittedAt, _id` | Queue of the admins |
| doctors | `categoryId, verificationStatus, rankScore desc` | Filter and rank |
| doctors | `registrationNumberKey` | Same number at another council |
| verificationDocuments | `doctorId` unique | One certificate |
| verificationDocuments | `deleteAfter` | Deletion. **Not a TTL index**, because the file must go too |
| verificationDocuments | `storageKey` | Files without a record |
| categories | `parentId` | Subcategories |
| affiliations | `clinicId, doctorId` unique | One link |
| affiliations | `doctorId, status` | Clinics of a doctor |
| sessionTemplates | `doctorId` | Overlap check and worker |
| sessionTemplates | `affiliationId` | Pattern of a link |
| daysOff | `affiliationId, date` unique | No duplicates |
| daysOff | `doctorId, date` | Overlap check and worker |
| sessions | `doctorId, startAt` | Overlap check, and sessions of a doctor |
| sessions | `doctorId, startAt` unique, where `status` is OPEN | BR-4, safety net |
| sessions | `clinicId, startAt` | Sessions of a clinic |
| sessions | `changeId`, where it exists | Message about a schedule change |
| slots | `doctorId, startAt` unique, where `status` is OPEN, HELD or BOOKED | BR-4, safety net across clinics |
| slots | `doctorId, clinicId, startAt`, where `status` is OPEN or HELD | Free times and next free time |
| slots | `sessionId, startAt` | Calendar |
| slots | `status, holdExpiresAt` | Sweeper. **Not a TTL index** |
| holdOwners | `holdTokenHash` | Release |
| holdOwners | `expiresAt` TTL | These may be deleted |
| bookings | `slotId` unique, where `slotActive` is true | BR-3, safety net |
| bookings | `patientId, startAt desc, _id desc` | My bookings, and upcoming ones |
| bookings | `clinicId, serviceDate, serialNumber` | Bookings of a clinic |
| bookings | `doctorId, clinicId, serviceDate, serialNumber` unique | Serial numbers, and the queue of a session |
| bookings | `status, serviceDate` | Day end |
| bookings | `patientId, idempotencyKey` unique | Safe retry |
| reviews | `bookingId` unique | BR-6 |
| reviews | `doctorId, visible, createdAt desc, _id desc` | Public list |
| reviews | `doctorId, createdAt desc, _id desc` and `clinicId, createdAt desc, _id desc` | Lists of the doctor and the clinic, also with hidden reviews |
| reviews | `patientId` | Withdrawal of the consent, export and erasure |
| patients | `phone` unique, where `status` is ACTIVE | Login |
| consents | `subjectId, subjectType, purpose, grantedAt desc` | Latest answer |
| consents | `subjectId, subjectType, purpose, noticeVersion, locale` unique, where `withdrawnAt` is null | No double consent |
| staffUsers | `email` unique | Login |
| staffUsers | `role` | First root admin |
| staffUsers | `doctorId` | Login of a doctor |
| staffLinks | `staffUserId` | End older links |
| staffLinks | `expiresAt` TTL | These may be deleted |
| otpChallenges | `expiresAt` TTL, 5 minutes later | These may be deleted |
| otpSendLimits | `expiresAt` TTL | These may be deleted |
| fakeMessages | `createdAt` TTL, 1 day | These may be deleted |
| refreshTokens | `tokenHash` unique | Refresh |
| refreshTokens | `familyId` | End one session |
| refreshTokens | `userId` | End all sessions |
| refreshTokens | `expiresAt` TTL | These may be deleted |
| outbox | `status, nextAttemptAt` | Worker |
| notifications | `eventId, recipientId, channel` unique | No double sending |
| notifications | `providerMessageId` | Delivery reports |
| notifications | `fallbackAt` | WhatsApp messages that did not arrive |
| fakeMessages | `createdAt`, deletes after a day | Retention |
| auditLogs | `entityType, entityId, at desc` | Viewer |
| pinCodes | `pinCode, area, district` unique | Lookup, and no duplicates when the import runs again |
| pinCodes | text on `area, district` | Words inside the name of an area or district |
| pinCodes | `area, pinCode`, where capitals and accents do not count | Names that start with a text |

The collection `doctors` also has a validator that refuses a document without a registration number, council or key, because a unique index accepts one document without a value (BR-1).

`bookings.slotActive` is a boolean kept in step with the status. It is true for CONFIRMED, WAITING, IN_PROGRESS and DONE, and false otherwise, so the index and the queries share one definition of an active booking.

Indexes are created by a migration step in code at startup, with a version record. Never by hand. The API and the worker take work only after the migrations are done, and stop when one fails. To add one, write a class that implements `IMigration`.

## 4. Overlap check (BR-4)

The unique index stops two slots with the same start. It does not stop 6:00 to 6:30 overlapping 6:15 to 6:45. So every change of a schedule is a transaction that:
1. raises the `scheduleVersion` field on the doctor document, which makes two parallel changes conflict,
2. reads the weekly patterns, days off and OPEN sessions of that doctor at all clinics,
3. stops with `SCHEDULE_OVERLAP` if the new session or pattern overlaps one of them. A session that a pattern will have later counts too, although it does not exist yet.

All reads of the transaction see the same moment, so step 1 may also come after them. A change since that moment makes the transaction run again. `DoctorSchedule` in the Domain layer holds the rules, and `IScheduleRepository.LockAsync` does step 1.

Everything that cancels or blocks sessions must do step 1 too. `ScheduleChanges.CancelWithBookingsAsync` then cancels sessions together with their bookings. Otherwise a session that is created at the same moment stays open.

## 5. Retention defaults

Confirm these with a lawyer before launch.

| Data | Kept for |
|---|---|
| Certificate image | 30 days after the decision. The worker looks every hour. Without a decision there is no end yet, see PRIV-02 |
| OTP challenge | 10 minutes |
| Bookings | 24 months, then made anonymous |
| Sessions and slots without a booking | Not decided. PRIV-02 deletes them |
| Patient with no activity | 24 months, with a warning 48 hours before erasure |
| Consent records and data requests | Kept after erasure as proof, with ids only. The lawyer sets the period |
| Notification records | 12 months |
| Messages of the fake sender | 1 day |
| Audit and access logs | At least 12 months |
| Backups | 7 daily, 4 weekly |

## 6. PIN code data

The worker command `import-pin-codes <file>` imports the India Post directory. `DEPLOYMENT.md` says how to run it.

- An area is a post office, without the kind of office: `Salt Lake S.O` is stored as `Salt Lake`.
- A location that is missing, is not a decimal number or is outside India is stored as null. A location that is inside India but wrong is not noticed. For the launch area, check the centres by hand.
- A PIN code is reported when none of its areas has a location. The report has the columns of the directory, so it can be filled in and imported.
- Running it again writes only what is new or different. It never deletes an area, and a line without a location never removes a stored one. A location in the directory does replace a stored one, so import your corrections last.

## 7. Starting categories

The migration `2026-12-24-starter-categories` adds ten categories in English, Hindi and Bengali to a new database. It runs once, so later changes by an admin stay.
