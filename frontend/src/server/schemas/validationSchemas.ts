import { z } from 'zod';

// Custom regex patterns for Indian Healthcare specifics
const INDIAN_PHONE_REGEX = /^(?:(?:\+|0{0,2})91[\s-]?)?[6-9]\d{9}$/;
const PIN_CODE_REGEX = /^[1-9][0-9]{5}$/;
const DOCTOR_REG_REGEX = /^(?:MCI|NMC|WBMC|MMC|KMC|TNMC|DMC|APMC|GMC|RMC|UPMC|BMR|TSMC)?-?[A-Z0-9]{3,12}$/i;

// 1. Authentication Schemas
export const OtpRequestSchema = z.object({
  phone: z
    .string()
    .min(1, { message: 'Phone number is required' })
    .trim()
    .refine((val) => INDIAN_PHONE_REGEX.test(val.replace(/\s+/g, '')), {
      message: 'Invalid Indian mobile number. Must be a valid 10-digit number starting with 6-9.',
    }),
});

export const OtpVerifySchema = z.object({
  phone: z
    .string()
    .min(1, { message: 'Phone number is required' })
    .trim()
    .refine((val) => INDIAN_PHONE_REGEX.test(val.replace(/\s+/g, '')), {
      message: 'Invalid Indian mobile number.',
    }),
  otp: z
    .string()
    .min(1, { message: 'OTP is required' })
    .trim()
    .length(6, { message: 'OTP must be exactly 6 digits' })
    .regex(/^\d{6}$/, { message: 'OTP must contain digits only' }),
  name: z.string().trim().min(2, { message: 'Name must be at least 2 characters' }).optional(),
});

export const DoctorRegisterSchema = z.object({
  name: z.string().trim().min(2, { message: 'Doctor name must be at least 2 characters' }),
  phone: z
    .string()
    .trim()
    .refine((val) => INDIAN_PHONE_REGEX.test(val.replace(/\s+/g, '')), {
      message: 'Invalid Indian mobile number for doctor.',
    }),
  specialty: z.string().trim().min(2, { message: 'Specialty is required' }),
  registrationNumber: z
    .string()
    .trim()
    .min(3, { message: 'Registration number must be at least 3 characters' })
    .refine((val) => DOCTOR_REG_REGEX.test(val), {
      message: 'Invalid Indian State Medical Council / NMC registration number format.',
    }),
  stateMedicalCouncil: z.string().trim().min(2, { message: 'State Medical Council is required' }),
  experienceYears: z.number().int().min(0).max(70, { message: 'Experience years must be between 0 and 70' }),
  consultationFee: z
    .number()
    .min(0, { message: 'Fee cannot be negative' })
    .max(25000, { message: 'Consultation fee cannot exceed ₹25,000' }),
  clinicId: z.string().trim().min(1, { message: 'Clinic ID is required' }),
  qualifications: z.array(z.string()).min(1, { message: 'At least one qualification is required' }),
  languages: z.array(z.string()).min(1, { message: 'At least one spoken language is required' }),
  about: z.string().trim().optional(),
});

export const DoctorLoginSchema = z.object({
  phone: z.string().trim().min(10, { message: 'Phone number is required' }),
  registrationNumber: z.string().trim().min(3, { message: 'Registration number is required' }),
});

export const ClinicRegisterSchema = z.object({
  name: z.string().trim().min(3, { message: 'Clinic name must be at least 3 characters' }),
  phone: z
    .string()
    .trim()
    .refine((val) => INDIAN_PHONE_REGEX.test(val.replace(/\s+/g, '')), {
      message: 'Invalid Indian mobile or contact number.',
    }),
  area: z.string().trim().min(2, { message: 'Area/Locality is required' }),
  address: z.string().trim().min(5, { message: 'Complete physical address is required' }),
  pinCode: z
    .string()
    .trim()
    .refine((val) => PIN_CODE_REGEX.test(val), {
      message: 'Invalid 6-digit Indian Postal PIN code.',
    }),
  city: z.string().trim().min(2, { message: 'City is required' }),
  state: z.string().trim().min(2, { message: 'State is required' }),
  facilities: z.array(z.string()).default([]),
  operatingHours: z.string().trim().optional(),
});

export const AdminMfaVerifySchema = z.object({
  username: z.string().trim().min(1, { message: 'Username is required' }),
  password: z.string().min(1, { message: 'Password is required' }),
  mfaCode: z
    .string()
    .trim()
    .length(6, { message: 'Admin MFA token must be 6 digits' })
    .regex(/^\d{6}$/, { message: 'MFA token must contain digits only' }),
});

