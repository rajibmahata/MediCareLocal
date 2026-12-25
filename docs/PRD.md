# Product Requirements Document

**Version:** 3.0, 24 December 2026. Replaces v1 and v2 and stands alone.
**Owner:** Rajib Mahata, RajibLabs
**Product name:** MediCareLocal, working name. See decision D-08.
**Existing app:** a clickable prototype of all four portals is in this repo. `EXISTING_APP.md` says what is kept and what is replaced.

## 1. Summary

A platform where a person in India can enter a PIN code or area name, see every approved clinic and verified doctor nearby, and book a visit in a few taps. It targets small independent clinics, polyclinics and medicine shops with visiting doctors, which are hard to find online today.

It stores clinic, doctor and booking information. It never stores medical history.

## 2. The problem

Finding a local doctor often means visiting a medicine shop for a leaflet, walking to a polyclinic to see who is sitting that day, or asking a friend of a friend. It is worst for busy people, people who have just moved, and anyone who needs a doctor today.

**Worked example.** Meena has moved to PIN 700091. Her child has a fever on Sunday evening. She types the PIN, sees the clinics nearby, picks a paediatrician with a free 7:30 pm slot, enters name, email and phone, confirms an OTP, and gets serial number 4. When the doctor moves the evening session, Meena, the clinic and the admin are all told.

## 3. Goals and non-goals

**Goals**
- G1. A patient can go from PIN code to confirmed booking in under two minutes.
- G2. A clinic can register in under ten minutes from a phone.
- G3. A doctor controls their own availability across several clinics.
- G4. Every schedule change reaches everyone affected.
- G5. Reviews can be trusted.
- G6. Works on low cost Android phones and weak networks.

**Non-goals**
- Medical records, symptoms, prescriptions, diagnosis.
- Payments and billing.
- Video consultation.
- Emergency service. The app must say so and show the emergency number 112.

## 4. People who use it

| Role | Who | Needs |
|---|---|---|
| Patient | Anyone looking for a doctor | Find and book quickly |
| Clinic admin | Owner or manager | Register, add doctors, see bookings |
| Front desk | Receptionist, role inside a clinic | One tap queue updates |
| Doctor | Works at one or more clinics | Own calendar and reviews |
| Platform admin | Approves, configures, supports | Queues, settings, audit |
| Root admin | First platform account | Everything above, plus creating admins |

## 5. Functional requirements

### 5.1 Platform administration
- FR-ADM-1. The root admin is created by a seed command, never by public registration.
- FR-ADM-2. The root admin creates other admins with scoped permissions.
- FR-ADM-3. Admins approve or reject clinics and doctors. A rejection always carries a reason.
- FR-ADM-4. An admin can create a clinic directly. This is how new areas are seeded.
- FR-ADM-5. Settings: hold minutes, hide limit, languages, categories, notification templates.
- FR-ADM-6. Admins can search the audit log by actor, entity and date.

### 5.2 Clinics
- FR-CLN-1. Registration needs name, email, phone, address, PIN code and map location.
- FR-CLN-2. A new clinic is PENDING and is not visible in search.
- FR-CLN-3. A rejected clinic can correct its details and resubmit.
- FR-CLN-4. A clinic can edit its own profile, opening hours and service radius.
- FR-CLN-5. A suspended clinic leaves search at once and its future bookings are flagged.
- FR-CLN-6. Optional: clinic registration number and facilities.

### 5.3 Doctors
- FR-DOC-1. Categories and subcategories with descriptions are managed by admins.
- FR-DOC-2. A clinic adds a doctor with name, category, qualification, specialisation, experience, registration number and issuing council. Contact number is optional.
- FR-DOC-3. **Without a registration number the doctor cannot be saved.**
- FR-DOC-4. A registration certificate image is uploaded and checked by an admin. The image is deleted 30 days after the decision.
- FR-DOC-5. A doctor has their own login and sees every clinic they are linked to.
- FR-DOC-6. A doctor can belong to several clinics. If the registration number and council already exist, the clinic sends a link request instead of creating a duplicate.
- FR-DOC-7. The contact number is public only if the doctor allows it.
- FR-DOC-8. Optional profile: consultation fee, short bio, languages, education, awards and web links. The fee is information only. The patient pays at the clinic.

