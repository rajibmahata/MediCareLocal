/**
 * Domain Types & Data Contracts
 * Derived from PRD v2 for Clinic & Doctor Marketplace
 */

export type PortalRole = 'patient' | 'doctor' | 'clinic' | 'admin';

export type ClinicStatus = 'pending' | 'approved' | 'rejected' | 'suspended';

export type DoctorVerificationStatus = 'unverified' | 'documents_submitted' | 'verified';

export type SlotStatus = 'open' | 'held' | 'booked' | 'cancelled' | 'rescheduled';

export type BookingStatus = 'booked' | 'waiting' | 'in_progress' | 'done' | 'cancelled' | 'no_show' | 'rescheduled';

export type DataRequestType = 'export' | 'erase';

export type DataRequestStatus = 'pending' | 'processing' | 'complete';

export type ConsentPurpose = 
  | 'APPOINTMENT_BOOKING' 
  | 'SMS_WHATSAPP_ALERTS' 
  | 'CLINICAL_QUEUE_MANAGEMENT' 
  | 'SERVICE_QUALITY_FEEDBACK';

export interface GeoLocation {
  lat: number;
  lng: number;
}

export interface Clinic {
  id: string;
  name: string;
  email: string;
  phone: string;
  geo: GeoLocation;
  address: string;
  area: string;
  pinCode: string;
  serviceRadiusKm: number;
  status: ClinicStatus;
  facilities: string[];
  openingHours: string;
  createdAt: number;
  approvedBy?: string;
  approvedAt?: number;
  licenseDocUrl?: string;
  registrationNumber: string;
  coverImage?: string;
}

export interface DoctorCategory {
  id: string;
  name: string;
  description: string;
  iconName: string;
  specialtyTag: string;
}

export interface DoctorSocialLinks {
  website?: string;
  linkedin?: string;
  twitter?: string;
  instagram?: string;
  youtube?: string;
  researchGate?: string;
  practoOrHprUrl?: string;
  other?: string;
}

export interface Doctor {
  id: string;
  name: string;
  categoryId: string;
  categoryName: string;
  qualification: string;
  specialization: string;
  experienceYears: number;
  registrationNumber: string; // Mandatory, unique verified medical council reg number
  contactNumber: string;
  verificationStatus: DoctorVerificationStatus;
  hprId?: string; // Healthcare Professional Registry ID (ABDM future integration)
  consultationFee: number;
  rating: number; // Aggregate computed across ALL reviews (unskewed by hidden ones)
  reviewCount: number;
  associatedClinicIds: string[];
  bio: string;
  languages: string[];
  verificationDocName?: string;
  hiddenReviewCount: number; // Cap of 10 reviews
  socialLinks?: DoctorSocialLinks;
  awards?: string[];
  education?: string[];
  specialistInterests?: string[];
  opdScheduleInfo?: string;
}

export interface Slot {
  id: string;
  doctorId: string;
  clinicId: string;
  date: string; // YYYY-MM-DD
  startTime: string; // e.g. "09:30 AM"
  endTime: string; // e.g. "10:00 AM"
  status: SlotStatus;
  holdExpiresAt: number | null; // TTL for atomic holds
  holdToken: string | null;
  price: number;
  rescheduledToDate?: string;
  rescheduledToTime?: string;
  cancellationReason?: string;
  /** Another day that the doctor suggests after cancelling this slot. */
  alternateDate?: string;
  /** Set on the new slot when a doctor moved a session here. */
  movedFrom?: { date: string; time: string; reason: string };
  updatedAt?: number;
}

export interface Booking {
  id: string;
  serialNumber: string; // e.g. "#SL-4089"
  queueToken: number; // e.g. 7
  patientId: string;
  patientName: string;
  patientPhone: string;
  patientEmail: string;
  doctorId: string;
  doctorName: string;
  doctorSpecialization: string;
  clinicId: string;
  clinicName: string;
  clinicAddress: string;
  slotId: string;
  slotTime: string;
  slotDate: string;
  status: BookingStatus;
  paymentMode: 'Pay at Clinic (Cash/UPI)';
  createdAt: number;
  statusUpdatedAt?: number;
  isOfflineCreated?: boolean;
}

