# Security and Privacy

This is a technical plan, not legal advice. A lawyer who knows Indian data protection must review section 1 to 5 before real users are added.

## 1. What the law asks and when

| Date | What applies |
|---|---|
| 13 November 2025 | DPDP Rules notified, Data Protection Board provisions |
| 13 November 2026 | Consent Manager registration opened. It adds no duty for this platform |
| **13 May 2027** | Main duties: notice, consent, security, breach reporting, rights of people |

CERT-In incident reporting rules apply already and are separate from DPDP. They ask for a report within 6 hours for listed incident types.

Build everything below in Phase 1. Adding consent to a live product later is much harder.

## 2. Data we hold

| Data | About | Purpose | Public |
|---|---|---|---|
| Name, email, phone | Patient | Booking and messages | No |
| Doctor, clinic, date and time of booking | Patient | Booking | No |
| Status of a booking with its times: arrived, called in, done, no-show | Patient | Queue at the clinic | No. The clinic and the doctor see it with the name and the last 4 digits of the phone |
| Review text | Patient | Public feedback | Yes, with first name and last initial |
| Name, qualification, registration number | Doctor | Public listing | Yes |
| Working hours and days off at each clinic | Doctor | Free times for a booking | Free times only |
| Contact number | Doctor | Contact | Only if the doctor agrees |
| Certificate image | Doctor | Verification | Never |
| Clinic contact and location | Clinic | Public listing | Yes |
| Place of the person who searches | Patient | One search by location. Not stored, and kept out of the access log. See Logs in section 6 | No |

**A booking can hint at health.** A visit to a cancer specialist says something about the patient. So bookings are treated as sensitive even though no medical field exists:
- Messages on SMS and WhatsApp name the doctor and time but **not the specialty**.
- Booking data never goes to analytics tools or to the AI service.
- Admins open a single booking only with a recorded reason.

## 3. Consent

| Purpose key | When | Can be withdrawn |
|---|---|---|
| `account_booking` | First OTP login | Yes, closes the account |
| `whatsapp_messages` | First booking, separate choice | Yes, falls back to SMS |
| `public_review` | On submitting a review | Yes, removes text, name and reply, keeps rating |
| `staff_account` | Clinic or doctor joins | Yes, ends the listing |

The notice is short, in the language of the user, and lists the data, the purpose, how to withdraw and how to complain. Boxes are never ticked in advance.

- **Notices** are in `backend/src/MediCareLocal.Application/Privacy/Notices/`, one file for each version, in English, Hindi and Bengali. The name of the file is a date and is the version. The latest one is shown. Never change or delete a version that people have seen, because the consent records point to it.
- **A consent** is only accepted for the current notice, in a language that has one. A new consent is a new record, so the history stays.
- **A withdrawal** never depends on the notice, and its effect starts in the same transaction:
  - `account_booking`: the account is `CLOSED`, every other consent and every session of the person ends, every booking that has not started is cancelled, and an `ERASE` data request with a due date of 30 days is saved. The person cannot log in to it. A new login with the phone starts a new account.
  - `whatsapp_messages`: every planner asks `PhoneChannel` before a message, so the next one is an SMS.
  - `public_review`: the text, the name and the reply are removed from every review of the person. The rating stays. The withdrawal of `account_booking` does the same.
  - `staff_account`: the owner of a clinic gives it at the registration, or after the first login when an admin created the clinic. A withdrawal makes the clinic `CLOSED`, so its listing ends. Giving it again makes the clinic `PENDING`, and an admin decides again. A doctor gives it after the first login, and the same rules make the doctor `CLOSED` and `PENDING`. A clinic cannot give it for a doctor (decision D-20). The front desk and admins have no listing, so the purpose is not theirs (403).
- A hold and a booking of an account that is not `ACTIVE` are refused.

## 4. Rights

| Right | How | Target |
|---|---|---|
| See and export | Privacy page, OTP, JSON and PDF | 7 days |
| Correct | Edit profile | At once |
| Erase | Privacy page, OTP | 30 days |
| Withdraw consent | One tap | At once |
| Complain | Named grievance contact on the privacy page | First reply in 7 days |

**What erasure does:** replaces name, email and phone, cancels future bookings, removes review text, name and reply, keeps the rating number, ends all sessions, keeps the audit record, and records the id in an erasure list. The list is applied again after any restore from backup.

## 5. Children

The account holder confirms that they are 18 or older. A booking for a child is made by the adult and stores only `FAMILY`. No name or age of the child is stored.

## 6. Security controls