### 5.4 Search
- FR-SRC-1. Search by PIN code, area name or current location.
- FR-SRC-2. Results show each clinic, distance, number of doctors and specialties.
- FR-SRC-3. A clinic page lists its doctors and their next free time.
- FR-SRC-4. Filters: specialty, available today, available this week, rating, fee, language spoken.
- FR-SRC-5. Better reviewed doctors rank higher, using the formula in section 6.
- FR-SRC-6. Search needs no login.
- FR-SRC-7. An empty result offers the nearest areas that have clinics. When there are clinics here and only the filters hide them, it does not.

### 5.5 Patient account
- FR-PAT-1. Name, email and phone only. The phone is confirmed by OTP.
- FR-PAT-2. Login is asked for only when booking.
- FR-PAT-3. The patient sees upcoming and past bookings.
- FR-PAT-4. The account holder confirms that they are 18 or older. They can book for a family member. The booking stores only a self or family flag.

### 5.6 Booking
- FR-BKG-1. A doctor sets weekly sessions per clinic, plus days off and one-time changes.
- FR-BKG-2. Selecting a slot holds it for 5 minutes. An abandoned hold frees itself.
- FR-BKG-3. Two people can never book the same slot.
- FR-BKG-4. A doctor can never have overlapping sessions, even at different clinics.
- FR-BKG-5. A confirmed booking gets a serial number, unique for the doctor, clinic and date.
- FR-BKG-6. The patient can cancel or reschedule before the visit starts.
- FR-BKG-7. The front desk marks waiting, in, out or no-show with one tap.
- FR-BKG-8. When a doctor changes a session that has bookings, those bookings are flagged and the patient is offered a new time or cancellation.
- FR-BKG-9. Token queue mode and walk-in tokens given by the front desk. See decision D-01.
- FR-BKG-10. Bookings left open at the end of the day close themselves as no-show, or as done if the visit had started.

### 5.7 Notifications
- FR-NOT-1. Booking and schedule events notify the patient, doctor and clinic. Schedule changes also notify the admin.
- FR-NOT-2. WhatsApp first, then SMS. Email is always sent as the record when an address exists.
- FR-NOT-3. Every message uses a template with a version and a language.
- FR-NOT-4. Delivery status is stored for every attempt.

### 5.8 Reviews
- FR-REV-1. Only a patient with a DONE booking can review, once per booking.
- FR-REV-2. The doctor or clinic can reply publicly.
- FR-REV-3. The doctor or clinic can hide a review. There is no delete option.
- FR-REV-4. **At most 10 hides per doctor in total.** Showing a review again does not give a hide back.
- FR-REV-5. Hidden reviews still count in the rating, and the profile shows how many are hidden. See decision D-02.
- FR-REV-6. The review form warns people not to write medical details.

### 5.9 Languages
- FR-LNG-1. All text comes from translation keys.
- FR-LNG-2. Languages: English, Hindi, Bengali, Tamil, Telugu and Marathi. English, Hindi and Bengali must be checked by a native reader before launch. The others are switched on when they are checked.
- FR-LNG-3. The default comes from the location or browser. A visible switch always wins and is remembered.

### 5.10 Support
- FR-SUP-1. Any user can raise a ticket and follow its status.
- FR-SUP-2. Admins reply and close tickets. The form warns against medical details.

### 5.11 Audit
- FR-AUD-1. Every write records who, what, when, and which fields changed.
- FR-AUD-2. The log is append only and holds no personal data values.

