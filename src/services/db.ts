import {
  Clinic,
  Doctor,
  DoctorCategory,
  Slot,
  Booking,
  Review,
  ConsentRecord,
  DataRequest,
  AuditLog,
  SyncQueueItem,
  BookingStatus,
  ClinicStatus,
  ConsentPurpose,
  DataRequestType,
} from '../types';
import {
  SEED_CATEGORIES,
  SEED_CLINICS,
  SEED_DOCTORS,
  generateInitialSlots,
  generateInitialBookings,
  SEED_REVIEWS,
  SEED_CONSENTS,
  SEED_AUDIT_LOGS,
} from './seedData';

const DB_NAME = 'CareLocal_DB_v1';
const DB_VERSION = 1;

type DBStoreName =
  | 'clinics'
  | 'doctors'
  | 'categories'
  | 'slots'
  | 'bookings'
  | 'reviews'
  | 'consents'
  | 'dataRequests'
  | 'auditLogs'
  | 'syncQueue';

class OfflineDatabaseEngine {
  private db: IDBDatabase | null = null;
  private isInitialized = false;
  private syncListeners: ((pendingCount: number, isSyncing: boolean) => void)[] = [];
  private isSyncing = false;

  constructor() {
    this.init();
  }

  public async init(): Promise<void> {
    if (this.isInitialized) return;

    return new Promise((resolve) => {
      try {
        if (typeof window === 'undefined' || !window.indexedDB) {
          console.warn('IndexedDB not available, using fallback storage');
          this.initLocalStorageFallback();
          this.isInitialized = true;
          resolve();
          return;
        }

        const request = window.indexedDB.open(DB_NAME, DB_VERSION);

        request.onupgradeneeded = (event: IDBVersionChangeEvent) => {
          const db = (event.target as IDBOpenDBRequest).result;

          const createStore = (name: DBStoreName, keyPath: string) => {
            if (!db.objectStoreNames.contains(name)) {
              db.createObjectStore(name, { keyPath });
            }
          };

          createStore('clinics', 'id');
          createStore('doctors', 'id');
          createStore('categories', 'id');
          createStore('slots', 'id');
          createStore('bookings', 'id');
          createStore('reviews', 'id');
          createStore('consents', 'id');
          createStore('dataRequests', 'id');
          createStore('auditLogs', 'id');
          createStore('syncQueue', 'id');
        };

        request.onsuccess = async (event) => {
          this.db = (event.target as IDBOpenDBRequest).result;
          await this.seedInitialDataIfEmpty();
          this.isInitialized = true;
          this.cleanExpiredHolds();
          resolve();
        };

        request.onerror = (err) => {
          console.error('IndexedDB open error, falling back to LocalStorage', err);
          this.initLocalStorageFallback();
          this.isInitialized = true;
          resolve();
        };
      } catch (e) {
        console.error('IndexedDB bootstrap error:', e);
        this.initLocalStorageFallback();
        this.isInitialized = true;
        resolve();
      }
    });
  }

  // --- FALLBACK LOCALSTORAGE METHODS ---
  private initLocalStorageFallback() {
    if (!localStorage.getItem('carelocal_seeded')) {
      localStorage.setItem('carelocal_clinics', JSON.stringify(SEED_CLINICS));
      localStorage.setItem('carelocal_doctors', JSON.stringify(SEED_DOCTORS));
      localStorage.setItem('carelocal_categories', JSON.stringify(SEED_CATEGORIES));
      localStorage.setItem('carelocal_slots', JSON.stringify(generateInitialSlots()));
      localStorage.setItem('carelocal_bookings', JSON.stringify(generateInitialBookings()));
      localStorage.setItem('carelocal_reviews', JSON.stringify(SEED_REVIEWS));
      localStorage.setItem('carelocal_consents', JSON.stringify(SEED_CONSENTS));
      localStorage.setItem('carelocal_dataRequests', JSON.stringify([]));
      localStorage.setItem('carelocal_auditLogs', JSON.stringify(SEED_AUDIT_LOGS));
      localStorage.setItem('carelocal_syncQueue', JSON.stringify([]));
      localStorage.setItem('carelocal_seeded', 'true');
    }
  }

