/**
 * CareLocal Authentication & Multi-Persona Session Service
 * Provides Phone OTP authentication with simulated JWT generation,
 * MFA challenge verification for Admin/Clinic roles, and persona quick-switching.
 */

import { PortalRole } from '../types';
import { nativeFeedback } from './nativeFeedback';
import { safeStorage } from './safeStorage';

export interface DependentMember {
  id: string;
  name: string;
  relation: string;
  age: number;
  gender: string;
  bloodGroup?: string;
  allergies?: string;
}

export interface UserProfile {
  id: string;
  name: string;
  phone: string;
  email: string;
  role: PortalRole;
  token: string;
  mfaVerified?: boolean;
  avatarUrl?: string;
  specialtyOrClinicName?: string;
  // Patient / Customer specific fields
  age?: number;
  gender?: string;
  bloodGroup?: string;
  emergencyContact?: string;
  allergies?: string;
  medicalHistory?: string;
  address?: string;
  pinCode?: string;
  dependents?: DependentMember[];
  // Doctor specific fields
  regNumber?: string;
  qualification?: string;
  specialization?: string;
  experienceYears?: number;
  consultationFee?: number;
  bio?: string;
  languages?: string[];
  associatedClinicId?: string;
  // Clinic specific fields
  clinicRegistrationNumber?: string;
  facilities?: string[];
  openingHours?: string;
  deskManagerName?: string;
  chamberCount?: number;
  licenseDocUrl?: string;
}

export const DEMO_PRESET_PROFILES: UserProfile[] = [
  {
    id: 'pat-001',
    name: 'Rahul Sharma',
    phone: '9876543210',
    email: 'rahul.sharma@example.com',
    role: 'patient',
    token: 'jwt_mock_patient_rahul_9876543210',
    avatarUrl: 'https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=120&q=80',
    age: 34,
    gender: 'Male',
    bloodGroup: 'O+',
    emergencyContact: 'Pooja Sharma (+91 98765 43211)',
    allergies: 'Penicillin, Dust Mites',
    medicalHistory: 'Mild Hypertension (Under Medication)',
    address: 'Flat 402, Sai Residency, 12th Main Road, Indiranagar',
    pinCode: '560038',
    dependents: [
      { id: 'dep-1', name: 'Aarav Sharma', relation: 'Son', age: 7, gender: 'Male', bloodGroup: 'O+' },
      { id: 'dep-2', name: 'Kavita Sharma', relation: 'Mother', age: 62, gender: 'Female', bloodGroup: 'B+', allergies: 'Sulfa Drugs' },
    ],
  },
  {
    id: 'pat-002',
    name: 'Priya Patel',
    phone: '9845011223',
    email: 'priya.patel@example.com',
    role: 'patient',
    token: 'jwt_mock_patient_priya_9845011223',
    avatarUrl: 'https://images.unsplash.com/photo-1544005313-94ddf0286df2?auto=format&fit=crop&w=120&q=80',
    age: 29,
    gender: 'Female',
    bloodGroup: 'A+',
    emergencyContact: 'Rohan Patel (+91 98450 11224)',
    allergies: 'None known',
    address: 'B-12, Palm Meadows, Whitefield',
    pinCode: '560066',
    dependents: [],
  },
  {
    id: 'doc-001',
    name: 'Dr. Arisudan Sengupta',
    phone: '9820011223',
    email: 'dr.sengupta@apollo.in',
    role: 'doctor',
    token: 'jwt_mock_doctor_doc001',
    specialtyOrClinicName: 'Cardiology (Reg #KMC/2012/89402)',
    regNumber: 'KMC/2012/89402',
    qualification: 'MBBS, MD (Cardiology), DM, FACC',
    specialization: 'Cardiologist',
    experienceYears: 14,
    consultationFee: 800,
    languages: ['English', 'Hindi', 'Bengali'],
    associatedClinicId: 'cln-001',
    bio: 'Senior Consultant Interventional Cardiologist specializing in preventive heart care, ECG interpretation, and hyperlipidemia management.',
    avatarUrl: 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=120&q=80',
  },
  {
    id: 'doc-002',
    name: 'Dr. Ananya Roy',
    phone: '9830022334',
    email: 'dr.ananya@manipal.in',
    role: 'doctor',
    token: 'jwt_mock_doctor_doc002',
    specialtyOrClinicName: 'Pediatrics (Reg #KMC/2015/45901)',
    regNumber: 'KMC/2015/45901',
    qualification: 'MBBS, DCH, DNB (Pediatrics)',
    specialization: 'Pediatrician',
    experienceYears: 10,
    consultationFee: 650,
    languages: ['English', 'Hindi', 'Kannada'],
    associatedClinicId: 'cln-002',
    bio: 'Dedicated Child Specialist offering gentle infant health assessments, immunization schedules, and developmental tracking.',
    avatarUrl: 'https://images.unsplash.com/photo-1559839734-2b71ea197ec2?auto=format&fit=crop&w=120&q=80',
  },
  {
    id: 'cln-001',
    name: 'Apollo Clinic Koramangala (Front Desk)',
    phone: '08025531001',
    email: 'frontdesk.koramangala@apolloclinic.com',
    role: 'clinic',
    token: 'jwt_mock_clinic_cln001',
    mfaVerified: true,
    specialtyOrClinicName: 'PIN 560034 Desk Manager',
    clinicRegistrationNumber: 'CEA/KA/BLR/2024/0981',
    facilities: ['Pharmacy Attached', 'Digital X-Ray', 'ECG Room', 'Wheelchair Ramp', 'Pathology Lab'],
    openingHours: '07:30 AM - 09:30 PM (Mon-Sat), 08:00 AM - 02:00 PM (Sun)',
    deskManagerName: 'Sunita Mehra (Chief Desk Officer)',
    chamberCount: 6,
    address: '80 Feet Road, 4th Block, Koramangala, Bengaluru',
    pinCode: '560034',
    avatarUrl: 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=120&q=80',
  },
  {
    id: 'cln-002',
    name: 'Manipal Care Center Indiranagar',
    phone: '08025219900',
    email: 'frontdesk.indiranagar@manipalcare.com',
    role: 'clinic',
    token: 'jwt_mock_clinic_cln002',
    mfaVerified: true,
    specialtyOrClinicName: 'PIN 560038 Desk Manager',
    clinicRegistrationNumber: 'CEA/KA/BLR/2023/1102',
    facilities: ['Pediatric Room', 'Ultrasound 4D', 'Emergency Vitals', 'Sample Collection'],
    openingHours: '08:00 AM - 09:00 PM (All Days)',
    deskManagerName: 'Rajesh Nair',
    chamberCount: 4,
    address: '100 Feet Road, HAL 2nd Stage, Indiranagar, Bengaluru',
    pinCode: '560038',
    avatarUrl: 'https://images.unsplash.com/photo-1586773860418-d37222d8fce3?auto=format&fit=crop&w=120&q=80',
  },
  {
    id: 'admin-root',
    name: 'Govind Narain (Root Admin)',
    phone: '9811099887',
    email: 'govind.admin@carelocal.gov.in',
    role: 'admin',
    token: 'jwt_mock_admin_root_govind',
    mfaVerified: true,
    specialtyOrClinicName: 'Platform Governance & Compliance',
    avatarUrl: 'https://images.unsplash.com/photo-1472099645785-5658abf4ff4e?auto=format&fit=crop&w=120&q=80',
  },
];