### 5.12 Privacy
- FR-PRV-1. Consent is recorded with purpose, version and time.
- FR-PRV-2. A person can see and withdraw consent, export their data and ask for erasure.
- FR-PRV-3. Full detail is in `SECURITY_PRIVACY.md`.

### 5.13 AI (Phase 3)
- FR-AI-1. Natural language search that turns a sentence into search filters. It never gives medical advice. The specialty helper of the prototype is covered by decision D-14.
- FR-AI-2. Clinic and platform analytics on anonymous totals only.

## 6. Business rules

| ID | Rule |
|---|---|
| BR-1 | No registration number, no doctor |
| BR-2 | No approval, no visibility |
| BR-3 | One slot has at most one active booking |
| BR-4 | A doctor has no overlapping sessions |
| BR-5 | A hold lasts 5 minutes, configurable |
| BR-6 | One review for one DONE booking |
| BR-7 | 10 hides per doctor in total. The clinic and the doctor share this count |
| BR-8 | Rating uses every review, hidden or not |
| BR-9 | Ranking score = (5 × platform average + sum of ratings) ÷ (5 + number of ratings). This stops one 5-star review from beating forty 4.8-star reviews, as long as the platform average is below about 4.75 |
| BR-10 | A schedule change notifies doctor, clinic, patient and admin |

## 7. Non-functional requirements

| ID | Requirement |
|---|---|
| NFR-1 | Search p95 under 300 ms at the API with 50 users at once |
| NFR-2 | Hold and confirm p95 under 500 ms |
| NFR-3 | First screen usable in 3 seconds on slow 4G |
| NFR-4 | WCAG 2.1 AA |
| NFR-5 | Offline shows saved clinics and bookings. Booking needs a connection and says so |
| NFR-6 | Backups every night, restore tested every quarter |
| NFR-7 | Data stored in an India region |

## 8. Market and competitors

This section carries over the August 2026 research. Figures come from industry reports, differ by definition, and should be checked again before they are used with investors.

- Digital health in India was estimated at 8.8 to 11.2 billion US dollars for 2024, with growth of about 17 to 21 percent a year.
- Paid online consultation is a much smaller slice. This supports a focus on discovery and scheduling.

| Player | Model | What it means here |
|---|---|---|
| Practo | Booking, consultation, records | Strong in metros and organised practices |
| Lybrate | Doctor booking, bought by Pristyn Care in 2022 | A warning that discovery alone is hard to sustain |
| ClinicWala | Patient and doctor apps | Closest match. Try it before fixing the scope |
| JustDial | General directory | Wide reach, no booking workflow |
| ABDM registries (HFR, HPR) | Government registries | Integrate later, do not compete |

**Position:** the place to find the small clinics that nobody else lists, with no medical records to worry about.

**Open business question:** how the platform earns money is not decided. See decision D-09.

## 9. Release plan

| Phase | Contents |
|---|---|
| 1. MVP | Login, clinic and doctor onboarding, search, slot booking, notifications, reviews, consent, admin queues, English, Hindi and Bengali, one launch area |
| 2. Growth | Token queue mode, support desk, language filter, admin analytics, more languages |
| 3. Intelligence | AI search, HPR and HFR integration, clinic analytics |

## 10. Risks

| Risk | Response |
|---|---|
| Empty search on day one | Seed one area by hand before launch. Target 30 clinics in 2 or 3 PIN codes |
| Receptionist does not update the queue | One tap screen, automatic closing at day end |
| Fake doctors | Certificate check by an admin, HPR check in Phase 3 |
| Approval becomes slow | 48 hour target, queue sorted by age, automatic address check |
| Review abuse | DONE booking needed, hide limit, hidden count shown |
| WhatsApp and SMS approval delays | Start provider registration early. See `OWNER_CHECKLIST.md` |

## 11. Success measures

- Search to booking conversion.
- Share of bookings that reach DONE.
- Clinics active each week in the launch area.
- Median approval time.
- Notification delivery rate by channel.
