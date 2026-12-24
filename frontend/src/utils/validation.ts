/**
 * Comprehensive Multi-Portal Validation Utilities
 * Validation rules for Patient, Doctor, Clinic and Admin workflows
 */

import { translate } from '../shared/i18n/store';

export type ValidationResult = { isValid: true; error?: undefined } | { isValid: false; error: string };

export const validation = {
  /**
   * Validates 10-digit Indian Mobile Phone Number
   * Accepts ten digits, also with "+91", "+91-" or "0" in front
   */
  isValidIndianMobile(phone: string): ValidationResult {
    if (!phone || !phone.trim()) {
      return { isValid: false, error: translate('common.validation.mobileRequired') };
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
        error: translate('common.validation.mobileInvalid'),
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
        return { isValid: false, error: translate('common.validation.emailRequired') };
      }
      return { isValid: true };
    }
    const emailRegex = /^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)+$/;
    if (!emailRegex.test(email.trim())) {
      return { isValid: false, error: translate('common.validation.emailInvalid') };
    }
    return { isValid: true };
  },

  /**
   * Validates 6-digit Indian PIN Code
   */
  isValidPinCode(pin: string): ValidationResult {
    if (!pin || !pin.trim()) {
      return { isValid: false, error: translate('common.validation.pinRequired') };
    }
    const pinRegex = /^[1-9][0-9]{5}$/;
    if (!pinRegex.test(pin.trim())) {
      return {
        isValid: false,
        error: translate('common.validation.pinInvalid'),
      };
    }
    return { isValid: true };
  },

  /**
   * Validates Full Name (2 to 80 letters of any script, so also Hindi and Bengali)
   */
  isValidName(name: string, fieldLabel = translate('common.field.fullName')): ValidationResult {
    if (!name || !name.trim()) {
      return { isValid: false, error: translate('common.validation.required', { field: fieldLabel }) };
    }
    const trimmed = name.trim();
    if (trimmed.length < 2) {
      return { isValid: false, error: translate('common.validation.tooShort', { field: fieldLabel, count: 2 }) };
    }
    if (trimmed.length > 80) {
      return { isValid: false, error: translate('common.validation.tooLong', { field: fieldLabel, count: 80 }) };
    }
    const nameRegex = /^[\p{L}\p{M}\u200c\u200d\s.,'’-]+$/u;
    if (!nameRegex.test(trimmed)) {
      return { isValid: false, error: translate('common.validation.lettersOnly', { field: fieldLabel }) };
    }
    return { isValid: true };
  },

  /**
   * Validates Web URL (e.g. personal website, portfolio, social profile)
   */
  isValidUrl(url: string, required = false, fieldLabel = translate('patient.doctor.website')): ValidationResult {
    if (!url || !url.trim()) {
      if (required) {
        return { isValid: false, error: translate('common.validation.required', { field: fieldLabel }) };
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
        return { isValid: false, error: translate('common.validation.linkInvalid', { field: fieldLabel }) };
      }
      return { isValid: true };
    } catch {
      return { isValid: false, error: translate('common.validation.linkInvalid', { field: fieldLabel }) };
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
  isValidRegistrationNumber(regNum: string, label = translate('auth.doctor.regNumber')): ValidationResult {
    if (!regNum || !regNum.trim()) {
      return { isValid: false, error: translate('common.validation.required', { field: label }) };
    }
    const trimmed = regNum.trim();
    if (trimmed.length < 3) {
      return { isValid: false, error: translate('common.validation.tooShort', { field: label, count: 3 }) };
    }
    if (!/^[a-zA-Z0-9\-\/\_\s]+$/.test(trimmed)) {
      return { isValid: false, error: translate('common.validation.registrationSigns', { field: label }) };
    }
    return { isValid: true };
  },

  /**
   * Validates Consultation Fee (must be >= 0 and <= 20000)
   */
  isValidFee(fee: number | string): ValidationResult {
    const num = Number(fee);
    if (isNaN(num) || num < 0) {
      return { isValid: false, error: translate('common.validation.feeNegative') };
    }
    if (num > 25000) {
      return { isValid: false, error: translate('common.validation.feeTooHigh', { max: '₹25,000' }) };
    }
    return { isValid: true };
  },

  /**
   * Validates Experience Years (0 to 65 years)
   */
  isValidExperience(years: number | string): ValidationResult {
    const num = Number(years);
    if (isNaN(num) || num < 0 || num > 65) {
      return { isValid: false, error: translate('common.validation.experience') };
    }
    return { isValid: true };
  },

  /**
   * Validates that a date is not in the past
   */
  isDateNotPast(dateStr: string, fieldLabel = translate('common.field.date')): ValidationResult {
    if (!dateStr || !dateStr.trim()) {
      return { isValid: false, error: translate('common.validation.required', { field: fieldLabel }) };
    }
    const today = new Date().toISOString().split('T')[0];
    if (dateStr < today) {
      return { isValid: false, error: translate('common.validation.datePast', { field: fieldLabel }) };
    }
    return { isValid: true };
  },

  /**
   * Validates Review Text and Star Rating
   */
  isValidReview(rating: number, text: string): ValidationResult {
    if (!rating || rating < 1 || rating > 5) {
      return { isValid: false, error: translate('common.validation.ratingMissing') };
    }
    if (!text || text.trim().length < 5) {
      return { isValid: false, error: translate('common.validation.reviewShort', { count: 5 }) };
    }
    if (text.trim().length > 1000) {
      return { isValid: false, error: translate('common.validation.reviewLong', { count: 1000 }) };
    }
    return { isValid: true };
  },

  /**
   * Validates Reschedule / Cancel Reason
   */
  isValidReason(reason: string): ValidationResult {
    if (!reason || reason.trim().length < 4) {
      return { isValid: false, error: translate('common.validation.reason') };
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

  name(name: string, fieldLabel = translate('common.field.fullName')): ValidationResult {
    return this.isValidName(name, fieldLabel);
  },

  url(url: string, required = false, fieldLabel = translate('patient.doctor.website')): ValidationResult {
    return this.isValidUrl(url, required, fieldLabel);
  },

  reason(reason: string): ValidationResult {
    return this.isValidReason(reason);
  },
};


/** Puts "Dr." before the name unless the person has written a title, in any of the three languages. */
export function withDoctorTitle(name: string): string {
  const trimmed = name.trim();
  return /^(dr\b|डॉ|डा\.|ডা|ড\.)/i.test(trimmed) ? trimmed : `Dr. ${trimmed}`;
}