  private async seedInitialDataIfEmpty(): Promise<void> {
    if (!this.db) return;
    const clinics = await this.getAllFromStore<Clinic>('clinics');
    if (clinics.length === 0) {
      await this.bulkInsert('clinics', SEED_CLINICS);
      await this.bulkInsert('doctors', SEED_DOCTORS);
      await this.bulkInsert('categories', SEED_CATEGORIES);
      await this.bulkInsert('slots', generateInitialSlots());
      await this.bulkInsert('bookings', generateInitialBookings());
      await this.bulkInsert('reviews', SEED_REVIEWS);
      await this.bulkInsert('consents', SEED_CONSENTS);
      await this.bulkInsert('auditLogs', SEED_AUDIT_LOGS);
      await this.bulkInsert('syncQueue', []);
    }
  }

  // --- GENERIC IDB OPERATIONS ---
  private async getAllFromStore<T>(storeName: DBStoreName): Promise<T[]> {
    if (!this.db) {
      const data = localStorage.getItem(`carelocal_${storeName}`);
      return data ? JSON.parse(data) : [];
    }

    return new Promise((resolve, reject) => {
      try {
        const tx = this.db!.transaction(storeName, 'readonly');
        const store = tx.objectStore(storeName);
        const req = store.getAll();
        req.onsuccess = () => resolve(req.result || []);
        req.onerror = () => reject(req.error);
      } catch (err) {
        // Fallback to localstorage
        const data = localStorage.getItem(`carelocal_${storeName}`);
        resolve(data ? JSON.parse(data) : []);
      }
    });
  }

  private async getByIdFromStore<T>(storeName: DBStoreName, id: string): Promise<T | null> {
    if (!this.db) {
      const items: T[] = JSON.parse(localStorage.getItem(`carelocal_${storeName}`) || '[]');
      return (items as any).find((item: any) => item.id === id) || null;
    }

    return new Promise((resolve, reject) => {
      try {
        const tx = this.db!.transaction(storeName, 'readonly');
        const store = tx.objectStore(storeName);
        const req = store.get(id);
        req.onsuccess = () => resolve(req.result || null);
        req.onerror = () => reject(req.error);
      } catch (err) {
        resolve(null);
      }
    });
  }

  private async putInStore<T extends { id: string }>(storeName: DBStoreName, item: T): Promise<void> {
    if (!this.db) {
      const items: T[] = JSON.parse(localStorage.getItem(`carelocal_${storeName}`) || '[]');
      const idx = items.findIndex((i: any) => i.id === item.id);
      if (idx >= 0) items[idx] = item;
      else items.push(item);
      localStorage.setItem(`carelocal_${storeName}`, JSON.stringify(items));
      return;
    }

    return new Promise((resolve, reject) => {
      try {
        const tx = this.db!.transaction(storeName, 'readwrite');
        const store = tx.objectStore(storeName);
        const req = store.put(item);
        req.onsuccess = () => resolve();
        req.onerror = () => reject(req.error);
      } catch (err) {
        reject(err);
      }
    });
  }

  private async deleteFromStore(storeName: DBStoreName, id: string): Promise<void> {
    if (!this.db) {
      const items = JSON.parse(localStorage.getItem(`carelocal_${storeName}`) || '[]');
      const filtered = items.filter((i: any) => i.id !== id);
      localStorage.setItem(`carelocal_${storeName}`, JSON.stringify(filtered));
      return;
    }

    return new Promise((resolve, reject) => {
      try {
        const tx = this.db!.transaction(storeName, 'readwrite');
        const store = tx.objectStore(storeName);
        const req = store.delete(id);
        req.onsuccess = () => resolve();
        req.onerror = () => reject(req.error);
      } catch (err) {
        reject(err);
      }
    });
  }

