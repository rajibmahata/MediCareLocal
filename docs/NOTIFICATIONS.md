# Notifications

## 1. Rules

- The outbox event holds ids only. The worker loads the details when sending.
- WhatsApp needs consent `whatsapp_messages`. Without it, start with SMS. `PhoneChannel` makes this choice. Every planner asks it.
- Fallback to SMS when WhatsApp fails or is not delivered in 2 minutes.
- Email is always sent too when an address exists.
- One message for each event, person and channel. The unique index enforces it.
- Never include the specialty, a health detail, or a full phone number.
- Reminders and review links are not sent between 9 pm and 8 am in India. An event with `NotBefore` waits in the outbox until its time. A new try after a failure does not wait for the morning. Booking and schedule messages are sent at any time.
- SMS in India needs a registered sender and approved templates (DLT). WhatsApp templates need approval as well. Store the provider template id in `templates`.

## 2. Events and recipients

| Event | Patient | Doctor | Clinic | Admin | Channels |
|---|---|---|---|---|---|
| BOOKING_CONFIRMED | Yes | In app | Yes | | WhatsApp or SMS, email |
| BOOKING_CANCELLED | Yes | In app | Yes | | WhatsApp or SMS, email |
| SCHEDULE_CHANGED | Yes | Yes | Yes | Yes | WhatsApp or SMS, email |
| BOOKING_REMINDER | Yes | | | | WhatsApp or SMS |
| REVIEW_REQUEST | Yes | | | | WhatsApp or email |
| REVIEW_POSTED | | Yes | Yes | | Email |
| CLINIC_SUBMITTED | | | Yes | Yes | Email |
| CLINIC_DECIDED | | | Yes | | WhatsApp or SMS, email |
| DOCTOR_DECIDED | | Yes | Yes | | Email |
| AFFILIATION_REQUESTED | | Yes | | | Email, SMS |
| TICKET_REPLIED | Yes | Yes | Yes | | Email |
| DATA_REQUEST_DONE | Yes | Yes | Yes | | Email |
| STAFF_INVITED | | Yes | Yes | Yes | Email, to the invited person only |
| PASSWORD_RESET_REQUESTED | | Yes | Yes | Yes | Email, to that person only. Nothing is sent for an unknown email |
| STAFF_TOTP_RESET | | Yes | Yes | Yes | Email, to the person whose authenticator app an admin removed |
| OTP_CODE | Yes | | | | SMS. Sent directly, not through the outbox, because it must arrive in seconds |

About the clinic events:

- CLINIC_SUBMITTED is saved when a clinic registers, sends itself again after a rejection, or when its owner gives a consent that was missing, at most 3 times in 15 minutes for that. The email to the admins has no name in it, because anyone can type one. The admins with `admin.approve` and the root admins get it. A clinic that an admin creates sends only the invitation, until its owner gives the consent.
- CLINIC_DECIDED is told only while it is the latest decision and the clinic still has that status.
- The clinic gets both only after its owner has opened the invitation. Before that, nobody has proved that the email is theirs. The admin checks the phone for the approval, so a rejection sends no SMS. The SMS never holds the reason.

DOCTOR_DECIDED goes to the doctor and to the ACTIVE clinics with an ACTIVE link. It is told only while it is the latest decision and the doctor still has that status, and never to a doctor who has not opened the invitation.

About the review events:

- REVIEW_REQUEST goes to WhatsApp with the consent `whatsapp_messages`, and otherwise by email, never by SMS. When WhatsApp fails, it goes by email. It is saved with the DONE of a booking and waits a minute. When the front desk takes the tap back, the event is removed. It is skipped when the booking is no longer DONE, when there is a review already, and when the account is closed.
- REVIEW_POSTED goes to the clinic of the visit, unless it has closed, and to a doctor who has opened the invitation. It has no text, no stars and no name of the patient.

About the booking events:

- They are told only while the booking still has that status, and never to a patient whose account is closed. A clinic that has closed gets nothing.
- A booking that was moved sends one BOOKING_CONFIRMED, for the new booking. Its texts name the old and the new time (`booking_rescheduled`, `booking_rescheduled_clinic`), and nobody gets a BOOKING_CANCELLED for the old one.
- Known gap: when a moved booking is moved or cancelled again before the worker has sent the first message, that message is skipped as out of date. The next one names only the latest change, so nobody is told about the oldest time. The bookings in the app are right.
- The link to the patient opens the booking after a login: `/bookings#token=...` (`BookingLink`).
- The day end job sends only REVIEW_REQUEST, for a visit that had started. It sends no message when it cancels a booking that waited for a new time (WORKFLOWS section 5).
- SCHEDULE_CHANGED has either a `bookingId`, for the patient of that booking, or a `changeId`, for one summary to the doctor, the clinic and the admins, however many sessions and bookings the change has. The patient is told only while the booking is NEEDS_RESCHEDULE. The summary never names a patient. It goes to the admins with `admin.approve` and the root admins by email, and to the doctor by email and by SMS when there is a contact number.
- The messages to the clinic do not name the patient. The clinic sees the name after the login.

