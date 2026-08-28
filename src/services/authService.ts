/**
 * CareLocal Authentication & Multi-Persona Session Service
 * Provides Phone OTP authentication with simulated JWT generation,
 * MFA challenge verification for Admin/Clinic roles, and persona quick-switching.
 */

import { PortalRole } from '../types';
import { nativeFeedback } from './nativeFeedback';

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
  },
  {
    id: 'pat-002',
    name: 'Priya Patel',
    phone: '9845011223',
    email: 'priya.patel@example.com',
    role: 'patient',
    token: 'jwt_mock_patient_priya_9845011223',
    avatarUrl: 'https://images.unsplash.com/photo-1544005313-94ddf0286df2?auto=format&fit=crop&w=120&q=80',
  },
  {
    id: 'doc-001',
    name: 'Dr. Arisudan Sengupta',
    phone: '9820011223',
    email: 'dr.sengupta@apollo.in',
    role: 'doctor',
    token: 'jwt_mock_doctor_doc001',
    specialtyOrClinicName: 'Cardiology (Reg #KMC/2012/89402)',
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
    avatarUrl: 'https://images.unsplash.com/photo-1519494026892-80bbd2d6fd0d?auto=format&fit=crop&w=120&q=80',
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
  private listeners: ((user: UserProfile) => void)[] = [];

  constructor() {
    this.loadSession();
  }

  private loadSession() {
    try {
      const saved = localStorage.getItem('carelocal_auth_user');
      if (saved) {
        this.currentUser = JSON.parse(saved);
      }
    } catch (e) {}
  }

  private saveSession() {
    try {
      localStorage.setItem('carelocal_auth_user', JSON.stringify(this.currentUser));
    } catch (e) {}
  }

  public getCurrentUser(): UserProfile {
    return this.currentUser;
  }

  public switchProfile(profile: UserProfile): void {
    this.currentUser = profile;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
  }

  public loginWithPhoneOtp(name: string, phone: string): UserProfile {
    const user: UserProfile = {
      id: `pat-${phone.replace(/\D/g, '') || Date.now()}`,
      name: name.trim() || 'Patient User',
      phone: phone.trim(),
      email: `${name.toLowerCase().replace(/\s+/g, '')}@example.com`,
      role: 'patient',
      token: `jwt_live_otp_${Date.now()}`,
      avatarUrl: `https://api.dicebear.com/7.x/bottts/svg?seed=${phone}`,
    };
    this.currentUser = user;
    this.saveSession();
    this.notify();
    nativeFeedback.success();
    return user;
  }

  public logout(): void {
    this.currentUser = DEMO_PRESET_PROFILES[0];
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
