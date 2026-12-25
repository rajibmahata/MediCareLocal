import type { ClinicPortalData } from '../features/clinic-portal/data';
import { dbService } from '../services/db';
import { ApiError } from '../shared/api/errors';
import { currentPerson } from './currentPerson';

export const demoClinicPortal: ClinicPortalData = {
  async getDesk() {
    const { id } = currentPerson();
    const [clinic, doctors, bookings] = await Promise.all([
      dbService.getClinicById(id),
      dbService.getDoctorsByClinic(id),
      dbService.getBookingsByClinic(id),
    ]);
    if (!clinic) throw new ApiError('NOT_FOUND');
    return { clinic, doctors, bookings };
  },
  async setStatus({ bookingId, status }) {
    if (!(await dbService.updateBookingStatus(bookingId, status, currentPerson().id))) throw new ApiError('NOT_FOUND');
  },
  async addWalkIn({ name, phone, doctorId }) {
    const today = new Date().toISOString().split('T')[0];
    const slots = await dbService.getSlotsByDoctor(doctorId, currentPerson().id);
    const free = slots.find((slot) => slot.status === 'open' && slot.date >= today);
    if (!free) throw new ApiError('SLOT_UNAVAILABLE');
    const { holdToken } = await dbService.holdSlot(free.id);
    const { success } = await dbService.confirmBooking({ slotId: free.id, holdToken, patientName: name, patientPhone: phone });
    if (!success) throw new ApiError('SLOT_UNAVAILABLE');
  },
  async addDoctor(doctor) {
    await dbService.registerDoctor({
      ...doctor,
      verificationStatus: 'verified',
      rating: 0,
      reviewCount: 0,
      hiddenReviewCount: 0,
      associatedClinicIds: [currentPerson().id],
    });
  },
};
