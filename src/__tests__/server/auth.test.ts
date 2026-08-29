import { describe, it, expect, beforeEach } from 'vitest';
import request from 'supertest';
import { createBackendApp } from '../../server/app';
import { authService } from '../../services/authService';

const app = createBackendApp();

describe('Backend API: Multi-Entity Authentication & Onboarding', () => {
  beforeEach(() => {
    localStorage.clear();
    authService.resetToDemoProfiles();
  });

  describe('Customer (Patient) OTP Endpoints', () => {
    it('POST /api/auth/otp/send - should accept valid 10-digit Indian phone number', async () => {
      const res = await request(app)
        .post('/api/auth/otp/send')
        .send({ phone: '+91 98765 43210' });

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.testOtp).toBe('123456');
    });

    it('POST /api/auth/otp/send - should reject invalid mobile number', async () => {
      const res = await request(app)
        .post('/api/auth/otp/send')
        .send({ phone: '12345' });

      expect(res.status).toBe(400);
      expect(res.body.success).toBe(false);
      expect(res.body.error).toBeDefined();
    });

    it('POST /api/auth/otp/verify - should authenticate existing customer with test OTP 123456', async () => {
      const res = await request(app)
        .post('/api/auth/otp/verify')
        .send({ phone: '9876543210', otp: '123456' });

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.user.name).toBe('Rahul Sharma');
      expect(res.body.isNewUser).toBe(false);
    });

    it('POST /api/auth/otp/verify - should provision new customer account when phone is unregistered', async () => {
      const res = await request(app)
        .post('/api/auth/otp/verify')
        .send({ phone: '9845012399', otp: '123456', name: 'Pooja Hegde' });

      expect(res.status).toBe(201);
      expect(res.body.success).toBe(true);
      expect(res.body.user.name).toBe('Pooja Hegde');
      expect(res.body.isNewUser).toBe(true);
    });

    it('POST /api/auth/otp/verify - should reject invalid OTP', async () => {
      const res = await request(app)
        .post('/api/auth/otp/verify')
        .send({ phone: '9876543210', otp: '000000' });

      expect(res.status).toBe(401);
      expect(res.body.success).toBe(false);
    });
  });

  describe('Doctor Authentication & Registration Endpoints', () => {
    it('POST /api/auth/doctor/login - should authenticate doctor with council credentials', async () => {
      const res = await request(app)
        .post('/api/auth/doctor/login')
        .send({ phone: '9820011223', regNumber: 'KMC/2012/89402' });

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.user.role).toBe('doctor');
      expect(res.body.user.name).toContain('Dr. Arisudan Sengupta');
    });

    it('POST /api/auth/doctor/register - should validate registration number and create doctor profile', async () => {
      const res = await request(app)
        .post('/api/auth/doctor/register')
        .send({
          name: 'Dr. Suresh Ranganathan',
          phone: '9845077123',
          email: 'dr.suresh@apollo.in',
          regNumber: 'KMC/2019/99120',
          qualification: 'MBBS, MD (Cardiology)',
          specialization: 'Cardiologist',
          experienceYears: 14,
          consultationFee: 800,
          languages: ['English', 'Kannada', 'Tamil'],
        });

      expect(res.status).toBe(201);
      expect(res.body.success).toBe(true);
      expect(res.body.user.regNumber).toBe('KMC/2019/99120');
      expect(res.body.user.consultationFee).toBe(800);
    });

    it('POST /api/auth/doctor/register - should reject negative consultation fee', async () => {
      const res = await request(app)
        .post('/api/auth/doctor/register')
        .send({
          name: 'Dr. Invalid Fee',
          phone: '9845077123',
          regNumber: 'KMC/2019/99120',
          consultationFee: -500,
        });

      expect(res.status).toBe(400);
      expect(res.body.success).toBe(false);
    });
  });

  describe('Clinic Establishment Endpoints', () => {
    it('POST /api/auth/clinic/login - should authenticate clinic front desk', async () => {
      const res = await request(app)
        .post('/api/auth/clinic/login')
        .send({ phone: '08025531001' });

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.user.role).toBe('clinic');
    });

    it('POST /api/auth/clinic/register - should register clinic and validate PIN code', async () => {
      const res = await request(app)
        .post('/api/auth/clinic/register')
        .send({
          name: 'Indiranagar Family Polyclinic',
          phone: '08025251122',
          pinCode: '560038',
          clinicRegistrationNumber: 'CEA/KA/BLR/2025/1102',
          address: '100 Feet Rd, HAL 2nd Stage',
          facilities: ['Pharmacy', 'ECG', 'Pathology'],
        });

      expect(res.status).toBe(201);
      expect(res.body.success).toBe(true);
      expect(res.body.user.name).toBe('Indiranagar Family Polyclinic');
    });

    it('POST /api/auth/clinic/register - should reject invalid PIN code', async () => {
      const res = await request(app)
        .post('/api/auth/clinic/register')
        .send({
          name: 'Invalid Clinic',
          pinCode: '56003',
        });

      expect(res.status).toBe(400);
      expect(res.body.success).toBe(false);
    });
  });

  describe('Admin Platform Governance MFA', () => {
    it('POST /api/auth/admin/mfa - should authenticate admin with valid TOTP 894021', async () => {
      const res = await request(app)
        .post('/api/auth/admin/mfa')
        .send({ mfaCode: '894021' });

      expect(res.status).toBe(200);
      expect(res.body.success).toBe(true);
      expect(res.body.user.role).toBe('admin');
    });

    it('POST /api/auth/admin/mfa - should reject invalid MFA codes', async () => {
      const res = await request(app)
        .post('/api/auth/admin/mfa')
        .send({ mfaCode: '000000' });

      expect(res.status).toBe(401);
      expect(res.body.success).toBe(false);
    });
  });
});
