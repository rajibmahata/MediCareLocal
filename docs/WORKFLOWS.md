# Business Workflows

Every state change below is written once, in the Domain layer. A change that is not drawn here is not allowed and returns `INVALID_STATE_CHANGE`.

## 1. Clinic onboarding

```mermaid
stateDiagram-v2
  [*] --> PENDING: registers, or admin creates
  PENDING --> ACTIVE: admin approves
  PENDING --> REJECTED: admin rejects with reason
  REJECTED --> PENDING: clinic corrects and resubmits
  ACTIVE --> SUSPENDED: admin suspends with reason
  SUSPENDED --> ACTIVE: admin restores
  PENDING --> CLOSED: clinic withdraws consent
  ACTIVE --> CLOSED: clinic withdraws consent
  REJECTED --> CLOSED: clinic withdraws consent
  SUSPENDED --> CLOSED: clinic withdraws consent
  CLOSED --> PENDING: clinic gives consent again
```

1. The clinic fills in name, email, phone, address and PIN, moves the map pin, and accepts the privacy notice.
2. The email and phone are confirmed.
3. An admin checks address against PIN, contact details and duplicates. Target: 48 hours. The queue shows the longest wait first and marks what is older. It also shows what cannot be approved yet, and why. A clinic or doctor that comes back waits from then on.
4. The clinic is told the result. A rejection says what to fix.
5. Only an ACTIVE clinic appears in search.

- The email is confirmed by the link of the invitation: without it there is no login. The phone has no code of its own, so the admin checks it in step 3.
- The admin sees a warning when the map pin is more than 10 km from the centre of the PIN code, or when we do not know that centre. The centre is the median of the areas of the PIN code.
- The clinic can change its name and PIN code only while it is PENDING or REJECTED. After that, a new map pin must be within 10 km of the centre of the PIN code (decision D-19). Everything else can change until it is CLOSED, and is public at once when the clinic is ACTIVE.
- Only an ACTIVE clinic can invite the front desk, because an invited email cannot register a clinic of its own.
- An admin can approve only after the owner has opened the invitation and given the consent `staff_account`. Before that the answer is `OWNER_NOT_CONFIRMED`, because anyone can type an email at the registration. A clinic that an admin creates has no consent yet: the owner gives it after the first login (decision D-21).
- An invitation to a clinic that nobody accepted within 72 hours gives its email back at the next invitation, unless a link for a new password is still open. The clinic of the old invitation stays, and cannot be approved. The email of a clinic that an admin created is given back to an admin only. Its owner can still ask for a new password link after the 72 hours.
- The staff of a suspended clinic can still log in, so the owner can read the reason, correct details or withdraw the consent.
- CLOSED is decision D-18. An old reason stays visible after a clinic comes back, so a suspended clinic cannot hide it.

**Example.** Sen Clinic in 700091 registers at 9 pm. The admin sees that the map pin is 14 km from the PIN centre and rejects with the reason "Map location does not match PIN". Dr Sen moves the pin and resubmits. It is approved the next morning.

## 2. Doctor onboarding

```mermaid
stateDiagram-v2
  [*] --> PENDING: clinic adds doctor with registration number
  PENDING --> VERIFIED: admin checks certificate
  PENDING --> REJECTED: mismatch, with reason
  REJECTED --> PENDING: corrected, or new certificate
  VERIFIED --> PENDING: name or registration changed
  VERIFIED --> SUSPENDED: admin action
  SUSPENDED --> VERIFIED: restored
  PENDING --> CLOSED: doctor withdraws consent
  VERIFIED --> CLOSED: doctor withdraws consent
  REJECTED --> CLOSED: doctor withdraws consent
  SUSPENDED --> CLOSED: doctor withdraws consent
  CLOSED --> PENDING: doctor gives consent again
```

The link between a doctor and a clinic has a status of its own:

```mermaid
stateDiagram-v2
  [*] --> ACTIVE: clinic adds a new doctor
  [*] --> REQUESTED: clinic adds a doctor who is here already
  REQUESTED --> ACTIVE: doctor accepts
  REQUESTED --> ENDED: doctor refuses
  ACTIVE --> ENDED: doctor leaves
  ENDED --> REQUESTED: clinic asks again
```

