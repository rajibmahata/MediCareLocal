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

  public async resetToSeedData(): Promise<void> {
    if (typeof localStorage !== 'undefined') {
      localStorage.removeItem('carelocal_seeded');
      this.initLocalStorageFallback();
    }
    if (this.db) {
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
      if (typeof localStorage !== 'undefined' && !localStorage.getItem('carelocal_seeded')) {
        this.initLocalStorageFallback();
      }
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
        if (typeof localStorage !== 'undefined' && !localStorage.getItem('carelocal_seeded')) {
          this.initLocalStorageFallback();
        }
        const data = localStorage.getItem(`carelocal_${storeName}`);
        resolve(data ? JSON.parse(data) : []);
      }
    });
  }

  private async getByIdFromStore<T>(storeName: DBStoreName, id: string): Promise<T | null> {
    if (!this.db) {
      if (typeof localStorage !== 'undefined' && !localStorage.getItem('carelocal_seeded')) {
        this.initLocalStorageFallback();
      }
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
        if (typeof localStorage !== 'undefined' && !localStorage.getItem('carelocal_seeded')) {
          this.initLocalStorageFallback();
        }
        const items: T[] = JSON.parse(localStorage.getItem(`carelocal_${storeName}`) || '[]');
        resolve((items as any).find((item: any) => item.id === id) || null);
      }
    });
  }

  private async putInStore<T extends { id: string }>(storeName: DBStoreName, item: T): Promise<void> {
    if (!this.db) {
      if (typeof localStorage !== 'undefined' && !localStorage.getItem('carelocal_seeded')) {
        this.initLocalStorageFallback();
      }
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

  public async createClinic(params: {
    name: string;
    address: string;
    pinCode: string;
    areaName: string;
    city: string;
    state: string;
    latitude: number;
    longitude: number;
    phone: string;
    emergencyPhone?: string;
    facilities: string[];
    openingHours: string;
    operatingDays: string[];
    licenseDocUrl?: string;
    licenseNumber: string;
  }): Promise<Clinic> {
    await this.init();
    const newClinic: Clinic = {
      id: `cln-${Date.now()}`,
      name: params.name,
      email: `contact@${params.name.toLowerCase().replace(/\s+/g, '')}.in`,
      phone: params.phone,
      geo: { lat: params.latitude, lng: params.longitude },
      address: params.address,
      area: params.areaName,
      pinCode: params.pinCode,
      serviceRadiusKm: 5,
      status: 'pending',
      facilities: params.facilities,
      openingHours: params.openingHours,
      createdAt: Date.now(),
      registrationNumber: params.licenseNumber,
      licenseDocUrl: params.licenseDocUrl,
      coverImage: 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=600&q=80',
    };
    await this.putInStore('clinics', newClinic);
    await this.addAuditLog('clinic_self', 'clinic', 'CLINIC_REGISTERED', 'CLINIC', newClinic.id, `Clinic ${newClinic.name} registered for PIN ${newClinic.pinCode}. Awaiting admin verification.`);
    return newClinic;
  }

  public async updateClinic(id: string, updates: Partial<Clinic>): Promise<Clinic | null> {
    await this.init();
    const clinic = await this.getClinicById(id);
    if (!clinic) return null;
    const updated = { ...clinic, ...updates };
    await this.putInStore('clinics', updated);
    await this.addAuditLog('clinic_admin', 'clinic', 'CLINIC_UPDATED', 'CLINIC', id, `Clinic profile updated.`);
    return updated;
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
    const docs = await this.getAllFromStore<Doctor>('doctors');
    // Ensure social links and rich fields from seed are preserved if upgraded
    return docs.map((d) => {
      const seedMatch = SEED_DOCTORS.find((s) => s.id === d.id);
      if (seedMatch && !d.socialLinks && seedMatch.socialLinks) {
        return {
          ...d,
          socialLinks: seedMatch.socialLinks,
          education: d.education || seedMatch.education,
          awards: d.awards || seedMatch.awards,
          specialistInterests: d.specialistInterests || seedMatch.specialistInterests,
          opdScheduleInfo: d.opdScheduleInfo || seedMatch.opdScheduleInfo,
        };
      }
      return d;
    });
  }

  public async getDoctorById(id: string): Promise<Doctor | null> {
    await this.init();
    const doc = await this.getByIdFromStore<Doctor>('doctors', id);
    if (!doc) return null;
    const seedMatch = SEED_DOCTORS.find((s) => s.id === doc.id);
    if (seedMatch && !doc.socialLinks && seedMatch.socialLinks) {
      return {
        ...doc,
        socialLinks: seedMatch.socialLinks,
        education: doc.education || seedMatch.education,
        awards: doc.awards || seedMatch.awards,
        specialistInterests: doc.specialistInterests || seedMatch.specialistInterests,
        opdScheduleInfo: doc.opdScheduleInfo || seedMatch.opdScheduleInfo,
      };
    }
    return doc;
  }

  public async getDoctorsByClinic(clinicId: string): Promise<Doctor[]> {
    const doctors = await this.getDoctors();
    return doctors.filter((d) => d.associatedClinicIds.includes(clinicId));
  }

  public async createDoctor(params: {
    name: string;
    specialization: string;
    categoryId: string;
    regNumber: string;
    councilName: string;
    experienceYears: number;
    qualification: string;
    consultationFee: number;
    languages: string[];
    bio: string;
    clinicId: string;
    clinicName: string;
    photoUrl?: string;
    availableDays?: string[];
    rating?: number;
    totalReviews?: number;
    visibleReviewsCount?: number;
    hiddenReviewsCount?: number;
    isAvailableToday?: boolean;
    maxDailyTokens?: number;
    currentDailyTokens?: number;
    socialLinks?: Doctor['socialLinks'];
    education?: string[];
    awards?: string[];
    specialistInterests?: string[];
    opdScheduleInfo?: string;
  }): Promise<Doctor> {
    await this.init();
    const newDoc: Doctor = {
      id: `doc-${Date.now()}`,
      name: params.name,
      categoryId: params.categoryId,
      categoryName: params.specialization,
      qualification: params.qualification,
      specialization: params.specialization,
      experienceYears: params.experienceYears,
      registrationNumber: params.regNumber,
      contactNumber: '+91 98200 11223',
      verificationStatus: 'verified',
      consultationFee: params.consultationFee,
      rating: params.rating || 5.0,
      reviewCount: params.totalReviews || 1,
      associatedClinicIds: [params.clinicId],
      bio: params.bio,
      languages: params.languages,
      avatarUrl: params.photoUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=400&q=80',
      hiddenReviewCount: params.hiddenReviewsCount || 0,
      socialLinks: params.socialLinks || {},
      education: params.education,
      awards: params.awards,
      specialistInterests: params.specialistInterests,
      opdScheduleInfo: params.opdScheduleInfo,
    };
    await this.putInStore('doctors', newDoc);

    // Auto generate initial slots for today and tomorrow
    const today = new Date().toISOString().split('T')[0];
    const tomorrow = new Date(Date.now() + 86400000).toISOString().split('T')[0];
    await this.generateDoctorSlots(newDoc.id, params.clinicId, today, '09:00 AM', '12:00 PM', 30, params.consultationFee);
    await this.generateDoctorSlots(newDoc.id, params.clinicId, tomorrow, '09:00 AM', '12:00 PM', 30, params.consultationFee);

    await this.addAuditLog('clinic_desk', 'clinic', 'DOCTOR_REGISTERED', 'DOCTOR', newDoc.id, `Dr. ${newDoc.name} registered under clinic ${params.clinicName} (Reg: ${newDoc.registrationNumber}).`);
    return newDoc;
  }

  public async registerDoctor(docData: Omit<Doctor, 'id'> & { id?: string }): Promise<Doctor> {
    await this.init();
    const newDoc: Doctor = {
      ...docData,
      id: docData.id || `doc-${Date.now()}`,
      verificationStatus: 'verified',
    };
    await this.putInStore('doctors', newDoc);

    const today = new Date().toISOString().split('T')[0];
    const tomorrow = new Date(Date.now() + 86400000).toISOString().split('T')[0];
    const clinicId = newDoc.associatedClinicIds?.[0] || 'cln-001';
    await this.generateDoctorSlots(newDoc.id, clinicId, today, '09:00 AM', '01:00 PM', 30, newDoc.consultationFee);
    await this.generateDoctorSlots(newDoc.id, clinicId, tomorrow, '09:00 AM', '01:00 PM', 30, newDoc.consultationFee);

    await this.addAuditLog('clinic_desk', 'clinic', 'DOCTOR_REGISTERED', 'DOCTOR', newDoc.id, `Dr. ${newDoc.name} registered and onboarded.`);
    return newDoc;
  }

  public async updateDoctor(id: string, updates: Partial<Doctor>): Promise<Doctor | null> {
    await this.init();
    const doc = await this.getDoctorById(id);
    if (!doc) return null;
    const updated: Doctor = {
      ...doc,
      ...updates,
      socialLinks: updates.socialLinks ? { ...(doc.socialLinks || {}), ...updates.socialLinks } : doc.socialLinks,
    };
    await this.putInStore('doctors', updated);
    await this.addAuditLog(id, 'doctor', 'DOCTOR_UPDATED', 'DOCTOR', id, `Doctor profile details updated.`);
    return updated;
  }

  // --- CATEGORY OPERATIONS ---
  public async getCategories(): Promise<DoctorCategory[]> {
    await this.init();
    return this.getAllFromStore<DoctorCategory>('categories');
  }

  public async createCategory(category: DoctorCategory): Promise<DoctorCategory> {
    await this.init();
    await this.putInStore('categories', category);
    await this.addAuditLog('RootAdmin', 'admin', 'CATEGORY_CREATED', 'CLINIC', category.id, `Specialty category created: ${category.name}`);
    return category;
  }

  public async updateCategory(id: string, updates: Partial<DoctorCategory>): Promise<DoctorCategory | null> {
    await this.init();
    const cat = await this.getByIdFromStore<DoctorCategory>('categories', id);
    if (!cat) return null;
    const updated = { ...cat, ...updates };
    await this.putInStore('categories', updated);
    await this.addAuditLog('RootAdmin', 'admin', 'CATEGORY_UPDATED', 'CLINIC', id, `Specialty category updated: ${updated.name}`);
    return updated;
  }

  public async deleteCategory(id: string): Promise<void> {
    await this.init();
    await this.deleteFromStore('categories', id);
    await this.addAuditLog('RootAdmin', 'admin', 'CATEGORY_DELETED', 'CLINIC', id, `Specialty category removed: ${id}`);
  }

  // --- SLOT & CONCURRENCY-SAFE HOLD OPERATIONS ---
  public async createSlot(slot: Slot): Promise<Slot> {
    await this.init();
    await this.putInStore('slots', slot);
    return slot;
  }

  public async generateDoctorSlots(
    doctorId: string,
    clinicId: string,
    date: string,
    startTime: string,
    endTime: string,
    intervalMinutes = 30,
    price = 500
  ): Promise<Slot[]> {
    await this.init();
    const createdSlots: Slot[] = [];

    // Parse times (e.g. "09:00 AM" to "12:00 PM")
    const times = [
      '09:00 AM - 09:30 AM',
      '09:30 AM - 10:00 AM',
      '10:00 AM - 10:30 AM',
      '10:30 AM - 11:00 AM',
      '11:00 AM - 11:30 AM',
      '11:30 AM - 12:00 PM',
      '04:00 PM - 04:30 PM',
      '04:30 PM - 05:00 PM',
      '05:00 PM - 05:30 PM',
      '05:30 PM - 06:00 PM',
    ];

    for (let i = 0; i < times.length; i++) {
      const [start, end] = times[i].split(' - ');
      const slot: Slot = {
        id: `slt-${doctorId}-${date}-${start.replace(/\s+/g, '')}`,
        doctorId,
        clinicId,
        date,
        startTime: start,
        endTime: end,
        status: 'open',
        holdExpiresAt: null,
        holdToken: null,
        price,
      };
      await this.putInStore('slots', slot);
      createdSlots.push(slot);
    }

    await this.addAuditLog(doctorId, 'doctor', 'SLOTS_GENERATED', 'SLOT', doctorId, `Generated ${createdSlots.length} appointment slots for date ${date}`);
    return createdSlots;
  }

  public async cancelDoctorSlot(
    slotId: string, 
    reason: string, 
    alternateDate?: string
  ): Promise<{ success: boolean; affectedBookingsCount: number; alternateDate?: string }> {
    await this.init();
    const slot = await this.getByIdFromStore<Slot>('slots', slotId);
    if (!slot) return { success: false, affectedBookingsCount: 0 };

    slot.status = 'cancelled';
    slot.cancellationReason = reason;
    slot.alternateDateNote = alternateDate ? `Suggested Alternate Date: ${alternateDate}` : undefined;
    slot.updatedAt = Date.now();
    await this.putInStore('slots', slot);

    // Cancel any bookings for this slot and record alternate date note for patient visibility
    const allBookings = await this.getBookings();
    const affected = allBookings.filter((b) => b.slotId === slotId && b.status !== 'cancelled');
    for (const b of affected) {
      b.status = 'cancelled';
      const altNote = alternateDate ? ` | Alternate Available Date: ${alternateDate}` : '';
      b.notes = `Cancelled by Doctor: ${reason}${altNote}`;
      b.statusUpdatedAt = Date.now();
      await this.putInStore('bookings', b);
    }

    await this.addAuditLog(
      slot.doctorId,
      'doctor',
      'SLOT_CANCELLED',
      'SLOT',
      slotId,
      `Slot cancelled (${slot.startTime}, ${slot.date}). ${affected.length} patient appointments notified. Reason: ${reason}${alternateDate ? ` (Alternate Date: ${alternateDate})` : ''}`
    );
    return { success: true, affectedBookingsCount: affected.length, alternateDate };
  }

  public async rescheduleDoctorSlot(
    slotId: string,
    alternateDate: string,
    alternateStartTime: string,
    alternateEndTime: string,
    reason: string
  ): Promise<{ success: boolean; affectedBookingsCount: number; newSlotId: string }> {
    await this.init();
    const oldSlot = await this.getByIdFromStore<Slot>('slots', slotId);
    if (!oldSlot) return { success: false, affectedBookingsCount: 0, newSlotId: '' };

    // Mark old slot as rescheduled
    oldSlot.status = 'rescheduled';
    oldSlot.rescheduledToDate = alternateDate;
    oldSlot.rescheduledToTime = alternateStartTime;
    oldSlot.cancellationReason = reason;
    oldSlot.updatedAt = Date.now();
    await this.putInStore('slots', oldSlot);

    // Create or find the replacement slot on the alternate date
    const newSlotId = `slt-${oldSlot.doctorId}-${alternateDate}-${alternateStartTime.replace(/\s+/g, '')}`;
    let newSlot = await this.getByIdFromStore<Slot>('slots', newSlotId);
    if (!newSlot) {
      newSlot = {
        id: newSlotId,
        doctorId: oldSlot.doctorId,
        clinicId: oldSlot.clinicId,
        date: alternateDate,
        startTime: alternateStartTime,
        endTime: alternateEndTime,
        status: 'booked', // Mark as booked by rescheduled patients
        holdExpiresAt: null,
        holdToken: null,
        price: oldSlot.price,
        updatedAt: Date.now(),
      };
    } else {
      newSlot.status = 'booked';
    }
    await this.putInStore('slots', newSlot);

    // Move existing bookings to the new slot and mark with reschedule notice
    const allBookings = await this.getBookings();
    const affected = allBookings.filter((b) => b.slotId === slotId && b.status !== 'cancelled');
    for (const b of affected) {
      b.slotId = newSlotId;
      b.slotDate = alternateDate;
      b.slotTime = `${alternateStartTime} - ${alternateEndTime}`;
      b.status = 'booked';
      b.notes = `Rescheduled by Doctor to ${alternateDate} (${alternateStartTime}). Reason: ${reason}`;
      b.statusUpdatedAt = Date.now();
      await this.putInStore('bookings', b);
    }

    await this.addAuditLog(
      oldSlot.doctorId,
      'doctor',
      'SLOT_RESCHEDULED',
      'SLOT',
      slotId,
      `Slot moved from ${oldSlot.date} (${oldSlot.startTime}) to ${alternateDate} (${alternateStartTime}). ${affected.length} patient appointments rescheduled. Reason: ${reason}`
    );

    return { success: true, affectedBookingsCount: affected.length, newSlotId };
  }

  public async bulkCancelDoctorDay(
    doctorId: string,
    date: string,
    reason: string,
    alternateDate?: string
  ): Promise<{ success: boolean; affectedSlotsCount: number; affectedBookingsCount: number }> {
    await this.init();
    const docSlots = await this.getSlotsByDoctor(doctorId, undefined, date);
    let affectedBookings = 0;

    for (const slot of docSlots) {
      if (slot.status !== 'cancelled') {
        const res = await this.cancelDoctorSlot(slot.id, reason, alternateDate);
        affectedBookings += res.affectedBookingsCount;
      }
    }

    await this.addAuditLog(
      doctorId,
      'doctor',
      'DAY_SCHEDULE_CANCELLED',
      'SLOT',
      date,
      `Entire day schedule cancelled for ${date}. ${docSlots.length} slots cancelled, ${affectedBookings} bookings notified.${alternateDate ? ` Suggested alternate date: ${alternateDate}` : ''}`
    );

    return {
      success: true,
      affectedSlotsCount: docSlots.length,
      affectedBookingsCount: affectedBookings,
    };
  }

  public async createSingleDoctorSlot(
    doctorId: string,
    clinicId: string,
    date: string,
    startTime: string,
    endTime: string,
    price = 500
  ): Promise<Slot> {
    await this.init();
    const slotId = `slt-${doctorId}-${date}-${startTime.replace(/\s+/g, '')}-${Date.now().toString().slice(-4)}`;
    const slot: Slot = {
      id: slotId,
      doctorId,
      clinicId,
      date,
      startTime,
      endTime,
      status: 'open',
      holdExpiresAt: null,
      holdToken: null,
      price,
      updatedAt: Date.now(),
    };
    await this.putInStore('slots', slot);
    await this.addAuditLog(doctorId, 'doctor', 'SLOT_CREATED', 'SLOT', slot.id, `New slot created: ${date} (${startTime} - ${endTime})`);
    return slot;
  }

  public async createCustomSlot(params: {
    doctorId: string;
    clinicId: string;
    date: string;
    startTime: string;
    endTime: string;
    price?: number;
  }): Promise<Slot> {
    return this.createSingleDoctorSlot(
      params.doctorId,
      params.clinicId,
      params.date,
      params.startTime,
      params.endTime,
      params.price || 500
    );
  }

  public async bulkCancelSlotsByDate(
    doctorId: string,
    clinicId: string,
    date: string,
    reason: string,
    alternateDate?: string
  ): Promise<{ success: boolean; affectedSlotsCount: number; affectedBookingsCount: number }> {
    return this.bulkCancelDoctorDay(doctorId, date, reason, alternateDate);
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

  public async getSlotById(slotId: string): Promise<Slot | null> {
    await this.init();
    return this.getByIdFromStore<Slot>('slots', slotId);
  }

  // Mutex locks for atomic slot operations
  private slotLocks = new Map<string, Promise<void>>();

  public async holdSlot(slotId: string, ttlSeconds = 300): Promise<{ success: boolean; holdToken?: string; expiresAt?: number; error?: string }> {
    while (this.slotLocks.has(slotId)) {
      await this.slotLocks.get(slotId);
    }

    let releaseLock: () => void = () => {};
    const lockPromise = new Promise<void>((resolve) => {
      releaseLock = resolve;
    });
    this.slotLocks.set(slotId, lockPromise);

    try {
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
    } finally {
      this.slotLocks.delete(slotId);
      releaseLock();
    }
  }

  public async releaseSlot(slotId: string, holdToken?: string): Promise<boolean> {
    await this.init();
    const slot = await this.getByIdFromStore<Slot>('slots', slotId);
    if (!slot) return false;

    if (slot.status === 'held') {
      if (holdToken && slot.holdToken && slot.holdToken !== holdToken) {
        return false;
      }
      slot.status = 'open';
      slot.holdToken = null;
      slot.holdExpiresAt = null;
      await this.putInStore('slots', slot);
      return true;
    }
    return false;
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
    const cleanQuery = patientPhoneOrId.replace(/\D/g, '');
    return all.filter((b) => {
      if (b.patientId === patientPhoneOrId) return true;
      if (b.patientPhone === patientPhoneOrId) return true;
      if (cleanQuery && b.patientPhone && b.patientPhone.replace(/\D/g, '').endsWith(cleanQuery.slice(-10))) return true;
      return false;
    }).sort((a, b) => b.createdAt - a.createdAt);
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
    patientEmail?: string;
    notes?: string;
    isOffline?: boolean;
    age?: number;
    gender?: string;
  }): Promise<{ success: boolean; booking?: Booking; error?: string }> {
    await this.init();
    const slot = await this.getByIdFromStore<Slot>('slots', params.slotId);
    if (!slot) return { success: false, error: 'Slot not found' };

    if (slot.status === 'booked') {
      return { success: false, error: 'This slot has already been booked by another patient.' };
    }

    if (slot.status === 'held') {
      if (!params.holdToken || (slot.holdToken && params.holdToken !== slot.holdToken)) {
        return { success: false, error: 'Invalid or expired slot hold token. Please hold the slot again.' };
      }
      if (slot.holdExpiresAt && slot.holdExpiresAt < Date.now()) {
        return { success: false, error: 'Slot hold expired. Please re-hold your slot.' };
      }
    } else if (params.holdToken && params.holdToken !== slot.holdToken) {
      return { success: false, error: 'Invalid hold token for this slot.' };
    }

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

  public async toggleHideReview(
    reviewId: string,
    doctorId: string,
    reason?: string
  ): Promise<{ success: boolean; review?: Review; error?: string; currentHiddenCount?: number; maxAllowed?: number }> {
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

    return {
      success: true,
      review,
      currentHiddenCount: doctor.hiddenReviewCount,
      maxAllowed: 10,
    };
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
      userPhone: patientPhoneOrId,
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
    const cleanTarget = patientPhoneOrId.replace(/\D/g, '');

    for (const b of bookings) {
      const bPhoneClean = b.patientPhone ? b.patientPhone.replace(/\D/g, '') : '';
      const matchesPhone = cleanTarget && bPhoneClean.endsWith(cleanTarget.slice(-10));
      const matchesId = b.patientId === patientPhoneOrId;

      if (matchesId || matchesPhone) {
        b.patientId = `pat-erased-${Date.now()}`;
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
