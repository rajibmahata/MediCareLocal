import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { dbService } from '../../services/db';

const app = createBackendApp();

describe('Backend API: Atomic Slot Holds, Concurrency & Booking Lifecycle', () => {
  beforeEach(async () => {
    localStorage.clear();
    await dbService.resetToSeedData();
  });

  describe('Slot Operations & Concurrency Mutex', () => {
    it('GET /api/slots - should return available OPD slots for doctor', async () => {
      const res = await request(app).get('/api/slots?doctorId=doc-001');

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.count).toBeGreaterThan(0);
      expect(res.body.data[0].doctorId).toBe('doc-001');
    });

    it('POST /api/slots/hold - should lock slot and return holdToken and expiry timestamp', async () => {
      const slots = await dbService.getSlotsByDoctor('doc-001');
      const openSlot = slots.find((s) => s.status === 'open') || slots[0];

      const res = await request(app)
        .post('/api/slots/hold')
        .send({ slotId: openSlot.id, ttlSeconds: 300 });

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.holdToken).toBeDefined();
      expect(res.body.expiresAt).toBeGreaterThan(Date.now());
    });

    it('POST /api/slots/hold - should reject concurrent duplicate hold requests (Race Condition Prevention)', async () => {
      const slots = await dbService.getSlotsByDoctor('doc-001');
      const openSlot = slots.find((s) => s.status === 'open') || slots[0];

      // Dispatch 2 concurrent hold attempts simultaneously
      const [resA, resB] = await Promise.all([
        request(app).post('/api/slots/hold').send({ slotId: openSlot.id, ttlSeconds: 300 }),
        request(app).post('/api/slots/hold').send({ slotId: openSlot.id, ttlSeconds: 300 }),
      ]);

      const oneSucceeded = (resA.status === 200 && resB.status === 409) || (resA.status === 409 && resB.status === 200);
      expect(oneSucceeded).toBe(true);

      const winning = resA.status === 200 ? resA : resB;
      const losing = resA.status === 409 ? resA : resB;

      expect(winning.body.holdToken).toBeDefined();
      expect(losing.body.error).toBeDefined();
    });

    it('POST /api/slots/release - should release held slot back to open status', async () => {
      const slots = await dbService.getSlotsByDoctor('doc-001');
      const openSlot = slots.find((s) => s.status === 'open') || slots[0];

      const holdRes = await request(app)
        .post('/api/slots/hold')
        .send({ slotId: openSlot.id, ttlSeconds: 300 });

      expect(holdRes.status).toBe(200);

      const releaseRes = await request(app)
        .post('/api/slots/release')
        .send({ slotId: openSlot.id, holdToken: holdRes.body.holdToken });

      expect(releaseRes.status).toBe(200);
      expect(releaseRes.body.success).toBe(true);

      // Verify slot is open again
      const refreshedSlot = await dbService.getSlotById(openSlot.id);
      expect(refreshedSlot?.status).toBe('open');
    });
  });

  describe('Appointment Booking & Queue Engine', () => {
    it('POST /api/bookings - should confirm appointment booking with valid holdToken and assign queue token', async () => {
      const slots = await dbService.getSlotsByDoctor('doc-001');
      const openSlot = slots.find((s) => s.status === 'open') || slots[0];

      // 1. Acquire hold
      const holdRes = await request(app)
        .post('/api/slots/hold')
        .send({ slotId: openSlot.id, ttlSeconds: 300 });

      expect(holdRes.status).toBe(200);
      const holdToken = holdRes.body.holdToken;

      // 2. Book appointment
      const bookRes = await request(app)
        .post('/api/bookings')
        .send({
          slotId: openSlot.id,
          holdToken,
          patientName: 'Ananya Deshmukh',
          patientPhone: '9845011992',
          patientEmail: 'ananya.d@example.com',
          notes: 'Routine health checkup',
          age: 32,
          gender: 'female',
        });

      expect(bookRes.status).toBe(201);
      expect(bookRes.body.success).toBe(true);
      expect(bookRes.body.booking.patientName).toBe('Ananya Deshmukh');
      expect(bookRes.body.booking.queueToken).toBeGreaterThanOrEqual(1);
      expect(bookRes.body.booking.serialNumber).toMatch(/^#SL-\d+/);
      expect(bookRes.body.booking.status).toBe('waiting');
    });

    it('POST /api/bookings - should reject booking when holdToken is invalid', async () => {
      const slots = await dbService.getSlotsByDoctor('doc-001');
      const openSlot = slots.find((s) => s.status === 'open') || slots[0];

      const bookRes = await request(app)
        .post('/api/bookings')
        .send({
          slotId: openSlot.id,
          holdToken: 'INVALID-TOKEN-999',
          patientName: 'Tester',
          patientPhone: '9845011992',
        });

      expect(bookRes.status).toBe(409);
      expect(bookRes.body.success).toBe(false);
    });

    it('GET /api/bookings?phone=... - should fetch patient appointment history', async () => {
      const res = await request(app).get('/api/bookings?phone=9876543210');

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.count).toBeGreaterThan(0);
      expect(res.body.data[0].patientPhone).toContain('98765 43210');
    });

    it('PATCH /api/bookings/:id/status - should update queue token status across operational stages', async () => {
      const bookings = await dbService.getBookings();
      const targetBooking = bookings[0];

      // In progress
      const progressRes = await request(app)
        .patch(`/api/bookings/${targetBooking.id}/status`)
        .send({ status: 'in_progress', operatorName: 'Dr. Sengupta Desk' });

      expect(progressRes.status).toBe(200);
      expect(progressRes.body.data.status).toBe('in_progress');

      // Done
      const doneRes = await request(app)
        .patch(`/api/bookings/${targetBooking.id}/status`)
        .send({ status: 'done', operatorName: 'Dr. Sengupta Desk' });

      expect(doneRes.status).toBe(200);
      expect(doneRes.body.data.status).toBe('done');
    });
  });
});