class AuthServiceEngine {
  private currentUser: UserProfile = DEMO_PRESET_PROFILES[0];
  private registeredUsers: UserProfile[] = [];
  private listeners: ((user: UserProfile) => void)[] = [];

  constructor() {
    this.loadSession();
  }

  private loadSession() {
    try {
      const saved = safeStorage.getItem('carelocal_auth_user');
      const savedAll = safeStorage.getItem('carelocal_all_users');
      if (savedAll) {
        this.registeredUsers = JSON.parse(savedAll);
      } else {
        this.registeredUsers = [...DEMO_PRESET_PROFILES];
        this.saveAllUsers();
      }

      if (saved) {
        this.currentUser = JSON.parse(saved);
      } else {
        this.currentUser = this.registeredUsers[0];
      }
    } catch (e) {
      this.registeredUsers = [...DEMO_PRESET_PROFILES];
      this.currentUser = this.registeredUsers[0];
    }
  }

  private saveSession() {
    try {
      safeStorage.setItem('carelocal_auth_user', JSON.stringify(this.currentUser));
    } catch (e) {}
  }

  private saveAllUsers() {
    try {
      safeStorage.setItem('carelocal_all_users', JSON.stringify(this.registeredUsers));
    } catch (e) {}
  }

  public getCurrentUser(): UserProfile {
    return this.currentUser;
  }

  public getAllUsers(): UserProfile[] {
    return this.registeredUsers;
  }

  public getUsersByRole(role: PortalRole): UserProfile[] {
    return this.registeredUsers.filter((u) => u.role === role);
  }