## 3. Starter templates in English

Hindi and Bengali versions need a native reader before approval.

**booking_confirmed, WhatsApp and SMS**
> Booking confirmed with {doctorName} at {clinicName}, {date} {time}. Serial number {serialNumber}. View or cancel: {link}

**booking_confirmed, email**
> Subject: Your visit on {date} is confirmed, serial number {serialNumber}
>
> Hello {patientName},
>
> Your booking is confirmed.
>
> Doctor: {doctorName}
> Clinic: {clinicName}, {clinicAddress}
> Date and time: {date}, {time}
> Serial number: {serialNumber}
>
> Please arrive 10 minutes early. If your plans change, cancel here so that someone else can use the time: {link}
>
> In an emergency, call 112.

**schedule_changed, WhatsApp and SMS**
> {doctorName} has changed the session on {date} at {clinicName}. Your {time} booking needs a new time. Choose one or cancel: {link}

**schedule_changed, email**
> Subject: Your visit on {date} needs a new time
>
> Hello {patientName}, {doctorName} has changed the session on {date} at {clinicName}, so your booking at {time} cannot take place. Choose a new time or cancel here: {link}

**schedule_changed_summary, email and SMS to the doctor and the clinic, email to the admins**
> Subject: A session with bookings is cancelled
>
> Cancelled for {doctorName} at {clinicName}: {when}. Sessions: {sessions}. Bookings that need a new time: {bookings}. See: {link}

`{when}` is the date and time of one session, or the first and the last date of several.

**booking_rescheduled, WhatsApp and SMS**
> Your booking with {doctorName} on {oldDate} {oldTime} is moved to {date} {time}. New serial number {serialNumber}. View or cancel: {link}

**booking_rescheduled, email**
> Subject: Your visit is moved to {date}, serial number {serialNumber}
>
> The same as booking_confirmed, but it starts with: Your booking on {oldDate}, {oldTime} is moved to a new time.

**booking_rescheduled_clinic, email and SMS to the clinic**
> Subject: Booking moved to {date}, serial number {serialNumber}
>
> Booking moved for {doctorName}: {oldDate} {oldTime}, number {oldSerialNumber}, is now {date} {time}, number {serialNumber}. See it here: {link}

**booking_cancelled, WhatsApp and SMS**
> Your booking with {doctorName} on {date} {time} is cancelled. Book again: {link}

**booking_confirmed_clinic, email and SMS to the clinic**
> Subject: New booking on {date}, serial number {serialNumber}
>
> New booking for {doctorName}, {date} {time}. Serial number {serialNumber}. See it here: {link}

**booking_cancelled_clinic, email and SMS to the clinic**
> Subject: Cancelled booking on {date}, serial number {serialNumber}
>
> Cancelled booking for {doctorName}, {date} {time}. Serial number {serialNumber}. See the bookings: {link}

**booking_reminder**
> Reminder: {doctorName}, {clinicName}, {date} {time}. Serial number {serialNumber}. Cannot come? {link}

**review_request**
> How was your visit to {clinicName}? Leave a rating: {link}. Please do not include medical details.

**review_posted, email**
> Subject: New review for {doctorName}
>
> Hello, a patient has left a review for {doctorName}. Read it here: {link}

**clinic_approved, email**
> Subject: {clinicName} is now live
>
> Hello {contactName}, your clinic is approved and people can find it. Next step: add your doctors and their timings. {link}

**clinic_rejected, email**
> Subject: {clinicName} needs a small correction
>
> Hello {contactName}, we could not approve the clinic yet. Reason: {reason}. Correct it here and send it again: {link}

**clinic_suspended, email**
> Subject: {clinicName} is suspended
>
> Hello, people cannot find your clinic at the moment. Reason: {reason}. See the details here: {link}

**clinic_restored, email**
> Subject: {clinicName} is live again
>
> Hello, your clinic is no longer suspended, and people can find it again. {link}

**clinic_approved, clinic_suspended, clinic_restored, SMS**
> {clinicName} is approved and people can find it. Add your doctors: {link}
>
> {clinicName} is suspended and people cannot find it. See the reason: {link}
>
> {clinicName} is live again: {link}

**clinic_submitted, email to the clinic**
> Subject: We have the details of {clinicName}
>
> Hello, we check the details of {clinicName} and tell you the result, usually within 48 hours. You can see and change them here: {link}

**clinic_submitted_admin, email to the admins**
> Subject: A clinic waits for approval
>
> Hello, a clinic in PIN code {pinCode} waits for a decision. Please check it within 48 hours: {link}

**doctor_verified, email to the doctor and the clinics**
> Subject: {doctorName} is verified
>
> Hello, we have checked the registration of {doctorName}, and patients can now find the profile. {link}

**doctor_rejected, email to the doctor and the clinics**
> Subject: The registration of {doctorName} needs a correction
>
> Hello, we could not verify {doctorName} yet. Reason: {reason}. The doctor can correct the name and the registration, and the clinic can upload a new certificate: {link}

**doctor_suspended, email to the doctor and the clinics**
> Subject: {doctorName} is suspended
>
> Hello, patients cannot find {doctorName} at the moment. Reason: {reason}. See the details here: {link}

