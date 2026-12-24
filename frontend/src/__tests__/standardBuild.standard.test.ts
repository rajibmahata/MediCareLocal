import request from 'supertest';
import { describe, expect, it } from 'vitest';
import { createBackendApp } from '../server/app';
import { authService } from '../services/authService';
import { dbService } from '../services/db';
import { isCodeCorrect } from '../services/verification';
import { validation } from '../utils/validation';

// The build people get. Demo people, the demo code and the demo API exist only in the demo build.

describe('standard build', () => {
  it('knows no demo person and lets nobody in with a test code', () => {
    expect(authService.getCurrentUser()).toBeNull();
    expect(authService.getAllUsers()).toEqual([]);
    expect(isCodeCorrect('123456')).toBe(false);
    expect(authService.loginAdmin('admin@example.com', '123456').success).toBe(false);
    authService.viewAsDemoPerson('admin-001');
    expect(authService.getCurrentUser()).toBeNull();
  });

  it('starts with specialties and without invented clinics, doctors or bookings', async () => {
    expect((await dbService.getCategories()).length).toBeGreaterThan(0);
    expect(await dbService.getClinics()).toEqual([]);
    expect(await dbService.getDoctors()).toEqual([]);
    expect(await dbService.getBookings()).toEqual([]);
  });

  it('refuses the invented phone numbers', () => {
    expect(validation.phone('0000000001').isValid).toBe(false);
  });

  it('answers only the health check', async () => {
    const app = createBackendApp();
    expect((await request(app).get('/api/health')).status).toBe(200);
    for (const path of ['/api/bookings', '/api/clinics', '/api/logs', '/api/docs/spec.json', '/api/privacy/export?phone=0000000001']) {
      expect((await request(app).get(path)).status).toBe(404);
    }
    expect((await request(app).post('/api/auth/admin/mfa').send({ username: 'admin@example.com', mfaCode: '123456' })).status).toBe(404);
  });
});
