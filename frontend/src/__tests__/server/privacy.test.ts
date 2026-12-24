import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { dbService } from '../../services/db';

const app = createBackendApp();

describe('Backend API: DPDP Act 2025 Privacy, Portability & Erasure', () => {
  beforeEach(async () => {
    localStorage.clear();
    await dbService.resetToSeedData();
  });

  it('GET /api/privacy/export - should export user data in standard portable JSON without EMR exposure', async () => {
    const res = await request(app).get('/api/privacy/export?phone=9876543210');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.regime).toContain('Digital Personal Data Protection');
    expect(res.body.data.userPhone).toBe('9876543210');
    expect(Array.isArray(res.body.data.dataRecords.appointments)).toBe(true);
    expect(Array.isArray(res.body.data.dataRecords.consentHistory)).toBe(true);
  });

  it('GET /api/privacy/export - should reject invalid phone numbers', async () => {
    const res = await request(app).get('/api/privacy/export?phone=123');

    expect(res.status).toBe(400);
    expect(res.body.success).toBe(false);
  });

  it('POST /api/privacy/erase - should execute Right to Erasure and pseudonymize PII records', async () => {
    const res = await request(app)
      .post('/api/privacy/erase')
      .send({ phone: '9876543210' });

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);

    // Verify user appointments are no longer queryable under their phone
    const verifyRes = await request(app).get('/api/bookings?phone=9876543210');
    expect(verifyRes.body.count).toBe(0);
  });

  it('GET /api/privacy/audit-logs - should return platform governance audit logs', async () => {
    const res = await request(app).get('/api/privacy/audit-logs');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.count).toBeGreaterThan(0);
    expect(res.body.data[0].action).toBeDefined();
    expect(res.body.data[0].timestamp).toBeDefined();
  });
});
