import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { dbService } from '../../services/db';

const app = createBackendApp();

describe('Backend API: Clinics Catalog & Governance Workflow', () => {
  beforeEach(async () => {
    localStorage.clear();
    await dbService.resetToSeedData();
  });

  it('GET /api/clinics - should return only approved clinics in public view', async () => {
    const res = await request(app).get('/api/clinics');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.count).toBeGreaterThan(0);
    expect(res.body.data.every((c: any) => c.status === 'approved')).toBe(true);
  });

  it('GET /api/clinics - should filter clinics by city and facility', async () => {
    const res = await request(app).get('/api/clinics?city=Bengaluru&facility=Pharmacy');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.every((c: any) => c.city.toLowerCase() === 'bengaluru')).toBe(true);
  });

  it('GET /api/clinics/:id - should return single clinic profile with doctor staff', async () => {
    const res = await request(app).get('/api/clinics/cln-001');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.id).toBe('cln-001');
    expect(Array.isArray(res.body.data.doctors)).toBe(true);
  });

  it('POST /api/clinics - should register a new clinic in pending status', async () => {
    const res = await request(app)
      .post('/api/clinics')
      .send({
        name: 'Apollo Sugar & Health Care',
        address: '80 Feet Road, Koramangala',
        pinCode: '560034',
        city: 'Bengaluru',
        phone: '08025539090',
        facilities: ['OPD', 'Pharmacy', 'Pathology'],
      });

    expect(res.status).toBe(201);
    expect(res.body.success).toBe(true);
    expect(res.body.data.status).toBe('pending');

    // Verify it is not visible in public approved query
    const publicRes = await request(app).get('/api/clinics');
    expect(publicRes.body.data.find((c: any) => c.id === res.body.data.id)).toBeUndefined();
  });

  it('PATCH /api/clinics/:id/approve - should allow Admin to approve a clinic', async () => {
    // 1. Create a clinic
    const createRes = await request(app)
      .post('/api/clinics')
      .send({
        name: 'Governed Clinic Test',
        address: '1st Cross, Jayanagar',
        pinCode: '560011',
        phone: '08026631100',
      });

    const clinicId = createRes.body.data.id;

    // 2. Admin approves it
    const approveRes = await request(app)
      .patch(`/api/clinics/${clinicId}/approve`)
      .send({ approvedBy: 'RootGovAdmin' });

    expect(approveRes.status).toBe(200);
    expect(approveRes.body.success).toBe(true);
    expect(approveRes.body.data.status).toBe('approved');

    // 3. Now verify it appears in public catalog
    const publicRes = await request(app).get('/api/clinics');
    expect(publicRes.body.data.find((c: any) => c.id === clinicId)).toBeDefined();
  });
});