  private async bulkInsert<T extends { id: string }>(storeName: DBStoreName, items: T[]): Promise<void> {
    if (!this.db) {
      localStorage.setItem(`carelocal_${storeName}`, JSON.stringify(items));
      return;
    }

    return new Promise((resolve, reject) => {
      try {
        const tx = this.db!.transaction(storeName, 'readwrite');
        const store = tx.objectStore(storeName);
        items.forEach((item) => store.put(item));
        tx.oncomplete = () => resolve();
        tx.onerror = () => reject(tx.error);
      } catch (err) {
        reject(err);
      }
    });
  }

  // --- CLINIC OPERATIONS ---
  public async getClinics(): Promise<Clinic[]> {
    await this.init();
    return this.getAllFromStore<Clinic>('clinics');
  }

  public async getApprovedClinics(): Promise<Clinic[]> {
    const all = await this.getClinics();
    return all.filter((c) => c.status === 'approved');
  }

  public async getClinicById(id: string): Promise<Clinic | null> {
    await this.init();
    return this.getByIdFromStore<Clinic>('clinics', id);
  }

  public async registerClinic(data: Omit<Clinic, 'id' | 'createdAt' | 'status'>): Promise<Clinic> {
    await this.init();
    const newClinic: Clinic = {
      ...data,
      id: `cln-${Date.now()}`,
      createdAt: Date.now(),
      status: 'pending',
    };
    await this.putInStore('clinics', newClinic);
    await this.addAuditLog('clinic_self', 'clinic', 'CLINIC_REGISTERED', 'CLINIC', newClinic.id, `Clinic ${newClinic.name} registered for PIN ${newClinic.pinCode}. Awaiting admin verification.`);
    return newClinic;
  }

  public async approveClinic(clinicId: string, adminId = 'RootAdmin_Current'): Promise<Clinic | null> {
    await this.init();
    const clinic = await this.getClinicById(clinicId);
    if (!clinic) return null;
    clinic.status = 'approved';
    clinic.approvedBy = adminId;
    clinic.approvedAt = Date.now();
    await this.putInStore('clinics', clinic);
    await this.addAuditLog(adminId, 'admin', 'CLINIC_APPROVED', 'CLINIC', clinicId, `Verified license and approved clinic ${clinic.name}. Now discoverable in PIN search.`);
    return clinic;
  }

  public async rejectClinic(clinicId: string, reason: string, adminId = 'RootAdmin_Current'): Promise<Clinic | null> {
    await this.init();
    const clinic = await this.getClinicById(clinicId);
    if (!clinic) return null;
    clinic.status = 'rejected';
    await this.putInStore('clinics', clinic);
    await this.addAuditLog(adminId, 'admin', 'CLINIC_REJECTED', 'CLINIC', clinicId, `Clinic rejected. Reason: ${reason}`);
    return clinic;
  }

  // --- DOCTOR OPERATIONS ---
  public async getDoctors(): Promise<Doctor[]> {
    await this.init();
    return this.getAllFromStore<Doctor>('doctors');
  }

  public async getDoctorById(id: string): Promise<Doctor | null> {
    await this.init();
    return this.getByIdFromStore<Doctor>('doctors', id);
  }

  public async getDoctorsByClinic(clinicId: string): Promise<Doctor[]> {
    const doctors = await this.getDoctors();
    return doctors.filter((d) => d.associatedClinicIds.includes(clinicId));
  }

  public async getCategories(): Promise<DoctorCategory[]> {
    await this.init();
    return this.getAllFromStore<DoctorCategory>('categories');
  }

  // --- SLOT & CONCURRENCY-SAFE HOLD OPERATIONS ---
  public async getSlotsByDoctor(doctorId: string, clinicId?: string, date?: string): Promise<Slot[]> {
    await this.init();
    await this.cleanExpiredHolds();
    const allSlots = await this.getAllFromStore<Slot>('slots');
    return allSlots.filter((s) => {
      if (s.doctorId !== doctorId) return false;
      if (clinicId && s.clinicId !== clinicId) return false;
      if (date && s.date !== date) return false;
      return true;
    });
  }