**doctor_restored, email to the doctor and the clinics**
> Subject: {doctorName} is live again
>
> Hello, {doctorName} is no longer suspended, and patients can find the profile again. {link}

**staff_invited, email**
> Subject: Your {productName} account
>
> Hello, you are invited to work with {productName}. Choose your password here: {link}. The link works once, for 72 hours.

**affiliation_requested, email**
> Subject: {clinicName} asks to work with you
>
> Hello, {clinicName} wants to add you to its doctors on {productName}. Log in to accept or refuse: {link}. Until you accept, patients do not see you at this clinic.

**affiliation_requested, SMS, when the doctor has a contact number**
> {clinicName} asks to add you to its doctors on {productName}. Accept or refuse: {link}

**password_reset, email**
> Subject: A new password for {productName}
>
> Hello, choose a new password here: {link}. The link works once, for 1 hour. If you did not ask for it, ignore this email.

**totp_reset, email**
> Subject: Set up your {productName} login again
>
> Hello, an admin has removed the authenticator app from your account. Your old password has ended too. Choose a new one here: {link}. After that, log in and set up the authenticator app again. The link works once, for 1 hour. If it is too old, ask for a new password on the login page. If you did not ask for this, choose a new password anyway and tell us.

**otp_code, SMS**
> {code} is your {productName} code. It is valid for 5 minutes. Do not share it.

## 4. Retry

Delays of 30 seconds, 2 minutes, 10 minutes, 1 hour and 6 hours. Then dead letter, and it shows in the admin portal. Do not retry when the provider says the number is invalid.

How the worker does it:

- RabbitMQ queues: `notifications`, one waiting queue for each delay such as `notifications.wait-30s`, and `notifications.dead`.
- The whole event is tried again, and messages that were already sent are left out.
- When the queue is down, events stay PENDING in the outbox and are offered again every 10 seconds, without a limit.
- An outbox record becomes FAILED when its event is in the dead letter queue. An event without a planner goes there at once.
- A worker that crashes while sending uses up a try, so a message is never sent more than 6 times.

To add an event, write an `INotificationPlanner` and register it in `AddNotificationDelivery`, or with the services of its feature as `AddStaffAccounts` does. A message that lets a person in sets `HoldsSecret`, and the fake sender refuses it in production. It loads the people, the language and the consent, and returns the messages.

### From WhatsApp to SMS

- WhatsApp gets one try. When it fails, for any reason, the SMS goes out at once. A message that is never sent by SMS has an email instead (`PlannedNotification.Fallback`), as REVIEW_REQUEST has. Both attempts are stored, each in its own record of `notifications`.
- When the provider accepted it, `fallbackAt` is set to 2 minutes later. The worker looks every 10 seconds. A message that has not arrived by then becomes FAILED with `NOT_DELIVERED`, and its event goes back to the outbox in the same transaction. The planner runs again, so no SMS is sent about a booking that has changed.
- After the first try the message stays with its channel, and only goes from WhatsApp to SMS, never back. So a consent that changes between two tries does not send the message twice. The next event asks `PhoneChannel` again.
- An outbox record that went back becomes SENT again, also when another message of the event had failed for good. So a list of failed messages reads `notifications`, and the outbox only for events without a planner.
- A FAILED WhatsApp record with an SMS record, or the email of a fallback, next to it is not a lost message. A list of failed messages must leave it out.

### Delivery reports

The provider posts to `/api/v1/webhooks/messaging`, which the policy `providerSignature` protects. The signature of the raw body is checked before anything reads it. A wrong one gets 401, and so does every report while `Messaging__WebhookSecret` is empty.

- Delivered: the record becomes DELIVERED, and no SMS follows.
- Failed: the record becomes FAILED. For WhatsApp, the SMS follows at once. An SMS or email is not sent again.
- Each change has an audit record: `MESSAGE_DELIVERED` or `MESSAGE_NOT_DELIVERED`.
- A report about an unknown message, such as a login code, changes nothing.

Until D-11 is decided, `SignedWebhook` reads a format of our own: the header `X-Signature-256: sha256=<HMAC-SHA256 of the body in hex>`, and the body `{"reports":[{"messageId":"...","status":"DELIVERED"}]}` with DELIVERED, READ or FAILED.

## 5. Provider interface

```csharp
public interface INotificationSender
{
    NotificationChannel Channel { get; }
    Task<SendResult> SendAsync(OutgoingMessage message, CancellationToken ct);
}
```

A `FakeNotificationSender` writes to the database and is the default outside production, so no test or developer can message a real person by mistake. Find the messages in the collection `fakeMessages`. They are deleted after a day.

The fake sender says at once that a WhatsApp message has arrived, because nobody will report it later.

When a provider is chosen (D-11), it needs one `INotificationSender` for each channel, an `IMessagingWebhook` for its signature and format, and a required webhook secret. Check first if its message ids contain the phone number, as the ids of WhatsApp can. Then store a hash of the id.

In production `Messaging__Provider` has no default. The API and the worker do not start without it.
