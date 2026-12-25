import { demoAdminPortal } from '../../demo/demoAdminPortal';
import { notConnected } from '../../shared/query/notConnected';
import type { AuditLog, Clinic, DataRequest, DoctorCategory } from '../../types';

export interface AdminOverview {
  clinics: Clinic[];
  categories: DoctorCategory[];
  dataRequests: DataRequest[];
  auditLogs: AuditLog[];
}

/** The signed-in admin is written in the audit log for every decision. */
export interface AdminPortalData {
  getOverview: () => Promise<AdminOverview>;
  approveClinic: (clinicId: string) => Promise<void>;
  rejectClinic: (decision: { clinicId: string; reason: string }) => Promise<void>;
}

export const adminPortalData: AdminPortalData = __DEMO__ ? demoAdminPortal : notConnected('UI-06');
