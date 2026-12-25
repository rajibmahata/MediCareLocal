# The Existing App

Checked on 24 December 2026, at commit `5c49322` of `rajibmahata/MediCareLocal`, by reading the code and running it. Since then INFRA-02 moved the app to `frontend/`, so paths such as `src/` below are now `frontend/src/`, MIG-01 did the clean up in section 4, and MIG-02 put hooks between the screens and the data. `APPLICATION_STRUCTURE.md` describes them.

## 1. What it is

A React 19, Vite and Tailwind PWA with a small Express server, made in Google AI Studio. About 20,600 lines in `src/`. It is a **good prototype and not yet a product**.

| Check | Result |
|---|---|
| `bun install --frozen-lockfile` | Works. `npm install` stopped with an npm error in the same test, so use bun |
| `bun run lint` (types only, not strict) | Passes |
| `bun run test` | 115 of 115 pass |
| `bun run build` | Passes |
| `bun audit` | 20 known problems, 2 critical and 7 high |

## 2. Why it cannot serve real people yet

1. **Each browser has its own data.** This is still so in the demo build. The screens called `src/services/db.ts`, which saves to IndexedDB in the browser. A booking made on the phone of a patient never reaches the clinic. The screens do not call the Express API for clinics, doctors or bookings.
2. **The API has no login checks.** Tested on a private copy: without any login, `GET /api/bookings` returned names, phones and emails, and `PATCH /api/clinics/{id}/approve` approved a clinic. Export, erase and logs are open too.
3. **Logins are for demonstration.** The standard build has the real login since MIG-02. The OTP `123456` or `999999` always works, and the admin code `894021` is in the source.
4. **It stores medical data**, against the first rule of the product: blood group, allergies, family members with age and gender, "Symptoms / Notes" on a booking.
5. **The server keeps data in memory.** A restart loses everything.

Do not put it online for real people in this state.

## 3. What we keep, change and drop

| Part | Decision |
|---|---|
| Screens in `src/components/patient`, `clinic`, `doctor`, `admin`, `privacy` | **Keep**, clean and connect. Search, clinic and doctor pages for patients are connected and live in `src/features/search` |
| Look and colours in `src/index.css` | **Keep** as tokens |
| Texts in `src/services/i18n.ts` | **Keep** and extend. Most screens still have fixed English text |
| `src/utils/validation.ts`, `src/services/validation.ts` | **Merge** into one. Useful for forms. The server checks again |
| Notification drawer | **Keep**, fed by the real API |
| Fee, facilities, bio, education, awards and links | **Keep** as optional profile fields |
| Walk-in pass at the clinic | **Keep** for Phase 2, task BOOK-08 |
| Passkey login, `webAuthnService.ts` | **Park.** It works only in the browser today. A passkey needs checks on the server. Hide it in Phase 1 |
| Symptom helper | **Change**, see decision D-14 |
| `db.ts`, `seedData.ts`, `authService.ts`, `src/server/`, `server.ts` | **Replace** with .NET and MongoDB |
| Offline booking and sync queue | **Drop**, see decision D-17 |
| QA test runner, Swagger console, log simulation inside the app | **Drop** from the product |
| Package `@google/genai` | **Drop.** Nothing uses it |

## 4. Clean up list for MIG-01

**Medical data**
- [ ] `authService.ts`, `CustomerAuthView.tsx`, `CustomerAccountView.tsx`: blood group, allergies, family members with age and gender, emergency contact, "Family & Health Records".
- [ ] `BookingFlowModal.tsx`, `DoctorPortal.tsx`, `types/index.ts`, `db.ts`, `routes/bookings.ts`: notes, symptoms, age, gender. The reason why a doctor cancelled a session belongs to the session, not to the booking.
- [ ] `routes/triage.ts` and the 95 percent "confidence" of the helper.

**Filled in or skipped steps**
- [ ] `BookingFlowModal.tsx` starts with a sample name, phone and email, an OTP already filled in, `otpVerified` true and consent already ticked.
- [ ] Test codes are shown on screens and returned by the API.
- [ ] Anyone can change role with the tabs at the top, and can pick any doctor or clinic from a list.

**Names and content**
- [ ] Four names are used: MediCareLocal, CareLocal, MedLink and `react-example`. Use the configured name.
- [ ] Sample doctors and clinics have phone numbers in real Indian ranges, which may belong to real people. Replace them with clearly invented data.
- [ ] Pictures come from unsplash.com. Remove stock faces of doctors, and host the rest.

**PWA and accessibility**
- [ ] `icon-192.png` and `icon-512.png` are named in the manifest but do not exist, so installing may fail.
- [ ] `sw.js` lists source files that do not exist in a build, and saves every GET answer, including personal data from the API. Use the rules of `DESIGN_BRIEF.md` section 6.
- [ ] `user-scalable=no` stops people from zooming. Remove it, and `user-select: none` on all text.
- [ ] The imitation phone status bar and "PWA Standalone" label.

## 5. Rules in the prototype that differ from the PRD

Follow the PRD. These are the traps when a screen is connected.

| Topic | Prototype | PRD |
|---|---|---|
| Serial number | Random, `#SL-4089`, plus a token that is the count plus one, so it can repeat | Counter for doctor, clinic and date |
| New booking status | `waiting` | CONFIRMED. WAITING means that the patient has arrived |
| Reschedule by doctor | Puts every patient into one new slot without asking | Patient chooses a new time |
| Hold | Read, then write, with a lock in one process | One atomic update in MongoDB |
| Hide limit | 10 hidden at the same time, so showing one gives a hide back | 10 in total |
| Review | Any caller with any booking id | Own booking with status DONE |
| Session length | Fixed list of times, the chosen hours are ignored | Pattern of the doctor |
| Doctor joins | Can register alone, and default values fill missing fields | Added by a clinic, checked by an admin |
| Erase | Bookings only | All personal data |
| Status words | `approved`, `documents_submitted` | ACTIVE, PENDING, as in `WORKFLOWS.md` |

## 6. Order of the change

```mermaid
flowchart LR
  A[INFRA-02<br/>move to frontend] --> B[MIG-01<br/>clean]
  B --> C[UI-01<br/>shared parts, languages]
  B --> D[MIG-02<br/>data layer and login]
  C --> E[UI-02 to UI-07<br/>connect portal by portal]
  D --> E
  E --> F[MIG-03<br/>delete demo server]
```

The backend tasks run beside this. The demo keeps working until MIG-03, so there is always something to show.
