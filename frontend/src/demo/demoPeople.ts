import type { UserProfile } from '../services/authService';
import { SEED_CLINICS, SEED_DOCTORS } from './seedData';

const digits = (phone: string) => phone.replace(/\D/g, '').slice(-10);

const demoDoctor = (index: number): UserProfile => {
  const doctor = SEED_DOCTORS[index];
  return {
    id: doctor.id,
    name: doctor.name,
    phone: digits(doctor.contactNumber),
    email: `doctor${index + 1}@example.com`,
    role: 'doctor',
    regNumber: doctor.registrationNumber,
    qualification: doctor.qualification,
    specialization: doctor.specialization,
    experienceYears: doctor.experienceYears,
    consultationFee: doctor.consultationFee,
    bio: doctor.bio,
    languages: doctor.languages,
    associatedClinicId: doctor.associatedClinicIds[0],
  };
};

const demoClinic = (index: number): UserProfile => {
  const clinic = SEED_CLINICS[index];
  return {
    id: clinic.id,
    name: clinic.name,
    phone: digits(clinic.phone),
    email: clinic.email,
    role: 'clinic',
    clinicRegistrationNumber: clinic.registrationNumber,
    facilities: clinic.facilities,
    openingHours: clinic.openingHours,
    address: clinic.address,
    pinCode: clinic.pinCode,
  };
};

/**
 * Invented people for the "View as" list of the demo build. A function, so that the standard
 * build, which never calls it, leaves the people out.
 */
export const createDemoPeople = (): UserProfile[] => [
  { id: 'pat-001', name: 'Demo Patient One', phone: '0000000001', email: 'patient1@example.com', role: 'patient' },
  { id: 'pat-002', name: 'Demo Patient Two', phone: '0000000002', email: 'patient2@example.com', role: 'patient' },
  demoDoctor(0),
  demoDoctor(1),
  demoClinic(0),
  demoClinic(1),
  { id: 'admin-001', name: 'Demo Admin', phone: '0000000301', email: 'admin@example.com', role: 'admin' },
];
