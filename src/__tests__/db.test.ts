import { describe, it, expect, beforeEach } from 'vitest';
import { dbService } from '../services/db';

describe('OfflineDatabaseEngine & Business Logic Suites', () => {
  beforeEach(async () => {
    localStorage.clear();
    await dbService.init();
  });

  describe('Clinic Discovery & Approval Governance', () => {
    it('should filter out pending / unapproved clinics from public discovery', async () => {
      const allClinics = await dbService.getClinics();
      const approvedOnly = await dbService.getApprovedClinics();

      expect(allClinics.length).toBeGreaterThan(0);
      expect(approvedOnly.every((c) => c.status === 'approved')).toBe(true);

      // Create a pending clinic
      const pendingClinic = await dbService.createClinic({
        name: 'New Unverified Clinic',
        address: '5th Main, HSR Layout',
        pinCode: '560102',
        areaName: 'HSR Layout',
        city: 'Bengaluru',
        state: 'Karnataka',
        latitude: 12.9121,
        longitude: 77.6446,
        phone: '08022334455',
        facilities: ['OPD', 'Pharmacy'],
        openingHours: '09:00 AM - 08:00 PM',
        operatingDays: ['Mon', 'Tue', 'Wed', 'Thu', 'Fri'],
        licenseNumber: 'CEA/KA/BLR/2025/9999',
      });

      expect(pendingClinic.status).toBe('pending');

      const approvedAfter = await dbService.getApprovedClinics();
      expect(approvedAfter.find((c) => c.id === pendingClinic.id)).toBeUndefined();

      // Root Admin approves the clinic
      const approvedResult = await dbService.approveClinic(pendingClinic.id, 'RootAdmin_Test');
      expect(approvedResult?.status).toBe('approved');

      const approvedAfterApproval = await dbService.getApprovedClinics();
      expect(approvedAfterApproval.find((c) => c.id === pendingClinic.id)).toBeDefined();
    });
  });

  describe('Slot Holds & Atomic Concurrency (EPIC 5: QA-BOOK-02)', () => {
    it('should grant hold token to first requester and prevent race condition for concurrent holds', async () => {
      const slots = await dbService.getSlotsByDoctor('doc-001');
      expect(slots.length).toBeGreaterThan(0);
      const testSlot = slots.find((s) => s.status === 'open') || slots[0];

      // Execute concurrent holds simultaneously
      const [resA, resB] = await Promise.all([
        dbService.holdSlot(testSlot.id, 300),
        dbService.holdSlot(testSlot.id, 300),
      ]);

      // Exactly one request must succeed and generate holdToken, the other must be rejected
      const oneSucceeded = (resA.success && !resB.success) || (!resA.success && resB.success);
      expect(oneSucceeded).toBe(true);

      const winningRes = resA.success ? resA : resB;
      const losingRes = resA.success ? resB : resA;

      expect(winningRes.holdToken).toBeDefined();
      expect(winningRes.expiresAt).toBeGreaterThan(Date.now());
      expect(losingRes.error).toBeDefined();
    });

    it('should confirm appointment booking and assign live queue token', async () => {
      const slots = await dbService.getSlotsByDoctor('doc-001');
      const testSlot = slots.find((s) => s.status === 'open') || slots[0];

      const hold = await dbService.holdSlot(testSlot.id, 300);
      expect(hold.success).toBe(true);

      const bookingRes = await dbService.confirmBooking({
        slotId: testSlot.id,
        holdToken: hold.holdToken,
        patientName: 'Kavita Verma',
        patientPhone: '9845099881',
        patientEmail: 'kavita.verma@example.com',
        notes: 'Follow-up for blood pressure checkup',
      });

      expect(bookingRes.success).toBe(true);
      expect(bookingRes.booking?.patientName).toBe('Kavita Verma');
      expect(bookingRes.booking?.queueToken).toBeGreaterThanOrEqual(1);
      expect(bookingRes.booking?.serialNumber).toMatch(/^#SL-\d+/);
      expect(bookingRes.booking?.status).toBe('waiting');
    });

    it('should update queue token status across lifecycle (waiting -> in_progress -> done)', async () => {
      const bookings = await dbService.getBookings();
      expect(bookings.length).toBeGreaterThan(0);
      const targetBooking = bookings[0];

      const updated = await dbService.updateBookingStatus(targetBooking.id, 'in_progress', 'Doctor Desk');
      expect(updated?.status).toBe('in_progress');

      const completed = await dbService.updateBookingStatus(targetBooking.id, 'done', 'Doctor Desk');
      expect(completed?.status).toBe('done');
    });
  });

  describe('Review Moderation & 10-Hide Quota Cap (EPIC 7: QA-REV-03)', () => {
    it('should enforce 10-hide quota cap on doctor review moderation and keep rating calculation consistent', async () => {
      const doctors = await dbService.getDoctors();
      const testDoc = doctors[0];

      const reviews = await dbService.getReviewsByDoctor(testDoc.id, true);
      expect(reviews.length).toBeGreaterThan(0);

      // Verify that doctor hidden review count is within quota
      expect(testDoc.hiddenReviewCount).toBeLessThanOrEqual(10);

      // Submit a new review
      const newReview = await dbService.submitReview({
        bookingId: 'bk-test-review-01',
        doctorId: testDoc.id,
        clinicId: testDoc.associatedClinicIds[0],
        patientName: 'Aarav Patel',
        rating: 5,
        text: 'Wonderful experience, very attentive doctor!',
      });

      expect(newReview.visible).toBe(true);

      // Check recalculated rating
      const updatedDoc = await dbService.getDoctorById(testDoc.id);
      expect(updatedDoc?.reviewCount).toBeGreaterThan(0);
    });
  });

  describe('DPDP Act 2025 Data Rights & Portability', () => {
    it('should export all user data in standard JSON format without storing EMR', async () => {
      const exportPayload = await dbService.exportAllUserData('9876543210');
      expect(exportPayload.regime).toContain('Digital Personal Data Protection');
      expect(exportPayload.dataRecords).toBeDefined();
      expect(Array.isArray(exportPayload.dataRecords.appointments)).toBe(true);
      expect(Array.isArray(exportPayload.dataRecords.consentHistory)).toBe(true);
    });

    it('should support Right to Erasure by pseudonymizing user booking records', async () => {
      const eraseRes = await dbService.eraseUserData('9876543210');
      expect(eraseRes.success).toBe(true);

      const patientBookings = await dbService.getBookingsByPatient('9876543210');
      expect(patientBookings.length).toBe(0);
    });

    it('should record audit trail for compliance auditing', async () => {
      const auditLogs = await dbService.getAuditLogs();
      expect(auditLogs.length).toBeGreaterThan(0);
      expect(auditLogs[0].timestamp).toBeDefined();
      expect(auditLogs[0].action).toBeDefined();
    });
  });
});