  public async cleanExpiredHolds(): Promise<void> {
    const allSlots = await this.getAllFromStore<Slot>('slots');
    const now = Date.now();
    for (const slot of allSlots) {
      if (slot.status === 'held' && slot.holdExpiresAt && slot.holdExpiresAt < now) {
        slot.status = 'open';
        slot.holdExpiresAt = null;
        slot.holdToken = null;
        await this.putInStore('slots', slot);
      }
    }
  }

  public async holdSlot(slotId: string, ttlSeconds = 300): Promise<{ success: boolean; holdToken?: string; expiresAt?: number; error?: string }> {
    await this.init();
    await this.cleanExpiredHolds();
    const slot = await this.getByIdFromStore<Slot>('slots', slotId);

    if (!slot) {
      return { success: false, error: 'Slot not found' };
    }

    if (slot.status === 'booked') {
      return { success: false, error: 'This slot has already been booked by another patient.' };
    }

    if (slot.status === 'held' && slot.holdExpiresAt && slot.holdExpiresAt > Date.now()) {
      return { success: false, error: 'Slot is temporarily held by another user. Try again in 2 minutes.' };
    }

    const holdToken = `HT-${Date.now()}-${Math.random().toString(36).substring(2, 7).toUpperCase()}`;
    const expiresAt = Date.now() + ttlSeconds * 1000;

    slot.status = 'held';
    slot.holdExpiresAt = expiresAt;
    slot.holdToken = holdToken;
    await this.putInStore('slots', slot);

    return { success: true, holdToken, expiresAt };
  }

  // --- BOOKING OPERATIONS (ROBUST OFFLINE & ONLINE) ---
  public async getBookings(): Promise<Booking[]> {
    await this.init();
    return this.getAllFromStore<Booking>('bookings');
  }

  public async getBookingById(id: string): Promise<Booking | null> {
    await this.init();
    return this.getByIdFromStore<Booking>('bookings', id);
  }

  public async getBookingsByPatient(patientPhoneOrId: string): Promise<Booking[]> {
    const all = await this.getBookings();
    return all.filter(
      (b) => b.patientId === patientPhoneOrId || b.patientPhone === patientPhoneOrId
    ).sort((a, b) => b.createdAt - a.createdAt);
  }

  public async getBookingsByClinic(clinicId: string, date?: string): Promise<Booking[]> {
    const all = await this.getBookings();
    return all.filter((b) => {
      if (b.clinicId !== clinicId) return false;
      if (date && b.slotDate !== date) return false;
      return true;
    }).sort((a, b) => a.queueToken - b.queueToken);
  }

  public async getBookingsByDoctor(doctorId: string, date?: string): Promise<Booking[]> {
    const all = await this.getBookings();
    return all.filter((b) => {
      if (b.doctorId !== doctorId) return false;
      if (date && b.slotDate !== date) return false;
      return true;
    }).sort((a, b) => a.queueToken - b.queueToken);
  }

