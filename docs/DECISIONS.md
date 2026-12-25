# Decision Log

ACCEPTED means settled. PROPOSED means a working default that the owner has not confirmed yet. Use `/record-decision` to add or change one.

| ID | Decision | Status |
|---|---|---|
| D-01 | Booking mode: time slots in Phase 1, token queue in Phase 2, chosen per doctor and clinic | PROPOSED |
| D-02 | Hidden reviews count in the rating, and the profile shows the hidden count | PROPOSED |
| D-03 | .NET 10 LTS, Node 24 LTS | ACCEPTED |
| D-04 | MongoDB as a single node replica set, so transactions work | ACCEPTED |
| D-05 | Slot holds use an expiry field and a sweeper, not a TTL index | ACCEPTED |
| D-06 | Transactional outbox for notifications | ACCEPTED |
| D-07 | RabbitMQ.Client directly, no messaging framework | ACCEPTED |
| D-08 | Product name MediCareLocal as working name. Domain and trademark not cleared | PROPOSED |
| D-09 | How the platform earns money | OPEN |
| D-10 | Launch area | OPEN |
| D-11 | Messaging provider for WhatsApp, SMS and email | OPEN |
| D-12 | Account holder must be 18 or older and can book for family | PROPOSED |
| D-13 | Keep the screens of the existing app, replace its Express server and browser database with .NET and MongoDB | ACCEPTED |
| D-14 | Specialty helper: runs on the device only, suggests a specialty, stores and sends nothing | PROPOSED |
| D-15 | Remove blood group, allergies, health records, symptoms, booking notes, age and gender | ACCEPTED |
| D-16 | Keep bun as package manager for the frontend | ACCEPTED |
| D-17 | No booking while offline | ACCEPTED |
| D-18 | A clinic that withdraws its consent is CLOSED, and needs a new approval to come back | PROPOSED |
| D-19 | An approved clinic can change its address, phone and map pin without a new approval, but the pin stays within 10 km of the PIN code | PROPOSED |
| D-20 | A doctor joins and gives consent before the approval. A doctor who withdraws it is CLOSED, and needs a new approval to come back | PROPOSED |
| D-21 | When an admin creates a clinic, its owner accepts the privacy notice after the first login, and the clinic cannot be approved before that | PROPOSED |
| D-22 | Only the doctor corrects the own name and registration, not the clinic, and an admin then checks the doctor again | PROPOSED |
| D-23 | The front desk changes a booking only on the date of the visit, and marks a no-show only from its start time on. At day end a booking that still waits for a new time is cancelled without a message | PROPOSED |
| D-24 | An admin with the support permission can remove a lost authenticator app of doctors and clinic staff. For admins only a root admin can. The old password ends too | PROPOSED |

## D-01 Booking mode
Many small clinics give walk-in tokens and do not use times. The `mode` field (`SLOT` or `TOKEN`) exists on every session from the first release, so adding tokens later needs no migration. Phase 1 builds `SLOT` only.
**If the owner wants tokens first:** move BOOK-08 before BOOK-02 and make it Phase 1.

## D-02 Hidden reviews
If hidden reviews did not count, a doctor could remove the ten worst ratings. **To reverse:** change one filter in the rating calculation and test QA-REV-03.

## D-03 Runtime versions
.NET 8 and Node 20 both passed end of support in 2026. .NET 10 is supported until November 2028 and Node 24 until April 2028.

## D-04 Replica set
Confirming a booking writes the slot, the booking and the outbox event together. MongoDB transactions need a replica set, and a single node is enough.

## D-05 Hold expiry
A MongoDB TTL index **deletes the document**, which would delete the slot itself. Instead, a slot is free when it is OPEN, or HELD with `holdExpiresAt` in the past. A sweeper tidies old holds once a minute, but correctness never depends on it.

## D-06 Outbox
If the API saved a booking and then failed to publish the message, nobody would be told. The event is saved in the same transaction and a worker publishes it.

## D-07 No messaging framework
The needs are simple, and this avoids a licence decision. Check the licence of any new package before adding it.

