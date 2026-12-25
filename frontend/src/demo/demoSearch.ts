import type { SearchData } from '../features/search/data';
import { dbService } from '../services/db';
import { ApiError } from '../shared/api/errors';

export const demoSearch: SearchData = {
  async getDirectory() {
    const [clinics, doctors, categories] = await Promise.all([
      dbService.getApprovedClinics(),
      dbService.getDoctors(),
      dbService.getCategories(),
    ]);
    return { clinics, doctors, categories };
  },
  async getClinic(clinicId) {
    const clinic = (await dbService.getApprovedClinics()).find((c) => c.id === clinicId);
    if (!clinic) throw new ApiError('NOT_FOUND');
    return { clinic, doctors: await dbService.getDoctorsByClinic(clinicId) };
  },
  getSlots: ({ doctorId, clinicId, date }) => dbService.getSlotsByDoctor(doctorId, clinicId, date),
  getReviews: (doctorId) => dbService.getReviewsByDoctor(doctorId, false),
};