**Login**
- OTP: 6 digits, 5 minutes, 5 tries, 3 sends per phone in 15 minutes, plus a limit for each IP address. The code is stored as a hash.
- The answer is the same whether or not the phone is known.
- Staff password: at least 12 characters, checked against known leaked passwords. Lock for 15 minutes after 5 failures, passwords and codes together. The check asks the public list Pwned Passwords and sends only the first 5 characters of a hash. When the list does not answer, the password is accepted and a warning is logged.
- Invitation links work once, for 72 hours. Password reset links work once, for 1 hour, at most 3 for each email in 15 minutes. The answer is the same whether or not the email is known.
- TOTP is required for admins and clinic admins. Secrets are encrypted.
- A lost authenticator app is removed by an admin with `admin.support`, and for an admin by a root admin only (decision D-24). The password, all sessions and all older links end with it, and a link goes to the mailbox. So a stolen password and a friendly voice are not enough. The only root admin uses a command on the server. Ask who it is by another way than email, for example a call to the number of the clinic.
- There is always one root admin who can log in. The last one cannot be closed. Changes to admins also check that the account of the root admin is still open, because an access token lives for 15 minutes.

**Access**
- The default policy denies. Every endpoint names its policy.
- Tenant filter in the repository layer. Every tenant endpoint has a test with a second clinic.

**Data**
- TLS 1.2 or newer. HSTS after the domain is stable.
- Disk encryption on the server. Field encryption for TOTP secrets and certificate files.
- Certificate upload: JPEG, PNG or PDF, 5 MB at most, checked by content, stored under a random name, opened only through an admin endpoint that writes an audit record. The answer is a download of unknown type, so a browser does not run it. The API and Nginx keep a certificate in memory and never in a temporary file. The upload has no virus scan, so admins open certificates in an updated browser.

**Web**
- Content Security Policy, no inline scripts, `frame-ancestors none`.
- Review and support text is plain text and is always escaped.
- Strict CORS list. Refresh cookie is HttpOnly, Secure, SameSite=Strict.

**Abuse**
- One active hold per device, and per patient when somebody is logged in. The device is a random value in the cookie `cm_device`, which ends with the hold and is stored as a hash. Somebody who deletes the cookie can hold again, so a script is stopped only by the rate limit: 30 requests in a minute from one address. With a hold of 5 minutes, that is up to 150 slots held at once. A limit for each address and doctor is still open, because many phones in India share one address. Decide it before launch.
- The audit log names the patient who held a slot, also when no booking follows. Treat such records like bookings. At most 5 upcoming bookings for a patient. An admin can change it, from 1 to 20. Confirming and moving a booking are limited to 30 requests in a minute from one address.
- At most 10 new bookings for each phone in 24 hours, also with a new account. Moving a booking counts, unless the doctor changed the session (NEEDS_RESCHEDULE). Only a hash of the phone and the times of these bookings are stored for this, and they are deleted 24 hours after the last one.
- The link to a booking in a message is signed, does not end, and lets nobody in: the patient of the booking must log in with an OTP. The token comes after `#`, and the app sends it in the header `X-Booking-Link`, so no web address in a log has it.
- Rate limits on search, OTP, hold, login, support, invitations and changes of a schedule. The registration of a clinic counts as an invitation.
- An admin can create at most 60 clinics in 15 minutes from one address, because each one sends an invitation.
- At most 20 certificate uploads and 10 corrections of a registration in 15 minutes from one address.
- At most 3 invitations to the front desk for each email in 15 minutes.
- The registration of a clinic says when the email already has a staff account (409), because the owner must know to log in instead.

**Logs**
- Never log name, phone, email, OTP, token, or registration certificate. Log ids. A filter removes such fields, phone numbers, emails and tokens from every log line of the API and the worker. Nginx logs addresses without the part after the question mark, because a search by location has the place of a person there. The address of a doctor page names the doctor before the question mark, so the access log links an address on the internet to the doctors it looked at. Decide before launch if that part is masked (LAUNCH-02). Its error log still has whole addresses, for example when the API does not answer, so the app sends a location with at most 3 decimals (100 metres). The API rounds it too, because MongoDB logs slow queries. Everything else about a person never goes in a web address. The filter cannot recognise a name inside a sentence, so the rule still counts.
- Keep access logs for at least 12 months.

**Supply chain**
- Locked versions, dependency audit in CI, images pinned.

## 7. Threats checked

| Threat | Control | Test |
|---|---|---|
| Clinic A reads bookings of clinic B | Tenant filter | QA-AUTH-04 |
| Bot holds every slot | Hold limits | QA-BOOK-02 |
| OTP guessing or SMS bombing | Tries and send limits | QA-AUTH-01 |
| Fake doctor | Certificate check | QA-DOC-03 |
| Stolen refresh token | Rotation and reuse detection | QA-AUTH-03 |
| Script in a review | Escaping and CSP | QA-REV-01 |
| Database open to the internet | No published port | QA-OPS-01 |
| Insider reads certificates | Audit record on every view | QA-DOC-03 |

## 8. Privacy check for every change

Use `/privacy-check`. Any change that touches personal data answers these:
1. Is this field needed? For what purpose?
2. Is there consent for that purpose?
3. Is it in export and erasure?
4. Who can read it, and is that tested?
5. Does it reach a log, a queue message, an error or an analytics tool?
6. When is it deleted?
