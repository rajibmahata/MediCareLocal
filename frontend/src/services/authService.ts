/**
 * Who is signed in. The person is kept in memory only, never in browser storage, so nobody
 * stays signed in on a shared device after the page is closed.
 */

import type { PortalRole } from '../types';
import { createDemoPeople } from '../demo/demoPeople';
import { nativeFeedback } from './nativeFeedback';
import { isCodeCorrect } from './verification';

export interface UserProfile {
  id: string;
  name: string;
  phone: string;
  email: string;
  role: PortalRole;
  // Doctor
  regNumber?: string;
  qualification?: string;
  specialization?: string;
  experienceYears?: number;
  consultationFee?: number;
  bio?: string;
  languages?: string[];
  associatedClinicId?: string;
  // Clinic
  clinicRegistrationNumber?: string;
  facilities?: string[];
  openingHours?: string;
  deskManagerName?: string;
  chamberCount?: number;
  address?: string;
  pinCode?: string;
}

export type SignInResult =
  | { success: true; user: UserProfile }
  | { success: false; reason: 'wrong_details' | 'no_account' };

type NewDoctor = Omit<UserProfile, 'role' | 'clinicRegistrationNumber' | 'facilities' | 'openingHours'> & { regNumber: string };
type NewClinic = Omit<UserProfile, 'role' | 'regNumber'> & { clinicRegistrationNumber: string };

/** The last ten digits, so "+91 00000 00001" and "0000000001" are the same number. */
export const normalizePhone = (phone: string): string => phone.replace(/\D/g, '').slice(-10);

function hasPhoneOrEmail(user: UserProfile, phoneOrEmail: string): boolean {
  const text = phoneOrEmail.trim().toLowerCase();
  if (!text) return false;
  if (text.includes('@')) return user.email.toLowerCase() === text;
  const phone = normalizePhone(text);
  return phone.length === 10 && normalizePhone(user.phone) === phone;
}

const startingUsers = (): UserProfile[] => (__DEMO__ ? createDemoPeople() : []);

class AuthServiceEngine {
  private currentUser: UserProfile | null = null;
  private users: UserProfile[] = startingUsers();
  private listeners: ((user: UserProfile | null) => void)[] = [];

  public getCurrentUser(): UserProfile | null {
    return this.currentUser;
  }

  public getAllUsers(): UserProfile[] {
    return this.users;
  }

  public getUsersByRole(role: PortalRole): UserProfile[] {
    return this.users.filter((user) => user.role === role);
  }

  /** Demo build only: look at the app as one of the invented people, or as a visitor. */
  public viewAsDemoPerson(id: string | null): void {
    if (!__DEMO__) return;
    this.setCurrentUser(this.users.find((user) => user.id === id) ?? null);
  }

  public updateCurrentUser(updates: Partial<Omit<UserProfile, 'id' | 'role'>>): UserProfile | null {
    if (!this.currentUser) return null;
    const updated: UserProfile = { ...this.currentUser, ...updates };
    this.users = this.users.map((user) => (user.id === updated.id ? updated : user));
    this.setCurrentUser(updated);
    return updated;
  }

  // --- Patient ---
  public loginCustomer(phoneOrEmail: string, code: string): SignInResult {
    if (!isCodeCorrect(code)) return { success: false, reason: 'wrong_details' };
    return this.signIn('patient', phoneOrEmail);
  }

  /** Call only after the code for this phone number was checked. */
  public registerCustomer(data: { name: string; phone: string; email?: string }): UserProfile {
    return this.addUser({
      id: `pat-${normalizePhone(data.phone)}`,
      name: data.name.trim(),
      phone: normalizePhone(data.phone),
      email: data.email?.trim() ?? '',
      role: 'patient',
    });
  }

  // --- Doctor ---
  public loginDoctor(phoneOrEmail: string, regNumber: string, code: string): SignInResult {
    if (!isCodeCorrect(code)) return { success: false, reason: 'wrong_details' };
    return this.signIn('doctor', phoneOrEmail, (user) => user.regNumber?.toLowerCase() === regNumber.trim().toLowerCase());
  }

  public registerDoctorUser(data: NewDoctor): UserProfile {
    return this.addUser({ ...data, role: 'doctor' });
  }

  // --- Clinic ---
  public loginClinic(phoneOrEmail: string, code: string): SignInResult {
    if (!isCodeCorrect(code)) return { success: false, reason: 'wrong_details' };
    return this.signIn('clinic', phoneOrEmail);
  }

  public registerClinicUser(data: NewClinic): UserProfile {
    return this.addUser({ ...data, role: 'clinic' });
  }

  // --- Admin ---
  public loginAdmin(phoneOrEmail: string, code: string): SignInResult {
    if (!isCodeCorrect(code)) return { success: false, reason: 'wrong_details' };
    return this.signIn('admin', phoneOrEmail);
  }

  public logout(): void {
    this.setCurrentUser(null);
  }

  /** Back to how the app starts: nobody signed in. */
  public reset(): void {
    this.users = startingUsers();
    this.setCurrentUser(null);
  }

  public subscribe(listener: (user: UserProfile | null) => void): () => void {
    this.listeners.push(listener);
    listener(this.currentUser);
    return () => {
      this.listeners = this.listeners.filter((l) => l !== listener);
    };
  }

  private signIn(role: PortalRole, phoneOrEmail: string, matches: (user: UserProfile) => boolean = () => true): SignInResult {
    const user = this.users.find((u) => u.role === role && hasPhoneOrEmail(u, phoneOrEmail) && matches(u));
    if (!user) return { success: false, reason: 'no_account' };
    this.setCurrentUser(user);
    nativeFeedback.success();
    return { success: true, user };
  }

  private addUser(user: UserProfile): UserProfile {
    this.users = [user, ...this.users.filter((u) => u.id !== user.id)];
    this.setCurrentUser(user);
    nativeFeedback.success();
    return user;
  }

  private setCurrentUser(user: UserProfile | null): void {
    this.currentUser = user;
    this.listeners.forEach((listener) => listener(user));
  }
}

export const authService = new AuthServiceEngine();
