import type { SessionUser } from '../shared/session/types';

/** Every address of the app. */
export const paths = {
  home: '/',
  clinic: (clinicId: string) => `/clinics/${encodeURIComponent(clinicId)}`,
  doctor: (clinicId: string, doctorId: string) => `${paths.clinic(clinicId)}/doctors/${encodeURIComponent(doctorId)}`,
  book: (clinicId: string, doctorId: string, slotId: string, date: string) =>
    `${paths.doctor(clinicId, doctorId)}/book/${encodeURIComponent(slotId)}?date=${date}`,
  bookings: '/bookings',
  account: '/account',
  privacy: '/privacy',
  clinicPortal: '/clinic',
  doctorPortal: '/doctor',
  adminPortal: '/admin',
  /** In the links of the messages that the API sends. */
  setPassword: '/set-password',
};

const homes = {
  patient: paths.home,
  clinic: paths.clinicPortal,
  doctor: paths.doctorPortal,
  admin: paths.adminPortal,
};

export const homeOf = ({ portal }: SessionUser): string => homes[portal];