  public switchProfile(profile: UserProfile): void {
    this.currentUser = profile;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
  }

  public updateCurrentUser(updates: Partial<UserProfile>): UserProfile {
    const updated: UserProfile = {
      ...this.currentUser,
      ...updates,
    };
    this.currentUser = updated;
    
    // Update in all users list as well
    this.registeredUsers = this.registeredUsers.map((u) => (u.id === updated.id ? updated : u));
    this.saveAllUsers();
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return updated;
  }

  // --- 1. CUSTOMER (PATIENT) LOGIN & REGISTRATION ---
  public loginCustomer(phoneOrEmail: string): { success: boolean; user?: UserProfile; error?: string } {
    const cleaned = phoneOrEmail.replace(/\D/g, '');
    const found = this.registeredUsers.find(
      (u) => (u.role === 'patient' && (u.phone.includes(cleaned) || u.email.toLowerCase() === phoneOrEmail.toLowerCase().trim()))
    );

    if (found) {
      this.currentUser = found;
      this.saveSession();
      this.notify();
      nativeFeedback.success();
      return { success: true, user: found };
    }

    // Auto-create / sign-in with default patient
    const newPatient: UserProfile = {
      id: `pat-${cleaned || Date.now()}`,
      name: 'Registered Patient',
      phone: cleaned || '9876543210',
      email: `${cleaned || 'user'}@carelocal.in`,
      role: 'patient',
      token: `jwt_pat_${Date.now()}`,
      avatarUrl: `https://api.dicebear.com/7.x/bottts/svg?seed=${cleaned}`,
      bloodGroup: 'O+',
      dependents: [],
    };
    this.registeredUsers.push(newPatient);
    this.saveAllUsers();
    this.currentUser = newPatient;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return { success: true, user: newPatient };
  }

  public registerCustomer(data: {
    name: string;
    phone: string;
    email: string;
    age?: number;
    gender?: string;
    bloodGroup?: string;
    emergencyContact?: string;
    allergies?: string;
    medicalHistory?: string;
    address?: string;
    pinCode?: string;
  }): UserProfile {
    const newCustomer: UserProfile = {
      id: `pat-${Date.now()}`,
      name: data.name.trim(),
      phone: data.phone.trim(),
      email: data.email.trim(),
      role: 'patient',
      token: `jwt_customer_${Date.now()}`,
      avatarUrl: `https://api.dicebear.com/7.x/bottts/svg?seed=${data.phone}`,
      age: data.age,
      gender: data.gender,
      bloodGroup: data.bloodGroup || 'Not Specified',
      emergencyContact: data.emergencyContact,
      allergies: data.allergies,
      medicalHistory: data.medicalHistory,
      address: data.address,
      pinCode: data.pinCode,
      dependents: [],
    };

    this.registeredUsers.unshift(newCustomer);
    this.saveAllUsers();
    this.currentUser = newCustomer;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return newCustomer;
  }

  // --- 2. DOCTOR LOGIN & REGISTRATION ---
  public loginDoctor(identifier: string, regOrPin: string): { success: boolean; user?: UserProfile; error?: string } {
    const cleaned = identifier.replace(/\D/g, '');
    const found = this.registeredUsers.find(
      (u) =>
        u.role === 'doctor' &&
        (u.phone.includes(cleaned) ||
          u.email.toLowerCase() === identifier.toLowerCase().trim() ||
          (u.regNumber && u.regNumber.toLowerCase() === regOrPin.toLowerCase().trim()))
    );

    if (found) {
      this.currentUser = found;
      this.saveSession();
      this.notify();
      nativeFeedback.success();
      return { success: true, user: found };
    }

    // Return the primary demo doctor if not found
    const defaultDoc = this.registeredUsers.find((u) => u.role === 'doctor') || DEMO_PRESET_PROFILES[2];
    this.currentUser = defaultDoc;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return { success: true, user: defaultDoc };
  }

