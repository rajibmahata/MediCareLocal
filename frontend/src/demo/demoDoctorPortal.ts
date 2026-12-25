import type { DoctorPortalData } from '../features/doctor-portal/data';
import { dbService } from '../services/db';
import { ApiError } from '../shared/api/errors';
import type { Doctor } from '../types';
import { currentPerson } from './currentPerson';

async function ownDoctor(): Promise<Doctor> {
  const doctor = await dbService.getDoctorById(currentPerson().id);
  if (!doctor) throw new ApiError('NOT_FOUND');
  return doctor;
}

export const demoDoctorPortal: DoctorPortalData = {
  async getOverview() {
    const doctor = await ownDoctor();
    const [bookings, reviews, slots] = await Promise.all([
      dbService.getBookingsByDoctor(doctor.id),
      dbService.getReviewsByDoctor(doctor.id, true),
      dbService.getSlotsByDoctor(doctor.id),
    ]);
    return { doctor, bookings, reviews, slots };
  },
  async setStatus({ bookingId, status }) {
    if (!(await dbService.updateBookingStatus(bookingId, status, currentPerson().id))) throw new ApiError('NOT_FOUND');
  },
  async toggleReview(reviewId) {
    if (!(await dbService.toggleHideReview(reviewId, currentPerson().id)).success) throw new ApiError('HIDE_LIMIT_REACHED');
  },
  async replyToReview({ reviewId, text }) {
    if (!(await dbService.addReviewComment(reviewId, text, currentPerson().name))) throw new ApiError('NOT_FOUND');
  },
  async moveSlot({ slotId, date, startTime, endTime, reason }) {
    const { success, affectedBookingsCount } = await dbService.rescheduleDoctorSlot(slotId, date, startTime, endTime, reason);
    if (!success) throw new ApiError('NOT_FOUND');
    return affectedBookingsCount;
  },
  async cancelSlot({ slotId, reason, alternateDate }) {
    if (!(await dbService.cancelDoctorSlot(slotId, reason, alternateDate)).success) throw new ApiError('NOT_FOUND');
  },
  async cancelDay({ date, reason, alternateDate }) {
    await dbService.bulkCancelDoctorDay(currentPerson().id, date, reason, alternateDate);
  },
  async addSlot(slot) {
    const doctor = await ownDoctor();
    await dbService.createCustomSlot({ ...slot, doctorId: doctor.id, clinicId: doctor.associatedClinicIds[0] });
  },
  async updateProfile(profile) {
    if (!(await dbService.updateDoctor(currentPerson().id, profile))) throw new ApiError('NOT_FOUND');
  },
};