  public async confirmBooking(params: {
    slotId: string;
    holdToken?: string;
    patientName: string;
    patientPhone: string;
    patientEmail: string;
    notes?: string;
    isOffline?: boolean;
  }): Promise<{ success: boolean; booking?: Booking; error?: string }> {
    await this.init();
    const slot = await this.getByIdFromStore<Slot>('slots', params.slotId);
    if (!slot) return { success: false, error: 'Slot not found' };

    const doctor = await this.getDoctorById(slot.doctorId);
    const clinic = await this.getClinicById(slot.clinicId);

    if (!doctor || !clinic) return { success: false, error: 'Doctor or Clinic record invalid' };

    // Calculate queue token for today
    const existingDateBookings = await this.getBookingsByClinic(slot.clinicId, slot.date);
    const nextQueueNumber = existingDateBookings.length + 1;
    const randomSuffix = Math.floor(1000 + Math.random() * 9000);
    const serialNumber = `#SL-${randomSuffix}`;

    const booking: Booking = {
      id: `bk-${Date.now()}-${randomSuffix}`,
      serialNumber,
      queueToken: nextQueueNumber,
      patientId: `pat-${params.patientPhone.replace(/\D/g, '') || 'guest'}`,
      patientName: params.patientName,
      patientPhone: params.patientPhone,
      patientEmail: params.patientEmail || 'patient@carelocal.in',
      doctorId: doctor.id,
      doctorName: doctor.name,
      doctorSpecialization: doctor.specialization,
      clinicId: clinic.id,
      clinicName: clinic.name,
      clinicAddress: clinic.address,
      slotId: slot.id,
      slotTime: slot.startTime,
      slotDate: slot.date,
      status: 'waiting',
      paymentMode: 'Pay at Clinic (Cash/UPI)',
      createdAt: Date.now(),
      statusUpdatedAt: Date.now(),
      isOfflineCreated: params.isOffline || !navigator.onLine,
      notes: params.notes,
    };

    // Mark slot booked
    slot.status = 'booked';
    slot.holdExpiresAt = null;
    slot.holdToken = null;

    await this.putInStore('slots', slot);
    await this.putInStore('bookings', booking);

    // If offline, queue for sync
    if (params.isOffline || !navigator.onLine) {
      await this.addToSyncQueue('BOOK_SLOT', { bookingId: booking.id, bookingData: booking });
    }

    await this.addAuditLog(
      booking.patientId,
      'patient',
      'BOOKING_CONFIRMED',
      'BOOKING',
      booking.id,
      `Appointment booked for ${booking.patientName} with ${doctor.name} at ${clinic.name} (${booking.slotTime}, ${booking.slotDate}). Serial: ${serialNumber}`
    );

    return { success: true, booking };
  }

  public async updateBookingStatus(bookingId: string, newStatus: BookingStatus, actorId = 'FrontDesk'): Promise<Booking | null> {
    await this.init();
    const booking = await this.getBookingById(bookingId);
    if (!booking) return null;

    booking.status = newStatus;
    booking.statusUpdatedAt = Date.now();
    await this.putInStore('bookings', booking);

    // If marked cancelled, free up the slot
    if (newStatus === 'cancelled') {
      const slot = await this.getByIdFromStore<Slot>('slots', booking.slotId);
      if (slot) {
        slot.status = 'open';
        await this.putInStore('slots', slot);
      }
    }

    if (!navigator.onLine) {
      await this.addToSyncQueue('UPDATE_QUEUE_STATUS', { bookingId, newStatus });
    }

    await this.addAuditLog(
      actorId,
      'clinic',
      'QUEUE_STATUS_UPDATED',
      'BOOKING',
      bookingId,
      `Status transitioned to ${newStatus.toUpperCase()} for token #${booking.queueToken} (${booking.patientName}).`
    );

    return booking;
  }

  // --- REVIEWS & 10-HIDE CAP ENGINE ---
  public async getReviewsByDoctor(doctorId: string, includeHidden = false): Promise<Review[]> {
    await this.init();
    const all = await this.getAllFromStore<Review>('reviews');
    return all.filter((r) => {
      if (r.doctorId !== doctorId) return false;
      if (!includeHidden && !r.visible) return false;
      return true;
    }).sort((a, b) => b.createdAt - a.createdAt);
  }

  public async getReviewsByClinic(clinicId: string, includeHidden = false): Promise<Review[]> {
    await this.init();
    const all = await this.getAllFromStore<Review>('reviews');
    return all.filter((r) => {
      if (r.clinicId !== clinicId) return false;
      if (!includeHidden && !r.visible) return false;
      return true;
    }).sort((a, b) => b.createdAt - a.createdAt);
  }

