import { describe, it, expect } from 'vitest';
import request from 'supertest';
import { APP_NAME } from '../../config';
import { createBackendApp } from '../../server/app';

const app = createBackendApp();

describe('Backend API: Health & Compliance Endpoints', () => {
  it('GET /api/health - should return 200 with DPDP 2025 compliance status and server uptime', async () => {
    const res = await request(app).get('/api/health');

    expect(res.status).toBe(200);
    expect(res.body.status).toBe('ok');
    expect(res.body.service).toContain(APP_NAME);
    expect(res.body.version).toBeDefined();
    expect(res.body.compliance.dpdpAct).toBe('2025-Compliant');
    expect(res.body.compliance.medicalEstablishmentAct).toBe('CEA-Verified');
    expect(res.body.compliance.nmcCode).toBe('NMC-Practitioner-Standard');
    expect(typeof res.body.uptimeSeconds).toBe('number');
  });

  it('GET /api/unknown-endpoint - should return 404 with structured JSON error', async () => {
    const res = await request(app).get('/api/non-existent-route');

    expect(res.status).toBe(404);
    expect(res.body.success).toBe(false);
    expect(res.body.error).toContain('not found');
  });
});