1. The clinic enters the details and uploads the certificate. No registration number means the form cannot be saved. Only an ACTIVE clinic can add a doctor, because this sends a message to the doctor.
2. If the registration number and council already exist, a link request goes to that doctor instead. The clinic learns nothing about the doctor, and what it typed is not used.
3. A new doctor gets an invitation at once, sets a password, and gives the consent `staff_account` (decision D-20). If the invitation is lost or went to a wrong email, the clinic adds the doctor again, and a new one is sent. This works until the first login.
4. The admin compares name, number and council with the certificate, and with the public register of the council. The admin also sees other doctors with the same number, because a council can be written in several ways. The approval is refused while the doctor has not given the consent (`DOCTOR_NOT_CONFIRMED`), while there is no certificate (`CERTIFICATE_MISSING`), and when a detail or the certificate changed after the admin read them.
5. Changing the name, the registration number or the council later returns the doctor to PENDING. Only the doctor can do this (decision D-22). A suspended doctor cannot, because it would end the suspension.
6. The doctor and the clinics where the doctor works are told the result by email.

About the certificate:

- An ACTIVE clinic with an ACTIVE link uploads it while the doctor is PENDING or REJECTED. A new one replaces the old one, and answers a rejection.
- It is deleted 30 days after the doctor was verified or rejected, also when the doctor is PENDING again by then. The clinic then uploads it again.
- When the doctor withdraws the consent, nobody can open it any more, and the worker deletes it within the hour.

A doctor is visible when the doctor is VERIFIED **and** the affiliation is ACTIVE **and** the clinic is ACTIVE.

## 3. Availability

1. The doctor, or the clinic admin for them, sets a weekly pattern for each clinic, such as Monday to Friday, 6 to 9 pm, 15 minutes.
2. The sessions and slots of today and the next 30 days are created at once. Every 10 minutes the worker adds what is missing, such as the slots of a new day.
3. The doctor or the clinic admin can add a day off or a one-time session.
4. Overlaps between clinics are refused with `SCHEDULE_OVERLAP`. The answer never says where the doctor is.

- Planning needs an ACTIVE link, an ACTIVE clinic, and a doctor who is PENDING or VERIFIED. A PENDING doctor can plan, so there are free times on the first day, but nobody sees them before the approval.
- A new pattern keeps the sessions that it has in common with the old one, with their bookings. Sessions that only the old one had are cancelled, and their slots become BLOCKED. A new pattern does not change a session that has started.
- When a session that a new pattern or a day off cancels has bookings, section 6 applies. The list of sessions has the number of bookings of each, so the app can show it before the doctor saves. For a session that is going on, the preview of section 6 is exact, because the list also counts visits that are over. To keep the bookings, the doctor can let the old line end with `validTo` and the new one start with `validFrom`.
- A day off counts for one clinic. It cancels every session there on that date, also the one-time ones. It also cancels a session that is going on, so nobody books the rest of it. Removing it brings back only the sessions of the pattern. A one-time session can still be added on a day off.
- A pattern may not overlap one that another clinic has, also when the date is a day off there, because a day off can be removed.
- A single session that was cancelled by hand (section 6) does not come back with the next run of the worker.
- When a link ends, its pattern and its days off are deleted, and its sessions without bookings are cancelled, so the time is free for another clinic. BOOK-07 takes care of the sessions with bookings.
- A doctor can have at most 10 upcoming sessions on one date at one clinic when a one-time session is added.
- Only the mode `SLOT` is accepted (decision D-01).

## 4. Slot

```mermaid
stateDiagram-v2
  [*] --> OPEN
  OPEN --> HELD: hold for 5 minutes
  HELD --> OPEN: released or expired
  HELD --> HELD: expired hold taken by someone else
  HELD --> BOOKED: confirmed with a valid token
  BOOKED --> OPEN: booking cancelled or moved
  OPEN --> BLOCKED: session changed
  HELD --> BLOCKED: session changed
  BOOKED --> BLOCKED: session changed, booking flagged
```