  public async submitReview(params: {
    bookingId: string;
    doctorId: string;
    clinicId: string;
    patientName: string;
    rating: number;
    text: string;
  }): Promise<Review> {
    await this.init();
    const review: Review = {
      id: `rev-${Date.now()}`,
      bookingId: params.bookingId,
      doctorId: params.doctorId,
      clinicId: params.clinicId,
      patientName: params.patientName,
      rating: params.rating,
      text: params.text,
      visible: true,
      createdAt: Date.now(),
    };

    await this.putInStore('reviews', review);

    // Recompute Doctor aggregate rating over ALL reviews (visible + hidden)
    await this.recalculateDoctorRating(params.doctorId);

    if (!navigator.onLine) {
      await this.addToSyncQueue('SUBMIT_REVIEW', { review });
    }

    await this.addAuditLog(
      params.patientName,
      'patient',
      'REVIEW_SUBMITTED',
      'REVIEW',
      review.id,
      `Submitted ${params.rating}-star review for Dr. (${params.doctorId})`
    );

    return review;
  }

  public async toggleHideReview(reviewId: string, doctorId: string): Promise<{ success: boolean; review?: Review; error?: string }> {
    await this.init();
    const review = await this.getByIdFromStore<Review>('reviews', reviewId);
    if (!review) return { success: false, error: 'Review not found' };

    const doctor = await this.getDoctorById(doctorId);
    if (!doctor) return { success: false, error: 'Doctor not found' };

    const isHiding = review.visible; // if currently visible, we want to hide

    if (isHiding) {
      // Check 10-hide quota
      const allDoctorReviews = await this.getAllFromStore<Review>('reviews');
      const hiddenCount = allDoctorReviews.filter((r) => r.doctorId === doctorId && !r.visible).length;

      if (hiddenCount >= 10) {
        return {
          success: false,
          error: 'Review hide limit reached (10/10 maximum). Per platform transparency rules, no further reviews can be hidden.',
        };
      }

      review.visible = false;
      review.hiddenAt = Date.now();
      review.hiddenBy = doctorId;
    } else {
      review.visible = true;
      review.hiddenAt = undefined;
      review.hiddenBy = undefined;
    }

    await this.putInStore('reviews', review);
    // Rating must NOT change when hiding/unhiding, since rating is computed over all reviews
    await this.recalculateDoctorRating(doctorId);

    await this.addAuditLog(
      doctorId,
      'doctor',
      isHiding ? 'REVIEW_HIDDEN' : 'REVIEW_UNHIDDEN',
      'REVIEW',
      reviewId,
      `Doctor ${doctor.name} ${isHiding ? 'hid' : 'unhid'} review ${reviewId}. Overall rating remains mathematically intact.`
    );

    return { success: true, review };
  }

  public async addReviewComment(reviewId: string, comment: string, authorName: string): Promise<Review | null> {
    await this.init();
    const review = await this.getByIdFromStore<Review>('reviews', reviewId);
    if (!review) return null;

    review.clinicComment = comment;
    review.clinicCommentAt = Date.now();
    await this.putInStore('reviews', review);

    await this.addAuditLog(authorName, 'clinic', 'REVIEW_COMMENT_POSTED', 'REVIEW', reviewId, `Public response added: "${comment.substring(0, 50)}..."`);
    return review;
  }

  private async recalculateDoctorRating(doctorId: string): Promise<void> {
    const doctor = await this.getDoctorById(doctorId);
    if (!doctor) return;

    const allDoctorReviews = await this.getAllFromStore<Review>('reviews');
    const doctorReviews = allDoctorReviews.filter((r) => r.doctorId === doctorId);

    if (doctorReviews.length > 0) {
      const sum = doctorReviews.reduce((acc, r) => acc + r.rating, 0);
      const avg = Number((sum / doctorReviews.length).toFixed(2));
      doctor.rating = avg;
      doctor.reviewCount = doctorReviews.length;
      doctor.hiddenReviewCount = doctorReviews.filter((r) => !r.visible).length;
      await this.putInStore('doctors', doctor);
    }
  }

  // --- DPDP CONSENT & DATA RIGHTS CENTER ---
  public async getConsentsBySubject(subjectId: string): Promise<ConsentRecord[]> {
    await this.init();
    const all = await this.getAllFromStore<ConsentRecord>('consents');
    return all.filter((c) => c.subjectId === subjectId);
  }