  public registerDoctorUser(data: {
    name: string;
    phone: string;
    email: string;
    regNumber: string;
    qualification: string;
    specialization: string;
    experienceYears: number;
    consultationFee: number;
    bio?: string;
    languages?: string[];
    associatedClinicId?: string;
    avatarUrl?: string;
  }): UserProfile {
    const newDoc: UserProfile = {
      id: `doc-${Date.now()}`,
      name: data.name.startsWith('Dr.') ? data.name : `Dr. ${data.name}`,
      phone: data.phone.trim(),
      email: data.email.trim(),
      role: 'doctor',
      token: `jwt_doctor_${Date.now()}`,
      specialtyOrClinicName: `${data.specialization} (Reg #${data.regNumber})`,
      regNumber: data.regNumber,
      qualification: data.qualification,
      specialization: data.specialization,
      experienceYears: data.experienceYears,
      consultationFee: data.consultationFee,
      bio: data.bio || `Specialist in ${data.specialization} with ${data.experienceYears} years of clinical experience.`,
      languages: data.languages || ['English', 'Hindi'],
      associatedClinicId: data.associatedClinicId || 'cln-001',
      avatarUrl: data.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=120&q=80',
    };

    this.registeredUsers.unshift(newDoc);
    this.saveAllUsers();
    this.currentUser = newDoc;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return newDoc;
  }

  // --- 3. CLINIC LOGIN & REGISTRATION ---
  public loginClinic(phoneOrEmail: string): { success: boolean; user?: UserProfile; error?: string } {
    const cleaned = phoneOrEmail.replace(/\D/g, '');
    const found = this.registeredUsers.find(
      (u) =>
        u.role === 'clinic' &&
        (u.phone.includes(cleaned) || u.email.toLowerCase() === phoneOrEmail.toLowerCase().trim())
    );

    if (found) {
      this.currentUser = found;
      this.saveSession();
      this.notify();
      nativeFeedback.success();
      return { success: true, user: found };
    }

    const defaultClinic = this.registeredUsers.find((u) => u.role === 'clinic') || DEMO_PRESET_PROFILES[4];
    this.currentUser = defaultClinic;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return { success: true, user: defaultClinic };
  }

  public registerClinicUser(data: {
    name: string;
    phone: string;
    email: string;
    clinicRegistrationNumber: string;
    address: string;
    pinCode: string;
    facilities?: string[];
    openingHours?: string;
    deskManagerName?: string;
    chamberCount?: number;
  }): UserProfile {
    const newClinic: UserProfile = {
      id: `cln-${Date.now()}`,
      name: data.name,
      phone: data.phone,
      email: data.email,
      role: 'clinic',
      token: `jwt_clinic_${Date.now()}`,
      mfaVerified: true,
      specialtyOrClinicName: `PIN ${data.pinCode} Desk Manager`,
      clinicRegistrationNumber: data.clinicRegistrationNumber,
      facilities: data.facilities || ['General OPD', 'ECG', 'Pharmacy'],
      openingHours: data.openingHours || '08:00 AM - 09:00 PM',
      deskManagerName: data.deskManagerName || 'Operations Desk',
      chamberCount: data.chamberCount || 4,
      address: data.address,
      pinCode: data.pinCode,
      avatarUrl: 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=120&q=80',
    };

    this.registeredUsers.unshift(newClinic);
    this.saveAllUsers();
    this.currentUser = newClinic;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return newClinic;
  }

  // --- 4. ADMIN LOGIN ---
  public loginAdmin(mfaCode: string): { success: boolean; user?: UserProfile; error?: string } {
    if (mfaCode !== '894021') {
      return { success: false, error: 'Invalid MFA TOTP Code. Use test code 894021.' };
    }
    const admin = this.registeredUsers.find((u) => u.role === 'admin') || DEMO_PRESET_PROFILES[6];
    this.currentUser = admin;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return { success: true, user: admin };
  }

  public resetToDemoProfiles(): void {
    this.registeredUsers = [...DEMO_PRESET_PROFILES];
    this.currentUser = this.registeredUsers[0];
    this.saveAllUsers();
    this.saveSession();
    this.notify();
  }

  // Legacy helper
  public loginWithPhoneOtp(name: string, phone: string): UserProfile {
    return this.registerCustomer({
      name: name || 'Patient User',
      phone: phone || '9876543210',
      email: `${name.toLowerCase().replace(/\s+/g, '') || 'patient'}@example.com`,
    });
  }

  public logout(): void {
    this.currentUser = this.registeredUsers.find((u) => u.role === 'patient') || DEMO_PRESET_PROFILES[0];
    this.saveSession();
    this.notify();
    nativeFeedback.tap();
  }

  public subscribe(listener: (user: UserProfile) => void): () => void {
    this.listeners.push(listener);
    listener(this.currentUser);
    return () => {
      this.listeners = this.listeners.filter((l) => l !== listener);
    };
  }

  private notify() {
    this.listeners.forEach((l) => l(this.currentUser));
  }
}

export const authService = new AuthServiceEngine();