export interface Review {
  id: string;
  bookingId: string;
  doctorId: string;
  clinicId: string;
  patientName: string;
  rating: number; // 1 - 5
  text: string;
  visible: boolean; // Doctor/clinic can hide up to 10 reviews, but rating stays unaffected
  hiddenAt?: number;
  hiddenBy?: string;
  clinicComment?: string;
  clinicCommentAt?: number;
  createdAt: number;
}

export interface ConsentRecord {
  id: string;
  subjectId: string;
  subjectType: 'patient' | 'doctor' | 'clinic';
  purpose: ConsentPurpose;
  version: string;
  grantedAt: number;
  withdrawnAt?: number;
  legalNotice: string;
}

export interface DataRequest {
  id: string;
  subjectId: string;
  subjectName: string;
  subjectPhone: string;
  subjectEmail: string;
  type: DataRequestType;
  status: DataRequestStatus;
  requestedAt: number;
  completedAt?: number;
  slaDays: number;
  reason?: string;
}

export interface AuditLog {
  id: string;
  actorId: string;
  actorType: 'patient' | 'doctor' | 'clinic' | 'admin' | 'system';
  action: string;
  entityType: 'CLINIC' | 'DOCTOR' | 'BOOKING' | 'SLOT' | 'REVIEW' | 'CONSENT' | 'DATA_REQUEST';
  entityId: string;
  details: string;
  timestamp: number;
}

export type SyncActionType = 
  | 'BOOK_SLOT'
  | 'CANCEL_BOOKING'
  | 'UPDATE_QUEUE_STATUS'
  | 'SUBMIT_REVIEW'
  | 'TOGGLE_HIDE_REVIEW'
  | 'REPLY_REVIEW'
  | 'WITHDRAW_CONSENT'
  | 'REQUEST_DATA_RIGHTS'
  | 'APPROVE_CLINIC'
  | 'REJECT_CLINIC'
  | 'TOGGLE_SLOT_STATUS';

export interface SyncQueueItem {
  id: string;
  action: SyncActionType;
  payload: any;
  status: 'pending' | 'synced' | 'failed';
  createdAt: number;
  retryCount: number;
  error?: string;
}

export interface SearchFilters {
  pinCodeOrArea: string;
  categoryId: string;
  minRating: number;
  maxFee: number;
  availableToday: boolean;
  distanceKm: number;
}

export type AppLogLevel = 'DEBUG' | 'INFO' | 'WARN' | 'ERROR' | 'AUDIT' | 'ACCESS';

export type AppLogCategory = 
  | 'HTTP'
  | 'AUTH'
  | 'BOOKING'
  | 'CLINICAL'
  | 'DPDP_PRIVACY'
  | 'SYSTEM'
  | 'SECURITY'
  | 'SYNC'
  | 'CLIENT';

export interface AppLogEntry {
  id: string;
  timestamp: string; // ISO 8601
  timestampMs: number;
  level: AppLogLevel;
  category: AppLogCategory;
  message: string;
  traceId: string;
  source: 'server' | 'client' | 'background';
  method?: string;
  url?: string;
  statusCode?: number;
  durationMs?: number;
  ip?: string;
  userAgent?: string;
  actorId?: string;
  actorType?: 'patient' | 'doctor' | 'clinic' | 'admin' | 'anonymous' | 'system';
  metadata?: Record<string, any>;
  stackTrace?: string;
}

export interface AppLogStats {
  totalCount: number;
  infoCount: number;
  warnCount: number;
  errorCount: number;
  auditCount: number;
  accessCount: number;
  avgDurationMs: number;
  p95DurationMs: number;
  errorRatePercent: number;
  requestsLastHour: number;
  categoryBreakdown: Record<string, number>;
}