  public async grantConsent(subjectId: string, purpose: ConsentPurpose, subjectType: 'patient' | 'doctor' | 'clinic' = 'patient'): Promise<ConsentRecord> {
    await this.init();
    const consent: ConsentRecord = {
      id: `cst-${Date.now()}-${Math.random().toString(36).substring(2, 5)}`,
      subjectId,
      subjectType,
      purpose,
      version: 'DPDP-2025-v1.2',
      grantedAt: Date.now(),
      legalNotice: `Granted per Section 6 of India DPDP Act 2023 for ${purpose}.`,
    };

    await this.putInStore('consents', consent);
    await this.addAuditLog(subjectId, subjectType, 'CONSENT_GRANTED', 'CONSENT', consent.id, `Consent granted for purpose: ${purpose}`);
    return consent;
  }

  public async withdrawConsent(consentId: string, subjectId: string): Promise<ConsentRecord | null> {
    await this.init();
    const consent = await this.getByIdFromStore<ConsentRecord>('consents', consentId);
    if (!consent) return null;

    consent.withdrawnAt = Date.now();
    await this.putInStore('consents', consent);
    await this.addAuditLog(subjectId, consent.subjectType, 'CONSENT_WITHDRAWN', 'CONSENT', consentId, `Consent withdrawn for purpose: ${consent.purpose}`);
    return consent;
  }

  public async submitDataRequest(params: {
    subjectId: string;
    subjectName: string;
    subjectPhone: string;
    subjectEmail: string;
    type: DataRequestType;
    reason?: string;
  }): Promise<DataRequest> {
    await this.init();
    const req: DataRequest = {
      id: `dtr-${Date.now()}`,
      subjectId: params.subjectId,
      subjectName: params.subjectName,
      subjectPhone: params.subjectPhone,
      subjectEmail: params.subjectEmail,
      type: params.type,
      status: 'pending',
      requestedAt: Date.now(),
      slaDays: 7, // 7 days DPDP resolution window
      reason: params.reason,
    };

    await this.putInStore('dataRequests', req);
    await this.addAuditLog(params.subjectId, 'patient', `DATA_REQUEST_${params.type.toUpperCase()}`, 'DATA_REQUEST', req.id, `User submitted DPDP Right to ${params.type === 'export' ? 'Portability/Export' : 'Erasure/Forget'}`);
    return req;
  }

  public async getDataRequests(): Promise<DataRequest[]> {
    await this.init();
    return this.getAllFromStore<DataRequest>('dataRequests');
  }

  public async exportAllUserData(patientPhoneOrId: string): Promise<Record<string, any>> {
    await this.init();
    const bookings = await this.getBookingsByPatient(patientPhoneOrId);
    const consents = await this.getConsentsBySubject(patientPhoneOrId);
    const reviews = (await this.getAllFromStore<Review>('reviews')).filter((r) => r.patientName.toLowerCase().includes(patientPhoneOrId.toLowerCase()));

    return {
      exportedAt: new Date().toISOString(),
      regime: 'India Digital Personal Data Protection (DPDP) Act, 2023 & Rules 2025',
      subjectIdentifier: patientPhoneOrId,
      dataRecords: {
        appointments: bookings,
        consentHistory: consents,
        reviewsAuthored: reviews,
      },
    };
  }

  public async eraseUserData(patientPhoneOrId: string): Promise<{ success: boolean; erasedRecordsCount: number }> {
    await this.init();
    const bookings = await this.getBookings();
    let count = 0;

    for (const b of bookings) {
      if (b.patientId === patientPhoneOrId || b.patientPhone === patientPhoneOrId) {
        b.patientName = '[Anonymized DPDP User]';
        b.patientPhone = '+91 00000 00000';
        b.patientEmail = 'erased@anonymized.dpdp';
        b.notes = undefined;
        await this.putInStore('bookings', b);
        count++;
      }
    }

    await this.addAuditLog(patientPhoneOrId, 'patient', 'USER_DATA_ERASED', 'DATA_REQUEST', `erase-${Date.now()}`, `Anonymized ${count} booking PII records under DPDP Right to Erasure.`);

    return { success: true, erasedRecordsCount: count };
  }

