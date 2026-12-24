import type { BookingData } from '../features/booking/data';
import { dbService } from '../services/db';
import { ApiError } from '../shared/api/errors';
import { currentPerson } from './currentPerson';

export const demoBooking: BookingData = {
  async hold(slotId) {
    const { holdToken, expiresAt } = await dbService.holdSlot(slotId, 300);
    if (!holdToken || !expiresAt) throw new ApiError('SLOT_UNAVAILABLE');
    return { holdToken, expiresAt };
  },
  async confirm(details) {
    const { booking } = await dbService.confirmBooking(details);
    if (booking) return booking;
    const slot = await dbService.getSlotById(details.slotId);
    throw new ApiError(slot?.status === 'booked' ? 'SLOT_UNAVAILABLE' : 'HOLD_EXPIRED');
  },
  async getMine() {
    const bookings = await dbService.getBookingsByPatient(currentPerson().phone);
    return Promise.all(bookings.map(async (booking) => ({ booking, slot: await dbService.getSlotById(booking.slotId) })));
  },
  async cancel(bookingId) {
    if (!(await dbService.updateBookingStatus(bookingId, 'cancelled', currentPerson().id))) throw new ApiError('NOT_FOUND');
  },
  async review({ bookingId, rating, text }) {
    const booking = await dbService.getBookingById(bookingId);
    if (!booking) throw new ApiError('NOT_FOUND');
    const { doctorId, clinicId, patientName } = booking;
    await dbService.submitReview({ bookingId, doctorId, clinicId, patientName, rating, text });
  },
};