- A hold needs no login. The answer has a token once, and this token releases or confirms the hold.
- One device holds one slot at a time. When a patient is logged in, the patient does too, also on two devices. The next hold is possible after the release, or when the time is over.
- An expired hold is free for everyone at once. The worker opens such slots every minute, but only to tidy up.
- Only a slot of a visible doctor (section 2) that has not started can be held. Every other slot gets the same answer, `SLOT_UNAVAILABLE`.
- The hold time is a setting that an admin can change, from 2 to 15 minutes. A change counts for the next hold.

## 5. Booking

```mermaid
stateDiagram-v2
  [*] --> CONFIRMED
  CONFIRMED --> WAITING: patient arrives
  CONFIRMED --> CANCELLED: patient or clinic cancels
  CONFIRMED --> NEEDS_RESCHEDULE: doctor changes session
  CONFIRMED --> NO_SHOW: did not come, or day end
  WAITING --> IN_PROGRESS: called in
  WAITING --> CANCELLED: patient leaves
  WAITING --> NO_SHOW: not there when called, or day end
  IN_PROGRESS --> DONE: visit ends, or day end
  NO_SHOW --> DONE: front desk corrects a mistake
  NEEDS_RESCHEDULE --> RESCHEDULED: patient picks a new time
  NEEDS_RESCHEDULE --> CANCELLED: patient declines, or day end
  CONFIRMED --> RESCHEDULED: patient picks a new time
```

- A patient confirms with the token of the hold and an `Idempotency-Key`. The slot, the serial number, the booking, the message and the audit record are saved together, or not at all.
- The same key gives the same booking again, also when the answer was lost. The same key for another slot is refused with `VALIDATION_FAILED`, so that nobody thinks that the second time is booked.
- Refused: an expired hold (`HOLD_EXPIRED`), a token that does not hold the slot (`HOLD_INVALID`, also some time after the hold has expired), a visit that has started or a doctor who is no longer visible (`SLOT_UNAVAILABLE`), and an account that is not ACTIVE (`FORBIDDEN`).
- A patient can have at most 5 upcoming bookings (a setting, from 1 to 20), which are CONFIRMED ones in the future (`BOOKING_LIMIT_REACHED`).
- When a patient withdraws the consent `account_booking`, every booking that has not started is cancelled and its time is free again. The clinic is told.
- The patient can cancel or move a booking until the visit starts. A booking that is NEEDS_RESCHEDULE has no visit that starts, so the patient can do it until the day end. The clinic can also cancel later, such as for a patient who leaves while WAITING. Cancelling twice gives the same answer and tells people once.
- RESCHEDULED closes the old booking and creates a new CONFIRMED one with a new serial number, in one transaction. It needs a hold on the new time. If anything fails, the old booking stays as it was.
- The new time must be of the same doctor at the same clinic, because one message tells the clinic about both times. For another doctor, the patient cancels and books again.
- Moving a booking is possible with 5 upcoming bookings too.
- One phone can make at most 10 new bookings in 24 hours (`RATE_LIMITED`), and moving a booking counts as one. This stops somebody who books and cancels again and again, because each time sends paid messages to the clinic. A patient can always cancel, and can always move a booking that is NEEDS_RESCHEDULE.
- The link in a message to the patient opens that booking after a login with an OTP. The link alone shows nothing.
- The front desk moves a booking to WAITING, IN_PROGRESS, DONE or NO_SHOW, only on the date of the visit in India. NO_SHOW is possible from the start time of the visit on. A step cannot be left out.
- A wrong tap can be taken back for 10 seconds, and only the latest one. The booking is then as it was before, and the audit log keeps both. Nothing opens again after its date.
- The day ends at midnight in India. The worker looks every 5 minutes for bookings that are still open after their date. IN_PROGRESS becomes DONE. CONFIRMED and WAITING become NO_SHOW. NEEDS_RESCHEDULE becomes CANCELLED, without a message, because the time of the visit is over. The front desk can correct a wrong NO_SHOW to DONE until the end of the next day.
- Serial numbers are given in booking order and are never reused. The queue of a session is sorted by time, then by serial number. It leaves out CANCELLED and RESCHEDULED bookings, and shows no name or phone when the account of the patient is closed.

