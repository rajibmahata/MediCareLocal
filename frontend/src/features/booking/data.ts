import { demoBooking } from '../../demo/demoBooking';
import { notConnected } from '../../shared/query/notConnected';
import type { Booking, Slot } from '../../types';

export interface Hold {
  holdToken: string;
  /** Milliseconds since 1970 */
  expiresAt: number;
}

export interface NewBooking {
  slotId: string;
  holdToken: string;
  patientName: string;
  patientPhone: string;
  patientEmail: string;
}

/** A booking with its slot. The reason of the doctor for a change is on the slot. */
export interface MyBooking {
  booking: Booking;
  slot: Slot | null;
}

export interface NewReview {
  bookingId: string;
  rating: number;
  text: string;
}

export interface BookingData {
  hold: (slotId: string) => Promise<Hold>;
  confirm: (booking: NewBooking) => Promise<Booking>;
  /** Bookings of the signed-in patient, newest first. */
  getMine: () => Promise<MyBooking[]>;
  cancel: (bookingId: string) => Promise<void>;
  review: (review: NewReview) => Promise<void>;
}

export const bookingData: BookingData = __DEMO__ ? demoBooking : notConnected('UI-03');