## D-08 Product name
MediCareLocal comes from the existing app and the repository. **It has not been cleared.** "Medicare" is a very common name in health care, so an IP India search in classes 42 and 44 and a domain check are needed before money is spent on the brand. The name people see comes from configuration, so a change is cheap.

## D-13 Keep the screens, replace the engine
The prototype has good screens for all four portals. Its data lives in the browser of each person, so a booking on one phone never reaches the clinic, and its Express API has no login checks. The brief asked for .NET and MongoDB.
**Confirmed by the owner on 24 December 2026.** The other way was to keep Express and TypeScript, and add MongoDB and real login.

## D-14 Specialty helper
The prototype lets a person type symptoms and suggests a specialty. The app must not store medical data, and a computer must not look like a doctor. The default keeps the useful part: matching words on the device, no server call, no confidence score, "This is not medical advice" and the number 112 for warning signs. **To reverse:** remove the helper and show specialties only.

## D-15 No medical data
This is the rule of the owner from the first brief. The prototype breaks it in the account, booking and doctor screens. MIG-01 removes it.

## D-17 Offline booking
The prototype can save a booking offline and send it later. Two people could then hold a confirmation for the same slot. Offline shows saved data only.

## D-18 Closed clinics
The privacy notice promises that a withdrawal ends the listing. Search shows only ACTIVE clinics, so a status of its own ends it at once. When the clinic gives the consent again it becomes PENDING, and an admin decides, also when it was suspended before. **To reverse:** let `Clinic.Reopen` return to the earlier status.

## D-19 Changes after the approval
FR-CLN-4 lets a clinic edit its own profile, and an admin has approved the address against the PIN code. So small corrections are public at once, and a move to another area is refused. When the centre of the PIN code is unknown, the distance cannot be checked and the change is accepted. **To make it stricter:** send the clinic back to PENDING in `Clinic.Change`.

## D-20 Consent of a doctor
A clinic types the details of a doctor, but it cannot agree for the doctor, and the listing is public. So the invitation goes out when the clinic adds the doctor, and an admin can approve only after the doctor has given the consent `staff_account`. Search then needs no extra check: a VERIFIED doctor always has a consent. A withdrawal makes the doctor CLOSED, as D-18 does for a clinic. **The cost:** a doctor who never opens the invitation is never listed. **To reverse:** drop the check of the consent in the approval of DOC-03.

## D-21 Consent for a clinic that an admin creates
Nobody can consent for someone else, so an admin does not send a notice version, and no consent is recorded. The owner gets the invitation, logs in, and gives `staff_account`. Seeding an area by hand therefore needs one step from each owner. **To reverse:** remove the consent check in `DecideClinicHandler`, after a lawyer has agreed to another basis.

## D-22 Correcting a registration
A doctor can work at several clinics. If a clinic could change the number, one clinic could take the doctor out of the search everywhere. So the doctor corrects it, and the clinic uploads the certificate. The name counts too, because the admin compares it with the certificate. **The cost:** a typing mistake of the clinic waits until the doctor has logged in, which the approval needs anyway (D-20). **To reverse:** let `CorrectRegistrationHandler` find the doctor through the link of the clinic.

## D-23 Rules of the day queue
A no-show closes a booking, and the patient gets no message about it. So a tap before the visit starts, or on the wrong date, would take a booking away without anybody noticing. Nothing opens again after its date, so an undo does not work across midnight. A booking that needs a new time stays open until the day ends and not only until its session ends, so the patient has longer to choose. **To reverse:** change `MoveInQueue` and `CloseAtDayEnd` in `Booking`, and publish `BOOKING_CANCELLED` in `CloseDayHandler`.

## D-24 Lost authenticator app
Without a way back, a clinic whose owner loses the phone is locked out for good. The setup of a new app asks for the password only, so a reset that kept the password would help whoever stole it. The person must therefore choose a new password with a link that only their mailbox gets. **The cost:** somebody who lost the phone and the mailbox at once cannot get back in without a new account. **To make it stricter:** give the endpoint `resetStaffTotp` the policy `rootAdmin`.

## D-12 Children
The DPDP Act needs verifiable consent from a parent for a child. The account belongs to an adult and the booking stores only a self or family flag. Confirm with a lawyer.
