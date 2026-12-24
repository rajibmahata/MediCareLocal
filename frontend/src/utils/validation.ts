/**
 * Comprehensive Multi-Portal Validation Utilities
 * Validation rules for Patient, Doctor, Clinic and Admin workflows
 */

export interface ValidationResult {
  isValid: boolean;
  error?: string;
}

export const validation = {
  /**
   * Validates 10-digit Indian Mobile Phone Number
   * Accepts ten digits, also with "+91", "+91-" or "0" in front
   */
  isValidIndianMobile(phone: string): ValidationResult {
    if (!phone || !phone.trim()) {
      return { isValid: false, error: 'Mobile number is required.' };
    }
    const cleanNumber = phone.replace(/[\s\-\(\)\+]/g, '');
    // Strip leading 91 or 0 if present
    let normalized = cleanNumber;
    if (cleanNumber.length === 12 && cleanNumber.startsWith('91')) {
      normalized = cleanNumber.substring(2);
    } else if (cleanNumber.length === 11 && cleanNumber.startsWith('0')) {
      normalized = cleanNumber.substring(1);
    }

    // The invented numbers of the demo people, such as 00000 00001. Nobody can have these.
    if (__DEMO__ && /^0{7}\d{3}$/.test(normalized)) {
      return { isValid: true };
    }

    const indianMobileRegex = /^[6-9]\d{9}$/;
    if (!indianMobileRegex.test(normalized)) {
      return {
        isValid: false,
        error: 'Please enter a valid 10-digit Indian mobile number starting with 6, 7, 8, or 9.',
      };
    }
    return { isValid: true };
  },

  /**
   * Validates Email Address RFC 5322 standard compliant
   */
  isValidEmail(email: string, required = false): ValidationResult {
    if (!email || !email.trim()) {
      if (required) {
        return { isValid: false, error: 'Email address is required.' };
      }
      return { isValid: true };
    }
    const emailRegex = /^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)+$/;
    if (!emailRegex.test(email.trim())) {
      return { isValid: false, error: 'Please enter a valid email address (e.g. name@domain.com).' };
    }
    return { isValid: true };
  },

  /**
   * Validates 6-digit Indian PIN Code
   */
  isValidPinCode(pin: string): ValidationResult {
    if (!pin || !pin.trim()) {
      return { isValid: false, error: '6-digit PIN code is required.' };
    }
    const pinRegex = /^[1-9][0-9]{5}$/;
    if (!pinRegex.test(pin.trim())) {
      return {
        isValid: false,
        error: 'PIN code must be exactly 6 numeric digits and cannot start with 0.',
      };
    }
    return { isValid: true };
  },

  /**
   * Validates Full Name (minimum 2 characters, letters, spaces, hyphens, periods)
   */
  isValidName(name: string, fieldLabel = 'Full Name'): ValidationResult {
    if (!name || !name.trim()) {
      return { isValid: false, error: `${fieldLabel} is required.` };
    }
    const trimmed = name.trim();
    if (trimmed.length < 2) {
      return { isValid: false, error: `${fieldLabel} must be at least 2 characters long.` };
    }
    if (trimmed.length > 80) {
      return { isValid: false, error: `${fieldLabel} cannot exceed 80 characters.` };
    }
    const nameRegex = /^[a-zA-Z\s\.\,\'\-]+$/;
    if (!nameRegex.test(trimmed)) {
      return { isValid: false, error: `${fieldLabel} should only contain alphabetic characters.` };
    }
    return { isValid: true };
  },

  /**
   * Validates Web URL (e.g. personal website, portfolio, social profile)
   */
  isValidUrl(url: string, required = false, fieldLabel = 'Website / Profile URL'): ValidationResult {
    if (!url || !url.trim()) {
      if (required) {
        return { isValid: false, error: `${fieldLabel} is required.` };
      }
      return { isValid: true };
    }
    const trimmed = url.trim();
    try {
      // If user typed without protocol, allow format check or require http/https
      let testUrl = trimmed;
      if (!testUrl.startsWith('http://') && !testUrl.startsWith('https://')) {
        testUrl = `https://${testUrl}`;
      }
      const parsed = new URL(testUrl);
      if (!parsed.hostname || !parsed.hostname.includes('.')) {
        return { isValid: false, error: `Please enter a valid web domain for ${fieldLabel}.` };
      }
      return { isValid: true };
    } catch {
      return { isValid: false, error: `Invalid URL format for ${fieldLabel}.` };
    }
  },

  /**
   * Formats a URL safely to include https:// if omitted
   */
  formatUrl(url?: string): string {
    if (!url || !url.trim()) return '';
    const trimmed = url.trim();
    if (trimmed.startsWith('http://') || trimmed.startsWith('https://')) {
      return trimmed;
    }
    return `https://${trimmed}`;
  },

  /**
   * Validates Medical Council / CEA Registration Number
   */
  isValidRegistrationNumber(regNum: string, label = 'Registration Number'): ValidationResult {
    if (!regNum || !regNum.trim()) {
      return { isValid: false, error: `${label} is mandatory for regulatory compliance.` };
    }
    const trimmed = regNum.trim();
    if (trimmed.length < 3) {
      return { isValid: false, error: `${label} must be at least 3 characters long.` };
    }
    if (!/^[a-zA-Z0-9\-\/\_\s]+$/.test(trimmed)) {
      return { isValid: false, error: `${label} contains invalid special characters.` };
    }
    return { isValid: true };
  },

  /**
   * Validates Consultation Fee (must be >= 0 and <= 20000)
   */
  isValidFee(fee: number | string): ValidationResult {
    const num = Number(fee);
    if (isNaN(num) || num < 0) {
      return { isValid: false, error: 'Consultation fee must be 0 (Free OPD) or a positive amount.' };
    }
    if (num > 25000) {
      return { isValid: false, error: 'Consultation fee cannot exceed ₹25,000.' };
    }
    return { isValid: true };
  },

  /**
   * Validates Experience Years (0 to 65 years)
   */
  isValidExperience(years: number | string): ValidationResult {
    const num = Number(years);
    if (isNaN(num) || num < 0 || num > 65) {
      return { isValid: false, error: 'Experience years must be between 0 and 65.' };
    }
    return { isValid: true };
  },

  /**
   * Validates that a date is not in the past
   */
  isDateNotPast(dateStr: string, fieldLabel = 'Date'): ValidationResult {
    if (!dateStr || !dateStr.trim()) {
      return { isValid: false, error: `${fieldLabel} is required.` };
    }
    const today = new Date().toISOString().split('T')[0];
    if (dateStr < today) {
      return { isValid: false, error: `${fieldLabel} cannot be in the past.` };
    }
    return { isValid: true };
  },

  /**
   * Validates Review Text and Star Rating
   */
  isValidReview(rating: number, text: string): ValidationResult {
    if (!rating || rating < 1 || rating > 5) {
      return { isValid: false, error: 'Please select a star rating between 1 and 5.' };
    }
    if (!text || text.trim().length < 5) {
      return { isValid: false, error: 'Review text must be at least 5 characters long to assist other patients.' };
    }
    if (text.trim().length > 1000) {
      return { isValid: false, error: 'Review text cannot exceed 1000 characters.' };
    }
    return { isValid: true };
  },

  /**
   * Validates Reschedule / Cancel Reason
   */
  isValidReason(reason: string): ValidationResult {
    if (!reason || reason.trim().length < 4) {
      return { isValid: false, error: 'Please provide a clear reason (minimum 4 characters) to inform patients.' };
    }
    return { isValid: true };
  },

  phone(phone: string): ValidationResult {
    return this.isValidIndianMobile(phone);
  },

  mobile(phone: string): ValidationResult {
    return this.isValidIndianMobile(phone);
  },

  email(email: string, required = false): ValidationResult {
    return this.isValidEmail(email, required);
  },

  pincode(pin: string): ValidationResult {
    return this.isValidPinCode(pin);
  },

  name(name: string, fieldLabel = 'Full Name'): ValidationResult {
    return this.isValidName(name, fieldLabel);
  },

  url(url: string, required = false, fieldLabel = 'Website / Profile URL'): ValidationResult {
    return this.isValidUrl(url, required, fieldLabel);
  },

  reason(reason: string): ValidationResult {
    return this.isValidReason(reason);
  },
};

