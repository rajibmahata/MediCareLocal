import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { dbService } from '../../services/db';
import { authService } from '../../services/authService';

const app = createBackendApp();

describe('Swagger & API Schema Validation Test Suite', () => {
  beforeEach(async () => {
    localStorage.clear();
    authService.resetToDemoProfiles();
    await dbService.resetToSeedData();
  });

  describe('OpenAPI 3.0.3 Specification Endpoint', () => {
    it('GET /api/docs/spec.json - should return valid OpenAPI 3.0.3 JSON document', async () => {
      const res = await request(app).get('/api/docs/spec.json');

      expect(res.status).toBe(200);
      expect(res.headers['content-type']).toContain('application/json');
      expect(res.body.openapi).toBe('3.0.3');
      expect(res.body.info).toBeDefined();
      expect(res.body.info.title).toContain('MediCareLocal');
      expect(res.body.info.version).toBe('1.0.0');
      expect(res.body.paths).toBeDefined();
      expect(Object.keys(res.body.paths).length).toBeGreaterThanOrEqual(15);
      expect(res.body.components.schemas).toBeDefined();
      expect(res.body.components.schemas.CreateBooking).toBeDefined();
      expect(res.body.components.schemas.HealthResponse).toBeDefined();
    });

    it('GET /api/docs/spec-validation - should confirm OpenAPI structural integrity with 0 issues', async () => {
      const res = await request(app).get('/api/docs/spec-validation');

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.valid).toBe(true);
      expect(res.body.issues).toHaveLength(0);
      expect(res.body.pathCount).toBeGreaterThan(10);
      expect(res.body.operationCount).toBeGreaterThan(15);
      expect(res.body.schemaCount).toBeGreaterThan(10);
    });
  });

  describe('Live Swagger Schema Validation Runner (POST /api/docs/validate)', () => {
    it('should validate a valid OTP request payload successfully', async () => {
      const res = await request(app)
        .post('/api/docs/validate')
        .send({
          endpoint: '/api/auth/otp/request',
          method: 'POST',
          payload: { phone: '9876543210' },
        });

      expect(res.status).toBe(200);
      expect(res.body.valid).toBe(true);
      expect(res.body.errors).toHaveLength(0);
      expect(res.body.validatedData.phone).toBe('9876543210');
    });

    it('should catch invalid Indian mobile numbers in OTP payload', async () => {
      const res = await request(app)
        .post('/api/docs/validate')
        .send({
          endpoint: '/api/auth/otp/request',
          method: 'POST',
          payload: { phone: '12345' },
        });

      expect(res.status).toBe(200);
      expect(res.body.valid).toBe(false);
      expect(res.body.errors.length).toBeGreaterThan(0);
      expect(res.body.errors[0].field).toBe('phone');
    });

    it('should validate complete doctor registration payload against Swagger schemas', async () => {
      const validDoctorPayload = {
        name: 'Dr. S. K. Mukherjee',
        phone: '9876543210',
        specialty: 'Orthopedics',
        registrationNumber: 'WBMC-49210',
        stateMedicalCouncil: 'West Bengal Medical Council',
        experienceYears: 12,
        consultationFee: 750,
        clinicId: 'c1',
        qualifications: ['MBBS', 'MS (Ortho)'],
        languages: ['English', 'Bengali', 'Hindi'],
        about: 'Joint replacement and sports trauma specialist.',
      };

      const res = await request(app)
        .post('/api/docs/validate')
        .send({
          endpoint: '/api/auth/doctor/register',
          method: 'POST',
          payload: validDoctorPayload,
        });

      expect(res.status).toBe(200);
      expect(res.body.valid).toBe(true);
      expect(res.body.errors).toHaveLength(0);
    });

    it('should reject doctor registration with consultation fee exceeding legal platform maximum', async () => {
      const invalidFeePayload = {
        name: 'Dr. Excessive Fee',
        phone: '9876543210',
        specialty: 'Surgery',
        registrationNumber: 'NMC-99210',
        stateMedicalCouncil: 'NMC',
        experienceYears: 10,
        consultationFee: 999999, // Exceeds 25000 max
        clinicId: 'c1',
        qualifications: ['MBBS'],
        languages: ['English'],
      };

      const res = await request(app)
        .post('/api/docs/validate')
        .send({
          endpoint: '/api/auth/doctor/register',
          method: 'POST',
          payload: invalidFeePayload,
        });

      expect(res.status).toBe(200);
      expect(res.body.valid).toBe(false);
      expect(res.body.errors.some((e: any) => e.field === 'consultationFee')).toBe(true);
    });

    it('should validate CreateBooking schema requiring DPDP Act consent', async () => {
      const validBookingPayload = {
        slotId: 's101',
        holdToken: 'hold_sample_abc',
        patientName: 'Kunal Ray',
        patientPhone: '9876543210',
        patientAge: 42,
        patientGender: 'male',
        symptoms: 'Fever and cold',
        dpdpConsentAccepted: true,
      };

      const res = await request(app)
        .post('/api/docs/validate')
        .send({
          endpoint: '/api/bookings',
          method: 'POST',
          payload: validBookingPayload,
        });

      expect(res.status).toBe(200);
      expect(res.body.valid).toBe(true);
    });

    it('should reject CreateBooking schema if DPDP Act consent is false or missing', async () => {
      const nonConsentedPayload = {
        slotId: 's101',
        holdToken: 'hold_sample_abc',
        patientName: 'Kunal Ray',
        patientPhone: '9876543210',
        dpdpConsentAccepted: false,
      };

      const res = await request(app)
        .post('/api/docs/validate')
        .send({
          endpoint: '/api/bookings',
          method: 'POST',
          payload: nonConsentedPayload,
        });

      expect(res.status).toBe(200);
      expect(res.body.valid).toBe(false);
      expect(res.body.errors.some((e: any) => e.field === 'dpdpConsentAccepted')).toBe(true);
    });

    it('should return 404 for unregistered validation endpoints with helpful diagnostics', async () => {
      const res = await request(app)
        .post('/api/docs/validate')
        .send({
          endpoint: '/api/unknown/endpoint',
          method: 'POST',
          payload: {},
        });

      expect(res.status).toBe(404);
      expect(res.body.valid).toBe(false);
      expect(res.body.supportedEndpoints).toBeDefined();
      expect(res.body.supportedEndpoints.length).toBeGreaterThan(0);
    });
  });

  describe('Live API Route Validation Enforcement', () => {
    it('POST /api/auth/otp/request - should enforce Indian mobile number format at runtime', async () => {
      const invalidRes = await request(app)
        .post('/api/auth/otp/request')
        .send({ phone: '123' });

      expect(invalidRes.status).toBe(400);
      expect(invalidRes.body.success).toBe(false);

      const validRes = await request(app)
        .post('/api/auth/otp/request')
        .send({ phone: '9876543210' });

      expect(validRes.status).toBe(200);
      expect(validRes.body.success).toBe(true);
    });

    it('POST /api/triage/assess - should enforce minimum symptom description length', async () => {
      const shortRes = await request(app)
        .post('/api/triage/assess')
        .send({ symptoms: 'a' });

      expect(shortRes.status).toBe(400);
      expect(shortRes.body.success).toBe(false);

      const validRes = await request(app)
        .post('/api/triage/assess')
        .send({ symptoms: 'Chest pain and blood pressure palpitation' });

      expect(validRes.status).toBe(200);
      expect(validRes.body.success).toBe(true);
      expect(validRes.body.data.categoryName).toBe('Cardiologist');
      expect(validRes.body.data.suggestedCategoryId).toBe('cat-cardio');
    });

    it('POST /api/reviews - should reject ratings outside 1.0 - 5.0 range', async () => {
      const invalidRatingRes = await request(app)
        .post('/api/reviews')
        .send({
          doctorId: 'doc-1',
          patientName: 'Pooja Roy',
          patientPhone: '9876543210',
          rating: 6.5,
          text: 'Great doctor',
        });

      expect(invalidRatingRes.status).toBe(400);
      expect(invalidRatingRes.body.success).toBe(false);
    });
  });
});
