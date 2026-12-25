import { demoClinicPortal } from '../../demo/demoClinicPortal';
import { notConnected } from '../../shared/query/notConnected';
import type { Booking, BookingStatus, Clinic, Doctor } from '../../types';

export interface ClinicDesk {
  clinic: Clinic;
  doctors: Doctor[];
  bookings: Booking[];
}

export type NewDoctor = Pick<
  Doctor,
  | 'name' | 'categoryId' | 'categoryName' | 'qualification' | 'specialization' | 'experienceYears' | 'registrationNumber'
  | 'contactNumber' | 'consultationFee' | 'bio' | 'languages' | 'socialLinks' | 'education' | 'awards'
>;

/** The own clinic of the signed-in staff. No call takes a clinic id: it comes from the login. */
export interface ClinicPortalData {
  getDesk: () => Promise<ClinicDesk>;
  setStatus: (change: { bookingId: string; status: BookingStatus }) => Promise<void>;
  /** Gives a person at the desk the next free time of a doctor. */
  addWalkIn: (person: { name: string; phone: string; doctorId: string }) => Promise<void>;
  addDoctor: (doctor: NewDoctor) => Promise<void>;
}

export const clinicPortalData: ClinicPortalData = __DEMO__ ? demoClinicPortal : notConnected('UI-04');
