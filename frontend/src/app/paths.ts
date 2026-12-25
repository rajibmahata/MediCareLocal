import type { SessionUser } from '../shared/session/types';

/** Every address of the app. */
export const paths = {
  home: '/',
  search: '/search',
  clinic: (slug: string) => `/clinics/${encodeURIComponent(slug)}`,
  doctor: (clinicSlug: string, doctorSlug: string) => `${paths.clinic(clinicSlug)}/doctors/${encodeURIComponent(doctorSlug)}`,
  book: (clinicSlug: string, doctorSlug: string, slotId: string, date: string) =>
    `${paths.doctor(clinicSlug, doctorSlug)}/book/${encodeURIComponent(slotId)}?date=${date}`,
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
