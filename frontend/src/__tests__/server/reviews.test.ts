import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { dbService } from '../../services/db';

const app = createBackendApp();

describe('Backend API: Doctor Reviews & 10-Hide Quota Moderation', () => {
  beforeEach(async () => {
    localStorage.clear();
    await dbService.resetToSeedData();
  });

  it('GET /api/reviews?doctorId=... - should return published patient reviews for doctor', async () => {
    const res = await request(app).get('/api/reviews?doctorId=doc-001');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.count).toBeGreaterThan(0);
    expect(res.body.data[0].rating).toBeGreaterThanOrEqual(1);
    expect(res.body.data[0].rating).toBeLessThanOrEqual(5);
  });

  it('POST /api/reviews - should publish a valid patient review and update rating score', async () => {
    const res = await request(app)
      .post('/api/reviews')
      .send({
        bookingId: 'bk-new-review-99',
        doctorId: 'doc-001',
        clinicId: 'cln-001',
        patientName: 'Subhashish Bose',
        rating: 5,
        text: 'Extremely polite doctor, gave ample time to explain my cardiology report.',
      });

    expect(res.status).toBe(201);
    expect(res.body.success).toBe(true);
    expect(res.body.data.rating).toBe(5);
    expect(res.body.data.visible).toBe(true);
  });

  it('POST /api/reviews - should reject invalid rating out of 1-5 range', async () => {
    const res = await request(app)
      .post('/api/reviews')
      .send({
        bookingId: 'bk-test-01',
        doctorId: 'doc-001',
        clinicId: 'cln-001',
        rating: 6,
        text: 'Too high rating test',
      });

    expect(res.status).toBe(400);
    expect(res.body.success).toBe(false);
  });

  it('PATCH /api/reviews/:id/toggle-hide - should allow doctor to hide review while under the 10-hide quota cap', async () => {
    const reviews = await dbService.getReviewsByDoctor('doc-001', true);
    const targetReview = reviews[0];

    const res = await request(app)
      .patch(`/api/reviews/${targetReview.id}/toggle-hide`)
      .send({
        doctorId: 'doc-001',
        reason: 'Irrelevant spam comment',
      });

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.maxAllowed).toBe(10);
    expect(res.body.currentHiddenCount).toBeLessThanOrEqual(10);
  });
});
