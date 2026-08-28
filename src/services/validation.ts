/**
 * Validation utilities for CareLocal Indian healthcare application.
 */

export interface ValidationResult {
  isValid: boolean;
  error?: string;
}

export const validators = {
  isValidIndianMobile(phone: string): ValidationResult {
    const cleaned = phone.replace(/[\s\-\+]/g, '');
    const mobilePattern = /^(91)?[6-9]\d{9}$/;
    if (!cleaned) {
      return { isValid: false, error: 'Mobile number is required' };
    }
    if (!mobilePattern.test(cleaned)) {
      return { isValid: false, error: 'Enter a valid 10-digit Indian mobile number (starts with 6, 7, 8, 9)' };
    }
    return { isValid: true };
  },

  phone(phone: string): ValidationResult {
    return this.isValidIndianMobile(phone);
  },

  isValidEmail(email: string, required = false): ValidationResult {
    if (!email && !required) {
      return { isValid: true };
    }
    if (!email && required) {
      return { isValid: false, error: 'Email address is required' };
    }
    const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    if (!emailPattern.test(email.trim())) {
      return { isValid: false, error: 'Enter a valid email address' };
    }
    return { isValid: true };
  },

  email(email: string, required = false): ValidationResult {
    return this.isValidEmail(email, required);
  },

  isValidPinCode(pin: string): ValidationResult {
    const cleaned = pin.trim();
    const pinPattern = /^[1-9][0-9]{5}$/;
    if (!cleaned) {
      return { isValid: false, error: '6-digit PIN code is required' };
    }
    if (!pinPattern.test(cleaned)) {
      return { isValid: false, error: 'Enter a valid 6-digit Indian Postal PIN Code (e.g. 560034)' };
    }
    return { isValid: true };
  },

  pincode(pin: string): ValidationResult {
    return this.isValidPinCode(pin);
  },

  isValidName(name: string, minLength = 2): ValidationResult {
    const cleaned = name.trim();
    if (!cleaned || cleaned.length < minLength) {
      return { isValid: false, error: `Name must be at least ${minLength} characters` };
    }
    return { isValid: true };
  },

  name(name: string, minLength = 2): ValidationResult {
    return this.isValidName(name, minLength);
  },

  isValidUrl(url: string, required = false): ValidationResult {
    if (!url && !required) return { isValid: true };
    if (!url && required) return { isValid: false, error: 'URL is required' };
    try {
      new URL(url);
      return { isValid: true };
    } catch {
      return { isValid: false, error: 'Enter a valid URL (starting with https://)' };
    }
  },

  url(url: string, required = false): ValidationResult {
    return this.isValidUrl(url, required);
  },

  isValidReason(reason: string, minLength = 5): ValidationResult {
    const cleaned = reason.trim();
    if (!cleaned || cleaned.length < minLength) {
      return { isValid: false, error: `Please provide a clear reason (min ${minLength} chars)` };
    }
    return { isValid: true };
  },

  reason(reason: string, minLength = 5): ValidationResult {
    return this.isValidReason(reason, minLength);
  },

  isValidRegNumber(reg: string): ValidationResult {
    const cleaned = reg.trim();
    if (!cleaned || cleaned.length < 3) {
      return { isValid: false, error: 'Medical Council registration number is required' };
    }
    return { isValid: true };
  },

  isValidQualification(qual: string): ValidationResult {
    const cleaned = qual.trim();
    if (!cleaned || cleaned.length < 2) {
      return { isValid: false, error: 'Medical degrees/qualification is required (e.g. MBBS, MD)' };
    }
    return { isValid: true };
  },

  isValidFee(fee: number): ValidationResult {
    if (isNaN(fee) || fee < 0) {
      return { isValid: false, error: 'Consultation fee must be 0 or greater' };
    }
    return { isValid: true };
  },

  isValidExperience(years: number): ValidationResult {
    if (isNaN(years) || years < 0 || years > 75) {
      return { isValid: false, error: 'Experience years must be between 0 and 75' };
    }
    return { isValid: true };
  },
};
