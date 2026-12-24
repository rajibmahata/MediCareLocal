import { demoDoctorPortal } from '../../demo/demoDoctorPortal';
import { notConnected } from '../../shared/query/notConnected';
import type { Booking, BookingStatus, Doctor, Review, Slot } from '../../types';

export interface DoctorOverview {
  doctor: Doctor;
  bookings: Booking[];
  /** Hidden ones too. */
  reviews: Review[];
  slots: Slot[];
}

export type DoctorProfile = Pick<
  Doctor,
  | 'name' | 'specialization' | 'qualification' | 'experienceYears' | 'consultationFee' | 'contactNumber'
  | 'bio' | 'languages' | 'socialLinks' | 'education' | 'awards'
>;

/** The signed-in doctor. No call takes a doctor id: it comes from the login. */
export interface DoctorPortalData {
  getOverview: () => Promise<DoctorOverview>;
  setStatus: (change: { bookingId: string; status: BookingStatus }) => Promise<void>;
  /** Hides a review, or shows it again. */
  toggleReview: (reviewId: string) => Promise<void>;
  replyToReview: (reply: { reviewId: string; text: string }) => Promise<void>;
  /** Gives the number of bookings that moved. */
  moveSlot: (move: { slotId: string; date: string; startTime: string; endTime: string; reason: string }) => Promise<number>;
  cancelSlot: (change: { slotId: string; reason: string; alternateDate?: string }) => Promise<void>;
  cancelDay: (change: { date: string; reason: string; alternateDate?: string }) => Promise<void>;
  addSlot: (slot: Pick<Slot, 'date' | 'startTime' | 'endTime' | 'price'>) => Promise<void>;
  updateProfile: (profile: DoctorProfile) => Promise<void>;
}

export const doctorPortalData: DoctorPortalData = __DEMO__ ? demoDoctorPortal : notConnected('UI-05');