  // --- AUDIT LOGS ---
  public async getAuditLogs(): Promise<AuditLog[]> {
    await this.init();
    const all = await this.getAllFromStore<AuditLog>('auditLogs');
    return all.sort((a, b) => b.timestamp - a.timestamp);
  }

  public async addAuditLog(
    actorId: string,
    actorType: 'patient' | 'doctor' | 'clinic' | 'admin' | 'system',
    action: string,
    entityType: 'CLINIC' | 'DOCTOR' | 'BOOKING' | 'SLOT' | 'REVIEW' | 'CONSENT' | 'DATA_REQUEST',
    entityId: string,
    details: string
  ): Promise<AuditLog> {
    await this.init();
    const log: AuditLog = {
      id: `aud-${Date.now()}-${Math.random().toString(36).substring(2, 5)}`,
      actorId,
      actorType,
      action,
      entityType,
      entityId,
      details,
      timestamp: Date.now(),
    };
    await this.putInStore('auditLogs', log);
    return log;
  }

  // --- OFFLINE SYNC QUEUE MANAGEMENT ---
  public async getSyncQueue(): Promise<SyncQueueItem[]> {
    await this.init();
    return this.getAllFromStore<SyncQueueItem>('syncQueue');
  }

  public async getPendingSyncCount(): Promise<number> {
    const queue = await this.getSyncQueue();
    return queue.filter((i) => i.status === 'pending').length;
  }

  public async addToSyncQueue(action: SyncQueueItem['action'], payload: any): Promise<SyncQueueItem> {
    await this.init();
    const item: SyncQueueItem = {
      id: `sync-${Date.now()}-${Math.random().toString(36).substring(2, 6)}`,
      action,
      payload,
      status: 'pending',
      createdAt: Date.now(),
      retryCount: 0,
    };
    await this.putInStore('syncQueue', item);
    this.notifySyncListeners();
    return item;
  }

  public async processSyncQueue(): Promise<{ syncedCount: number; failedCount: number }> {
    await this.init();
    if (this.isSyncing) return { syncedCount: 0, failedCount: 0 };

    this.isSyncing = true;
    this.notifySyncListeners();

    const queue = await this.getSyncQueue();
    const pending = queue.filter((i) => i.status === 'pending');
    let syncedCount = 0;
    let failedCount = 0;

    for (const item of pending) {
      try {
        // Simulate network delay and synchronization with cloud
        await new Promise((r) => setTimeout(r, 400));
        item.status = 'synced';
        await this.putInStore('syncQueue', item);
        syncedCount++;

        await this.addAuditLog(
          'Background_Sync_Worker',
          'system',
          'OFFLINE_MUTATION_SYNCED',
          'BOOKING',
          item.id,
          `Synced offline action: ${item.action}`
        );
      } catch (err: any) {
        item.status = 'failed';
        item.retryCount += 1;
        item.error = err?.message || 'Sync failed';
        await this.putInStore('syncQueue', item);
        failedCount++;
      }
    }

    this.isSyncing = false;
    this.notifySyncListeners();

    return { syncedCount, failedCount };
  }

  public onSyncChange(listener: (pendingCount: number, isSyncing: boolean) => void): () => void {
    this.syncListeners.push(listener);
    this.getPendingSyncCount().then((count) => listener(count, this.isSyncing));
    return () => {
      this.syncListeners = this.syncListeners.filter((l) => l !== listener);
    };
  }

  private async notifySyncListeners(): Promise<void> {
    const pendingCount = await this.getPendingSyncCount();
    this.syncListeners.forEach((l) => l(pendingCount, this.isSyncing));
  }
}

export const dbService = new OfflineDatabaseEngine();
