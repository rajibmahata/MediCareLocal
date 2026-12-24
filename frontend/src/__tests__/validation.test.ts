import { describe, it, expect } from 'vitest';
import { validation, withDoctorTitle } from '../utils/validation';
import { validators } from '../services/validation';

describe('Comprehensive Validation Utilities (utils/validation.ts & services/validation.ts)', () => {
  describe('Indian Mobile Phone Validation', () => {
    it('should accept valid 10-digit Indian mobile numbers starting with 6, 7, 8, 9', () => {
      expect(validation.isValidIndianMobile('9876543210').isValid).toBe(true);
      expect(validation.isValidIndianMobile('8123456789').isValid).toBe(true);
      expect(validation.isValidIndianMobile('7012345678').isValid).toBe(true);
      expect(validation.isValidIndianMobile('6301234567').isValid).toBe(true);
      expect(validators.isValidIndianMobile('9876543210').isValid).toBe(true);
    });

    it('should accept formatted phone numbers with +91, leading 0, and hyphens', () => {
      expect(validation.isValidIndianMobile('+91 98765 43210').isValid).toBe(true);
      expect(validation.isValidIndianMobile('+91-9876543210').isValid).toBe(true);
      expect(validation.isValidIndianMobile('09876543210').isValid).toBe(true);
      expect(validators.isValidIndianMobile('+919876543210').isValid).toBe(true);
    });

    it('should reject invalid numbers starting with 0-5 without valid prefix or wrong lengths', () => {
      expect(validation.isValidIndianMobile('5123456789').isValid).toBe(false);
      expect(validation.isValidIndianMobile('12345').isValid).toBe(false);
      expect(validation.isValidIndianMobile('987654321000').isValid).toBe(false);
      expect(validation.isValidIndianMobile('').isValid).toBe(false);
      expect(validation.isValidIndianMobile('abcdefghij').isValid).toBe(false);
    });
  });

  describe('Email Validation', () => {
    it('should accept valid RFC standard email formats', () => {
      expect(validation.isValidEmail('patient.sharma@example.com').isValid).toBe(true);
      expect(validation.isValidEmail('doctor+cardio@apollo.org.in').isValid).toBe(true);
      expect(validators.isValidEmail('admin@carelocal.in').isValid).toBe(true);
    });

    it('should handle optional email fields when empty', () => {
      expect(validation.isValidEmail('', false).isValid).toBe(true);
      expect(validation.isValidEmail('   ', false).isValid).toBe(true);
      expect(validators.isValidEmail('', false).isValid).toBe(true);
    });

    it('should reject invalid email formats or missing required email', () => {
      expect(validation.isValidEmail('', true).isValid).toBe(false);
      expect(validation.isValidEmail('invalid-email-at-domain').isValid).toBe(false);
      expect(validation.isValidEmail('@nodomain.com').isValid).toBe(false);
      expect(validation.isValidEmail('user@').isValid).toBe(false);
    });
  });

  describe('Indian PIN Code Validation', () => {
    it('should accept valid 6-digit postal PIN codes', () => {
      expect(validation.isValidPinCode('560034').isValid).toBe(true);
      expect(validation.isValidPinCode('110001').isValid).toBe(true);
      expect(validation.isValidPinCode('700001').isValid).toBe(true);
      expect(validators.isValidPinCode('560038').isValid).toBe(true);
    });

    it('should reject PIN codes starting with 0, containing letters, or wrong lengths', () => {
      expect(validation.isValidPinCode('012345').isValid).toBe(false);
      expect(validation.isValidPinCode('56003').isValid).toBe(false);
      expect(validation.isValidPinCode('5600344').isValid).toBe(false);
      expect(validation.isValidPinCode('5600AB').isValid).toBe(false);
      expect(validation.isValidPinCode('').isValid).toBe(false);
    });
  });

  describe('Full Name Validation', () => {
    it('should accept valid names with letters, spaces, hyphens, and periods', () => {
      expect(validation.isValidName('Dr. Arisudan Sengupta').isValid).toBe(true);
      expect(validation.isValidName('Rahul Sharma').isValid).toBe(true);
      expect(validation.isValidName('Pooja Mary-Jane').isValid).toBe(true);
    });

    it('should accept names in Hindi and Bengali letters', () => {
      expect(validation.name('सुनीता शर्मा').isValid).toBe(true);
      expect(validation.name('মৌসুমী বন্দ্যোপাধ্যায়').isValid).toBe(true);
      expect(validation.name('সুমন ১২৩').isValid).toBe(false);
    });

    it('should not write a second title before a doctor name', () => {
      expect(withDoctorTitle('Asha Demo')).toBe('Dr. Asha Demo');
      expect(withDoctorTitle('dr asha demo')).toBe('dr asha demo');
      expect(withDoctorTitle('ডাঃ আশা')).toBe('ডাঃ আশা');
      expect(withDoctorTitle('डॉ. आशा')).toBe('डॉ. आशा');
      expect(withDoctorTitle('Drishti Demo')).toBe('Dr. Drishti Demo');
    });

    it('should reject too short, empty, or special character filled names', () => {
      expect(validation.isValidName('').isValid).toBe(false);
      expect(validation.isValidName('A').isValid).toBe(false);
      expect(validation.isValidName('User 123 #$%').isValid).toBe(false);
    });
  });

  describe('Regulatory & Clinical Registration Validation', () => {
    it('should validate State Medical Council and CEA numbers', () => {
      expect(validation.isValidRegistrationNumber('KMC/2012/89402').isValid).toBe(true);
      expect(validation.isValidRegistrationNumber('CEA-KA-BLR-2024-0981').isValid).toBe(true);
      expect(validation.isValidRegistrationNumber('WBMC_98124').isValid).toBe(true);
    });

    it('should reject empty or invalid registration numbers', () => {
      expect(validation.isValidRegistrationNumber('').isValid).toBe(false);
      expect(validation.isValidRegistrationNumber('AB').isValid).toBe(false);
    });
  });

  describe('Consultation Fee and Experience Validation', () => {
    it('should validate consultation fees within permitted boundaries', () => {
      expect(validation.isValidFee(0).isValid).toBe(true); // Free OPD
      expect(validation.isValidFee(500).isValid).toBe(true);
      expect(validation.isValidFee(25000).isValid).toBe(true);
      expect(validation.isValidFee(-50).isValid).toBe(false);
      expect(validation.isValidFee(30000).isValid).toBe(false);
      expect(validation.isValidFee('abc').isValid).toBe(false);
    });

    it('should validate medical experience years', () => {
      expect(validation.isValidExperience(0).isValid).toBe(true);
      expect(validation.isValidExperience(15).isValid).toBe(true);
      expect(validation.isValidExperience(60).isValid).toBe(true);
      expect(validation.isValidExperience(-1).isValid).toBe(false);
      expect(validation.isValidExperience(70).isValid).toBe(false);
    });
  });

  describe('Patient Review Validation', () => {
    it('should validate review rating between 1 and 5 and minimum comment length', () => {
      expect(validation.isValidReview(5, 'Excellent consultation, doctor explained everything clearly.').isValid).toBe(true);
      expect(validation.isValidReview(0, 'Good doctor').isValid).toBe(false);
      expect(validation.isValidReview(6, 'Good doctor').isValid).toBe(false);
      expect(validation.isValidReview(4, 'Ok').isValid).toBe(false); // Too short
    });
  });
});