**Example.** Meena and Arun tap 7:30 pm at the same moment. Meena gets the hold. Arun sees "This time was just taken" with the next free times. Meena closes the app without confirming. Five minutes later the time is free, and Arun can book it.

## 6. Schedule change

1. The doctor, or the clinic admin for them, cancels a session, sets a day off or saves a new weekly pattern. To move a session, they cancel it and add another one. A preview says how many bookings are affected.
2. In one transaction the session is CANCELLED, its slots become BLOCKED, and its CONFIRMED bookings become NEEDS_RESCHEDULE.
3. One `SCHEDULE_CHANGED` event is saved for each affected booking, plus one summary of the whole change for the clinic, doctor and admin. Without affected bookings there is no message.
4. The patient gets a link to choose a new time or cancel.
5. Bookings that are WAITING or IN_PROGRESS block the change (`SESSION_IN_USE`). The clinic must close them first.

- A session that is going on can be cancelled too. Every booking that is still CONFIRMED needs a new time then, also one whose time has passed. DONE and NO_SHOW stay as they are, and a NO_SHOW can no longer be taken back. A session that is over cannot be cancelled.
- Cancelling a session twice gives the same answer and tells people once.
- A suspended doctor or clinic can still cancel a session, but cannot plan a new one.
- A flagged booking stays flagged when a day off is removed. The patient can pick one of the times that are back.

## 7. Notifications

```mermaid
flowchart LR
  A[Transaction saves outbox event] --> B[Worker takes event]
  B --> C[Queue]
  C --> D{WhatsApp allowed and possible?}
  D -->|yes| E[Send WhatsApp]
  D -->|no| F[Send SMS]
  E -->|failed, or not delivered in 2 minutes| F
  B --> G[Email as record]
```

A failed message is retried 5 times with growing delays, then moves to a dead letter queue that admins can see. The message list is in `NOTIFICATIONS.md`.

## 8. Reviews

1. When a booking becomes DONE, the patient gets a review link, valid for 30 days from that moment.
2. One rating, with optional text.
3. The rating total and the rank score of the doctor change in the same transaction.
4. The doctor or clinic can reply, or hide.
5. A hide uses one of 10. The 11th returns `HIDE_LIMIT_REACHED`. Showing it again is allowed and does not give the hide back.

- The link goes out one minute after the tap, so it is not sent for a tap that was taken back. It is also sent when a no-show is corrected and when the day end closes a visit that had started. Between 9 pm and 8 am it waits until 8 am.
- Refused with `REVIEW_NOT_ALLOWED`: a visit that is not DONE, that became DONE less than 20 seconds ago, because the tap can be taken back for 10 seconds, was done more than 30 days ago, or has a review. The booking of somebody else is not found.
- The patient first gives the consent `public_review`, otherwise the answer is `CONSENT_REQUIRED`. It is also needed for a rating without text, because the name is shown with it.
- The public name is the first name and the first letter of the last name, such as Meena D. It is stored with the review, so a later change of the name does not change it.
- A review cannot be changed or taken back. When the patient withdraws `public_review`, or closes the account, the text, the name and the reply are removed and the rating stays. The reply goes too, because it can name the patient or repeat the text. From then on a reply is refused with `REVIEW_NOT_ALLOWED`.
- A clinic reaches only the reviews of visits at that clinic, and a doctor reaches all of their own. The front desk reaches none.
- A review has one reply. A new one, of the doctor or the clinic, replaces it.
- The 10 hides belong to the doctor, so all clinics of the doctor and the doctor share them. An admin can lower the limit (`reviews.hideLimit`). Hiding a review that is already hidden uses no hide.
- `GET /reviews` gives the doctor and the clinic their reviews, also the hidden ones, so that one can be shown again.
- The doctor and the clinic get an email about a new review. The text is not in it, because it may have medical details.

## 9. Data requests

```mermaid
stateDiagram-v2
  [*] --> RECEIVED
  RECEIVED --> VERIFIED: OTP confirmed
  VERIFIED --> PROCESSING
  PROCESSING --> COMPLETED
  PROCESSING --> REFUSED: legal reason recorded
```

Erasure removes name, email and phone, cancels future bookings, keeps the rating without the text or name, and keeps an audit record. Details are in `SECURITY_PRIVACY.md`.
