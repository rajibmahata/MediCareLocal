import type { AdminPortalData } from '../features/admin-portal/data';
import { dbService } from '../services/db';
import { ApiError } from '../shared/api/errors';
import { currentPerson } from './currentPerson';

export const demoAdminPortal: AdminPortalData = {
  async getOverview() {
    const [clinics, categories, dataRequests, auditLogs] = await Promise.all([
      dbService.getClinics(),
      dbService.getCategories(),
      dbService.getDataRequests(),
      dbService.getAuditLogs(),
    ]);
    return { clinics, categories, dataRequests, auditLogs };
  },
  async approveClinic(clinicId) {
    if (!(await dbService.approveClinic(clinicId, currentPerson().id))) throw new ApiError('NOT_FOUND');
  },
  async rejectClinic({ clinicId, reason }) {
    if (!(await dbService.rejectClinic(clinicId, reason, currentPerson().id))) throw new ApiError('NOT_FOUND');
  },
};
