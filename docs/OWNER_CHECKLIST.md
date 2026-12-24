# Owner Checklist

Things that only Rajib can do. Coding can start before these are finished, except where noted.

## Before the first booking tasks
- [x] Confirm D-13: keep your screens, and build the server in .NET with MongoDB. Confirmed on 24 December 2026.
- [ ] Confirm D-14: keep the specialty helper in its safe form, or remove it?
- [ ] Confirm D-01: time slots first, token queue in Phase 2?
- [ ] Confirm D-02: hidden reviews still count in the rating?

## Start early, because approval takes time
- [ ] Choose a messaging provider (D-11).
- [ ] Register the business and sender for SMS (DLT), then submit templates.
- [ ] Verify the business for WhatsApp, then submit templates.
- [ ] Book a lawyer for the privacy notice, consent text, retention periods and terms. The drafts of the notices are in `backend/src/MediCareLocal.Application/Privacy/Notices/`.

## Product
- [ ] Check the name MediCareLocal: domain, and the IP India register in classes 42 and 44.
- [ ] Decide whether the GitHub repository stays public. It is public today, so everyone can read the plans and code.
- [ ] Do not put the existing app online for real people. Its API has no login checks.
- [ ] Try ClinicWala as a patient and as a clinic.
- [ ] Talk to 10 clinics and 10 patients. Ask how they manage the queue today and whether anyone would tap a screen.
- [ ] Choose the launch area, 2 or 3 PIN codes (D-10).
- [ ] Download the India Post PIN code directory and import it, see `DEPLOYMENT.md`. Then check the locations of the launch area.
- [ ] Decide how the platform earns money (D-09).

## Before going live
- [ ] VPS in an India region, SSH key only.
- [ ] GitHub repository, branch protection on `main`, `production` environment with your approval.
- [ ] GitHub secrets listed in `DEPLOYMENT.md`.
- [ ] Backup storage outside the VPS.
- [ ] Fill the names in `runbooks/BREACH_RESPONSE.md` and run one practice.
- [ ] Hindi and Bengali text read by a native reader.
- [ ] 30 clinics agreed in the launch area.