// 2. Slot & Booking Schemas
export const HoldSlotSchema = z.object({
  slotId: z.string().trim().min(1, { message: 'Slot ID is required' }),
  patientId: z.string().trim().min(1, { message: 'Patient identifier is required' }),
});

export const ReleaseSlotSchema = z.object({
  slotId: z.string().trim().min(1, { message: 'Slot ID is required' }),
  holdToken: z.string().trim().min(1, { message: 'Hold token is required' }),
});

export const CreateBookingSchema = z.object({
  slotId: z.string().trim().min(1, { message: 'Slot ID is required' }),
  holdToken: z.string().trim().min(1, { message: 'Hold token is required to finalize booking' }),
  patientName: z.string().trim().min(2, { message: 'Patient name must be at least 2 characters' }),
  patientPhone: z
    .string()
    .trim()
    .refine((val) => INDIAN_PHONE_REGEX.test(val.replace(/\s+/g, '')), {
      message: 'Invalid Indian mobile number for patient.',
    }),
  patientAge: z.number().int().min(0).max(125, { message: 'Patient age must be between 0 and 125' }).optional(),
  patientGender: z.enum(['male', 'female', 'other']).optional(),
  symptoms: z.string().trim().optional(),
  dpdpConsentAccepted: z.boolean().refine((val) => val === true, {
    message: 'DPDP Act 2023 / 2025 patient data processing consent must be explicitly accepted.',
  }),
});

export const UpdateBookingStatusSchema = z.object({
  status: z.enum(['waiting', 'in_progress', 'done', 'cancelled', 'no_show']),
  notes: z.string().trim().optional(),
});

// 3. Clinical AI Triage Schemas
export const TriageAssessmentSchema = z.object({
  symptoms: z.string().trim().min(3, { message: 'Please describe the symptoms (at least 3 characters)' }),
  age: z.number().int().min(0).max(125).optional(),
  gender: z.enum(['male', 'female', 'other']).optional(),
  language: z.enum(['en', 'hi', 'bn', 'ta', 'te', 'mr', 'gu', 'kn', 'ml']).default('en'),
});

// 4. Review & Rating Schemas
export const CreateReviewSchema = z.object({
  doctorId: z.string().trim().min(1, { message: 'Doctor ID is required' }),
  patientName: z.string().trim().min(2, { message: 'Patient name is required' }),
  patientPhone: z.string().trim().min(10, { message: 'Patient phone is required' }),
  rating: z.number().min(1).max(5, { message: 'Rating must be a number between 1.0 and 5.0' }),
  text: z.string().trim().min(5, { message: 'Review comment must be at least 5 characters' }),
  bookingId: z.string().trim().optional(),
});

export const ToggleHideReviewSchema = z.object({
  doctorId: z.string().trim().min(1, { message: 'Doctor ID is required' }),
  reason: z.string().trim().optional(),
});

export const ReviewCommentSchema = z.object({
  comment: z.string().trim().min(2, { message: 'Comment must be at least 2 characters' }),
  authorName: z.string().trim().min(2, { message: 'Author name is required' }),
});

// 5. DPDP Privacy Schemas
export const PrivacyErasureSchema = z.object({
  phone: z
    .string()
    .trim()
    .refine((val) => INDIAN_PHONE_REGEX.test(val.replace(/\s+/g, '')), {
      message: 'Invalid Indian mobile number for DPDP erasure request.',
    }),
  reason: z.string().trim().optional(),
  confirmAcknowledgement: z.boolean().refine((val) => val === true, {
    message: 'Must confirm acknowledgment of permanent personal data erasure.',
  }),
});

// 6. Application Logging Schemas
export const IngestLogSchema = z.object({
  level: z.enum(['DEBUG', 'INFO', 'WARN', 'ERROR', 'AUDIT', 'ACCESS']).default('INFO'),
  category: z.enum(['HTTP', 'AUTH', 'BOOKING', 'CLINICAL', 'TRIAGE', 'DPDP_PRIVACY', 'SYSTEM', 'SECURITY', 'SYNC', 'CLIENT']).default('CLIENT'),
  message: z.string().trim().min(1, { message: 'Log message is required' }),
  source: z.enum(['server', 'client', 'background']).default('client'),
  traceId: z.string().trim().optional(),
  metadata: z.record(z.string(), z.any()).optional(),
  stackTrace: z.string().trim().optional(),
});

// Validation Runner for Swagger Validation endpoint
export const SwaggerValidatePayloadSchema = z.object({
  endpoint: z.string().trim().min(1, { message: 'Endpoint path is required' }),
  method: z.enum(['GET', 'POST', 'PUT', 'PATCH', 'DELETE']),
  payload: z.record(z.string(), z.any()).default({}),
});

