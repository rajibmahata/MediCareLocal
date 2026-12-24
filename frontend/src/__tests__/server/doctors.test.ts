import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { dbService } from '../../services/db';

const app = createBackendApp();

describe('Backend API: Doctors Directory & Search', () => {
  beforeEach(async () => {
    localStorage.clear();
    await dbService.resetToSeedData();
  });

  it('GET /api/doctors - should list all doctors with category and specialty attributes', async () => {
    const res = await request(app).get('/api/doctors');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.count).toBeGreaterThan(0);
    expect(res.body.data[0].registrationNumber).toBeDefined();
  });

  it('GET /api/doctors - should filter by categoryId', async () => {
    const res = await request(app).get('/api/doctors?categoryId=cat-cardio');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.every((d: any) => d.categoryId === 'cat-cardio')).toBe(true);
  });

  it('GET /api/doctors - should search doctor name by query', async () => {
    const res = await request(app).get('/api/doctors?search=Rajesh');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.length).toBeGreaterThan(0);
    expect(res.body.data[0].name).toContain('Rajesh');
  });

  it('GET /api/doctors/:id - should return single doctor profile along with slots and reviews', async () => {
    const res = await request(app).get('/api/doctors/doc-001');

    expect(res.status).toBe(200);
    expect(res.body.success).toBe(true);
    expect(res.body.data.id).toBe('doc-001');
    expect(Array.isArray(res.body.data.slots)).toBe(true);
    expect(Array.isArray(res.body.data.reviews)).toBe(true);
  });

  it('GET /api/doctors/:id - should return 404 for nonexistent doctor', async () => {
    const res = await request(app).get('/api/doctors/non-existent-doc-999');

    expect(res.status).toBe(404);
    expect(res.body.success).toBe(false);
  });
});
