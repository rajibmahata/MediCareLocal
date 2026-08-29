import { describe, it, expect, beforeEach } from 'vitest';
import { authService, DEMO_PRESET_PROFILES } from '../services/authService';

describe('AuthService Multi-Entity Engine', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  describe('Customer (Patient) Authentication & Onboarding', () => {
    it('should login existing customer by registered phone or email', () => {
      const res = authService.loginCustomer('9876543210');
      expect(res.success).toBe(true);
      expect(res.user?.role).toBe('patient');
      expect(res.user?.name).toBe('Rahul Sharma');
      expect(authService.getCurrentUser().id).toBe('pat-001');
    });

    it('should register a new customer with full demographic and medical profile', () => {
      const newCustomer = authService.registerCustomer({
        name: 'Sunita Mehra',
        phone: '9845099887',
        email: 'sunita.mehra@example.com',
        age: 42,
        gender: 'Female',
        bloodGroup: 'B+',
        allergies: 'Aspirin',
        medicalHistory: 'Type 2 Diabetes',
        address: '14th Cross, Malleshwaram',
        pinCode: '560003',
      });

      expect(newCustomer.id).toContain('pat-');
      expect(newCustomer.name).toBe('Sunita Mehra');
      expect(newCustomer.bloodGroup).toBe('B+');
      expect(newCustomer.allergies).toBe('Aspirin');
      expect(authService.getCurrentUser().name).toBe('Sunita Mehra');

      // Verify customer can login again
      const loginRes = authService.loginCustomer('9845099887');
      expect(loginRes.success).toBe(true);
      expect(loginRes.user?.name).toBe('Sunita Mehra');
    });

    it('should allow customer to update their profile and add family dependents', () => {
      authService.loginCustomer('9876543210');
      const currentUser = authService.getCurrentUser();

      const updated = authService.updateCurrentUser({
        allergies: 'Penicillin, Shellfish',
        dependents: [
          ...(currentUser.dependents || []),
          {
            id: 'dep-test-1',
            name: 'Ananya Sharma',
            relation: 'Daughter',
            age: 4,
            gender: 'Female',
            bloodGroup: 'O+',
          },
        ],
      });

      expect(updated.allergies).toBe('Penicillin, Shellfish');
      expect(updated.dependents?.length).toBeGreaterThanOrEqual(3);
    });
  });

  describe('Doctor (Practitioner) Authentication & Onboarding', () => {
    it('should login doctor with phone, email, or NMC registration number', () => {
      const res = authService.loginDoctor('9820011223', 'KMC/2012/89402');
      expect(res.success).toBe(true);
      expect(res.user?.role).toBe('doctor');
      expect(res.user?.name).toContain('Dr. Arisudan Sengupta');
    });

    it('should register a new doctor with clinical credentials and specialty', () => {
      const newDoc = authService.registerDoctorUser({
        name: 'Dr. Vivek Nair',
        phone: '9845012340',
        email: 'dr.vivek@orthocare.in',
        regNumber: 'KMC/2018/77210',
        qualification: 'MBBS, MS (Orthopaedics)',
        specialization: 'Orthopaedic Surgeon',
        experienceYears: 12,
        consultationFee: 750,
        languages: ['English', 'Hindi', 'Malayalam'],
        associatedClinicId: 'cln-001',
      });

      expect(newDoc.role).toBe('doctor');
      expect(newDoc.regNumber).toBe('KMC/2018/77210');
      expect(newDoc.consultationFee).toBe(750);
      expect(authService.getCurrentUser().id).toBe(newDoc.id);
    });
  });

  describe('Clinic (Establishment) Authentication & Onboarding', () => {
    it('should login clinic front desk with landline or email', () => {
      const res = authService.loginClinic('08025531001');
      expect(res.success).toBe(true);
      expect(res.user?.role).toBe('clinic');
      expect(res.user?.clinicRegistrationNumber).toBe('CEA/KA/BLR/2024/0981');
    });

    it('should register a new clinic establishment with CEA license and facilities', () => {
      const newClinic = authService.registerClinicUser({
        name: 'MedPlus Multispecialty Clinic',
        phone: '08026789000',
        email: 'desk@medpluscare.in',
        clinicRegistrationNumber: 'CEA/KA/BLR/2025/4412',
        address: '22nd Main, JP Nagar 5th Phase',
        pinCode: '560078',
        facilities: ['Pharmacy', 'X-Ray', 'Sample Collection'],
        chamberCount: 5,
        openingHours: '08:00 AM - 10:00 PM',
      });

      expect(newClinic.role).toBe('clinic');
      expect(newClinic.clinicRegistrationNumber).toBe('CEA/KA/BLR/2025/4412');
      expect(newClinic.chamberCount).toBe(5);
      expect(authService.getCurrentUser().name).toBe('MedPlus Multispecialty Clinic');
    });
  });

  describe('Admin (Platform Governance) Authentication', () => {
    it('should authenticate admin with valid TOTP MFA code 894021', () => {
      const validRes = authService.loginAdmin('894021');
      expect(validRes.success).toBe(true);
      expect(validRes.user?.role).toBe('admin');
      expect(validRes.user?.mfaVerified).toBe(true);
    });

    it('should reject invalid MFA codes for admin portal access', () => {
      const invalidRes = authService.loginAdmin('111111');
      expect(invalidRes.success).toBe(false);
      expect(invalidRes.error).toContain('Invalid MFA TOTP Code');
    });
  });

  describe('Persona Switching & Listener Subscription', () => {
    it('should notify subscribers when switching personas or updating state', () => {
      let notifiedUser = null;
      const unsubscribe = authService.subscribe((user) => {
        notifiedUser = user;
      });

      authService.switchProfile(DEMO_PRESET_PROFILES[3]); // Dr. Ananya Roy
      expect(notifiedUser).toBeDefined();
      expect((notifiedUser as any)?.name).toContain('Dr. Ananya Roy');

      unsubscribe();
    });
  });
});
