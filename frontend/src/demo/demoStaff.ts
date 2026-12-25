import { useQuery } from '@tanstack/react-query';
import { authService, type SignInResult, type UserProfile } from '../services/authService';
import { dbService } from '../services/db';
import type { Clinic, Doctor } from '../types';

/**
 * Sign-in and registration of doctors, clinics and admins in the demo. The real ones sign in with
 * StaffSignIn. UI-04 connects the registration of clinics, and MIG-03 deletes this file.
 */
export const demoStaff = {
  current: (): UserProfile | null => authService.getCurrentUser(),
  signInDoctor: (phoneOrEmail: string, regNumber: string, code: string): SignInResult => authService.loginDoctor(phoneOrEmail, regNumber, code),
  signInClinic: (phoneOrEmail: string, code: string): SignInResult => authService.loginClinic(phoneOrEmail, code),
  signInAdmin: (email: string, code: string): SignInResult => authService.loginAdmin(email, code),
  updateAccount: (changes: Partial<Omit<UserProfile, 'id' | 'role'>>) => authService.updateCurrentUser(changes),

  async registerDoctor(details: Parameters<typeof dbService.createDoctor>[0], email: string): Promise<Doctor> {
    const doctor = await dbService.createDoctor(details);
    authService.registerDoctorUser({
      id: doctor.id,
      name: details.name,
      phone: details.contactNumber,
      email,
      regNumber: details.regNumber,
      qualification: details.qualification,
      specialization: details.specialization,
      experienceYears: details.experienceYears,
      consultationFee: details.consultationFee,
      bio: details.bio,
      languages: details.languages,
      associatedClinicId: details.clinicId,
    });
    return doctor;
  },

  async registerClinic(
    details: Omit<Clinic, 'id' | 'createdAt' | 'status'>,
    desk: { deskManagerName: string; chamberCount?: number },
  ): Promise<void> {
    const clinic = await dbService.registerClinic(details);
    authService.registerClinicUser({
      id: clinic.id,
      name: details.name,
      phone: details.phone,
      email: details.email,
      clinicRegistrationNumber: details.registrationNumber,
      address: details.address,
      pinCode: details.pinCode,
      facilities: details.facilities,
      openingHours: details.openingHours,
      ...desk,
    });
  },
};

/** The clinics and specialties that a new doctor can choose from. */
export const useDemoChoices = () =>
  useQuery({
    queryKey: ['demo', 'choices'],
    queryFn: async () => ({ clinics: await dbService.getClinics(), categories: await dbService.getCategories() }),
  });
