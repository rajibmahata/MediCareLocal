# Design Brief

**The existing app is the design source.** Its screens, colours and layout stay. This brief adds what is missing: states, languages, accessibility, and the places where a screen must change to follow the PRD. Where the look differs, the app wins. Where a business rule differs, the PRD wins. The Stitch project needs a Google login and was not reviewed.

## 1. Direction

Calm, clear and quick. The person may be worried and in a hurry, on a small phone, in bright light.

- One main action on each screen.
- Large touch targets, 48 px or more.
- Plain words. "Pick a time", not "Select appointment slot".
- Real information first: is the doctor free, where, and when.
- No stock photos of doctors, no fake reviews, no pressure messages such as "Only 1 left".

## 2. Tokens

Taken from `src/index.css`. Dark mode is not part of Phase 1.

| Token | Value | Use |
|---|---|---|
| `--color-primary` | #003d9b | Main buttons |
| `--color-primary-container` | #0052cc | Selected, focus |
| `--color-secondary` | #006c49 | Brand green, verified, confirmed |
| `--color-status-pending` | #D97706 | Waiting, needs action. Use a darker shade for text |
| `--color-status-error` | #DC2626 | Cancel, error |
| `--color-status-held` | #7C3AED | Held slot |
| `--color-surface` | #f8f9ff | Page |
| `--color-clinical-white` | #FFFFFF | Card |
| `--color-on-surface` | #0b1c30 | Text |
| `--color-on-surface-variant` | #434654 | Second level text |

- Many components use Tailwind teal and slate classes directly. Move them to tokens when a screen is touched. One main action colour for each screen.
- Font: Inter for Latin. Inter has no Hindi, Bengali, Tamil or Telugu letters, so add the Noto Sans family for those. Host the fonts with the app, not from Google.
- Sizes: 14, 16, 18, 22, 28. Body is 16.
- Smallest text is 14. The prototype often uses less.
- Line height 1.6 for Indian scripts.
- Spacing in steps of 4. Radius 8 for controls and 12 for cards.
- Text contrast 4.5 to 1 or better, checked by axe.

## 3. Screens

### Patient, mobile first
| ID | Screen | Contents | Special states |
|---|---|---|---|
| P1 | Home | One search box for PIN or area, use my location, popular specialties | Location refused |
| P2 | Results | Clinic cards: name, distance, doctors, specialties, next free time. Filters in a bottom sheet | No clinic here: show nearest areas |
| P3 | Clinic | Address, map, hours, call button, doctor list | Closed today |
| P4 | Doctor | Verified mark, qualification, registration number, languages, rating with hidden count, days and times | No free time: next available date |
| P5 | Hold and login | Chosen time, countdown, name, email, phone, OTP | Hold expired, time just taken |
| P6 | Confirmed | Large serial number, date, time, address, add to calendar, directions | |
| P7 | My bookings | Upcoming and past, cancel, reschedule | Needs a new time shown first |
| P8 | Review | Stars, optional text, warning about medical details | Already reviewed |
| P9 | Privacy | What we hold, consent switches, export, erase | |
| P10 | Support | New ticket, my tickets | |

### Clinic, phone and tablet
| ID | Screen | Contents |
|---|---|---|
| C1 | Register | Four short steps, saved as a draft on the device |
| C2 | Status | Pending, rejected with reason and a fix button |
| C3 | Today | **The most used screen.** One list for each doctor, large In, Out and No-show buttons, undo for 10 seconds |
| C4 | Doctors | List, add, link existing, verification state |
| C5 | Sessions | Weekly pattern, one-time changes |
| C6 | Reviews | Reply, hide, "7 of 10 hides used" |
| C7 | Profile and staff | |

### Doctor
| ID | Screen | Contents |
|---|---|---|
| D1 | Today | Sessions at each clinic, number of bookings |
| D2 | Calendar | Week view, colour for each clinic, add, cancel. Shows how many patients a change affects **before** saving |
| D3 | Clinics | Linked clinics, requests to accept |
| D4 | Reviews | Same as C6 |
| D5 | Profile | Verified fields are locked |

### Admin, desktop first
| ID | Screen | Contents |
|---|---|---|
| A1 | Queue | Clinics and doctors waiting, oldest first, age against 48 hours |
| A2 | Decision | Submitted data beside the certificate, approve, reject with reason |
| A3 | Clinics and doctors | Search, suspend, restore, create |
| A4 | Settings | Categories, limits, languages, templates |
| A5 | Admins | Create, permissions |
| A6 | Audit | Filters, no personal values |
| A7 | Support and data requests | Queue with due dates |
| A8 | Failed messages | Retry |

### Where each screen is today

| Screen | File in the existing app | Must change |
|---|---|---|
| P1, P2 | `patient/PatientHome.tsx` | Symptom box follows D-14. Real location and results |
| P3 | `patient/ClinicDetailView.tsx` | |
| P4 | `patient/DoctorDetailView.tsx` | Show the hidden review count. Times before links and awards |
| P5, P6 | `patient/BookingFlowModal.tsx` | No filled in person, OTP or consent. Remove notes |
| P7, P8 | `patient/MyBookingsView.tsx` | |
| P9 | `privacy/PrivacyConsentCenter.tsx` | |
| Account | `patient/CustomerAccountView.tsx`, `auth/CustomerAuthView.tsx` | Remove blood group, allergies and records |
| C1, C2 | `clinic/ClinicRegistrationModal.tsx`, `auth/ClinicAuthView.tsx` | |
| C3 to C7 | `clinic/ClinicPortal.tsx`, `clinic/AddDoctorModal.tsx` | Clinic comes from login, not from a list |
| D1 to D5 | `doctor/DoctorPortal.tsx` | Split the file. Remove "Symptoms / Notes". Doctor comes from login |
| A1 to A8 | `admin/AdminPortal.tsx`, `admin/ApplicationLogsConsole.tsx` | |
| Shell | `pwa/NativeAppShell.tsx` | Remove the role tabs, imitation status bar and test tools. Role comes from login |

## 4. Every screen needs

Loading (skeleton), empty with a next step, error with retry, offline, and success. Also a long name in Bengali, a 320 px width, 200 percent zoom, and keyboard use.

## 5. Components

Button, TextField, OtpInput, SearchBox, FilterSheet, ClinicCard, DoctorCard, VerifiedMark, RatingSummary, DayStrip, SlotGrid, HoldTimer, SerialTicket, StatusBadge, QueueRow, ConfirmDialog, Toast, EmptyState, LanguageSwitch, WeekCalendar.

Status always uses words or an icon as well as colour.

## 6. PWA

- Install prompt after the first booking, not on the first visit.
- Saved for offline: app shell, last search, viewed clinics, my bookings.
- Never saved: availability, admin data, another person on a shared device after logout.
- When a new version is ready, show "Update available". Never reload during a booking.
