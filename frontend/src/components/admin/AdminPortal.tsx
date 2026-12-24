import React, { useState, useEffect } from 'react';
import { 
  ShieldCheck, 
  Building2, 
  CheckCircle2, 
  XCircle, 
  FileText, 
  Clock, 
  Users, 
  Database, 
  Lock, 
  Search, 
  AlertCircle,
  Download,
  Trash2,
  Filter,
  Check,
  Award,
  Layers,
  FileCheck,
  FileCode2,
  Activity
} from 'lucide-react';
import { Clinic, DoctorCategory, DataRequest, AuditLog, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { ApiSwaggerConsole } from './ApiSwaggerConsole';
import { ApplicationLogsConsole } from './ApplicationLogsConsole';

interface AdminPortalProps {
  currentLanguage: LanguageCode;
}

export const AdminPortal: React.FC<AdminPortalProps> = ({ currentLanguage }) => {
  const t = TRANSLATIONS[currentLanguage];
  const [activeTab, setActiveTab] = useState<'approvals' | 'categories' | 'dpdp_requests' | 'audit_logs' | 'app_logs' | 'api_swagger'>('approvals');
  const [clinics, setClinics] = useState<Clinic[]>([]);
  const [categories, setCategories] = useState<DoctorCategory[]>([]);
  const [dataRequests, setDataRequests] = useState<DataRequest[]>([]);
  const [auditLogs, setAuditLogs] = useState<AuditLog[]>([]);

  // Action status message
  const [actionSuccessMsg, setActionSuccessMsg] = useState<string | null>(null);

  useEffect(() => {
    loadAdminData();
  }, [activeTab]);

  const loadAdminData = async () => {
    const [cList, catList, dtrList, logList] = await Promise.all([
      dbService.getClinics(),
      dbService.getCategories(),
      dbService.getDataRequests(),
      dbService.getAuditLogs(),
    ]);
    setClinics(cList);
    setCategories(catList);
    setDataRequests(dtrList);
    setAuditLogs(logList);
  };

  const handleApproveClinic = async (clinicId: string) => {
    nativeFeedback.tap();
    await dbService.approveClinic(clinicId, 'RootAdmin_Govind');
    nativeFeedback.success();
    setActionSuccessMsg('Clinic successfully approved and listed in public search!');
    setTimeout(() => setActionSuccessMsg(null), 3000);
    loadAdminData();
  };

  const handleRejectClinic = async (clinicId: string) => {
    const reason = prompt('Please enter rejection reason:', 'Incomplete municipal establishment license');
    if (!reason) return;
    nativeFeedback.tap();
    await dbService.rejectClinic(clinicId, reason, 'RootAdmin_Govind');
    nativeFeedback.warning();
    loadAdminData();
  };

  const pendingClinics = clinics.filter((c) => c.status === 'pending');
  const approvedClinics = clinics.filter((c) => c.status === 'approved');

  return (
    <div className="space-y-4 max-w-4xl mx-auto pb-12 animate-in fade-in-50 duration-200">
      {/* Admin Header Banner */}
      <div className="bg-white rounded-3xl border border-[#c3c6d6]/60 p-5 sm:p-6 shadow-xs space-y-4">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="flex items-center space-x-3.5">
            <div className="w-12 h-12 rounded-2xl bg-[#eff4ff] border border-[#d3e4fe] flex items-center justify-center text-[#003d9b] shadow-xs">
              <ShieldCheck className="w-6 h-6" />
            </div>
            <div>
              <h2 className="text-base sm:text-lg font-extrabold text-[#0b1c30]">Root Admin Governance Console</h2>
              <p className="text-xs text-slate-500">Platform verification, doctor registries &amp; statutory compliance</p>
            </div>
          </div>

          <span className="bg-emerald-50 text-emerald-700 text-xs font-bold px-3 py-1.5 rounded-xl border border-emerald-200 flex items-center space-x-1.5 w-fit">
            <Lock className="w-3.5 h-3.5" />
            <span>MFA Authenticated</span>
          </span>
        </div>

        {/* Tab Controls */}
        <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-1.5 bg-slate-100/90 p-1.5 rounded-2xl text-xs font-bold">
          <button
            id="tab-btn-approvals"
            onClick={() => { setActiveTab('approvals'); nativeFeedback.tap(); }}
            className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
              activeTab === 'approvals'
                ? 'bg-white text-[#003d9b] shadow-xs'
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            Approvals ({pendingClinics.length})
          </button>

          <button
            id="tab-btn-categories"
            onClick={() => { setActiveTab('categories'); nativeFeedback.tap(); }}
            className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
              activeTab === 'categories'
                ? 'bg-white text-[#003d9b] shadow-xs'
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            Specialties ({categories.length})
          </button>

          <button
            id="tab-btn-dpdp"
            onClick={() => { setActiveTab('dpdp_requests'); nativeFeedback.tap(); }}
            className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
              activeTab === 'dpdp_requests'
                ? 'bg-white text-[#003d9b] shadow-xs'
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            DPDP Rights ({dataRequests.length})
          </button>

          <button
            id="tab-btn-audit-logs"
            onClick={() => { setActiveTab('audit_logs'); nativeFeedback.tap(); }}
            className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center ${
              activeTab === 'audit_logs'
                ? 'bg-white text-[#003d9b] shadow-xs'
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            Audit ({auditLogs.length})
          </button>

          <button
            id="tab-btn-app-logs"
            onClick={() => { setActiveTab('app_logs'); nativeFeedback.tap(); }}
            className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center flex items-center justify-center gap-1 ${
              activeTab === 'app_logs'
                ? 'bg-white text-[#003d9b] shadow-xs'
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            <Activity className="w-3.5 h-3.5 text-sky-600 shrink-0" />
            <span>App Logs</span>
          </button>

          <button
            id="tab-btn-api-swagger"
            onClick={() => { setActiveTab('api_swagger'); nativeFeedback.tap(); }}
            className={`py-2 px-2 rounded-xl transition-all cursor-pointer text-center flex items-center justify-center gap-1 ${
              activeTab === 'api_swagger'
                ? 'bg-white text-[#003d9b] shadow-xs'
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            <FileCode2 className="w-3.5 h-3.5 text-indigo-600 shrink-0" />
            <span>API Docs</span>
          </button>
        </div>
      </div>

      {actionSuccessMsg && (
        <div className="bg-emerald-50 border border-emerald-200 p-4 rounded-2xl text-xs text-emerald-800 flex items-center space-x-2.5 animate-in fade-in-50">
          <CheckCircle2 className="w-5 h-5 text-emerald-600 shrink-0" />
          <span className="font-semibold">{actionSuccessMsg}</span>
        </div>
      )}

      {/* TAB 1: Clinic Approvals */}
      {activeTab === 'approvals' && (
        <div className="space-y-3.5">
          <div className="flex items-center justify-between px-1">
            <span className="text-xs font-bold text-slate-800">
              Pending Clinic Verification Queue ({pendingClinics.length})
            </span>
            <span className="text-[11px] text-[#003d9b] font-semibold">Regulatory Review</span>
          </div>

          {pendingClinics.length === 0 ? (
            <div className="bg-white p-8 rounded-3xl border border-slate-200 text-center text-xs text-slate-500 shadow-xs space-y-1">
              <CheckCircle2 className="w-8 h-8 text-emerald-500 mx-auto" />
              <p className="font-bold text-slate-700">All Clinic Verification Requests Cleared</p>
              <p className="text-slate-400">No clinics currently awaiting approval.</p>
            </div>
          ) : (
            pendingClinics.map((c) => (
              <div
                key={c.id}
                className="bg-white rounded-3xl border border-[#c3c6d6]/60 p-5 sm:p-6 space-y-4 shadow-xs hover:border-[#003d9b]/40 transition-all"
              >
                <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-2.5">
                  <div>
                    <h3 className="text-base font-extrabold text-[#0b1c30]">{c.name}</h3>
                    <p className="text-xs text-slate-600 mt-0.5">{c.address}, PIN {c.pinCode}</p>
                    <p className="text-[11px] text-[#003d9b] font-mono font-bold mt-1">
                      Registration # {c.registrationNumber}
                    </p>
                  </div>

                  <span className="bg-amber-50 text-amber-800 text-[10px] font-bold px-3 py-1 rounded-full border border-amber-200 uppercase w-fit">
                    Pending Verification
                  </span>
                </div>

                <div className="bg-slate-50 p-3.5 rounded-2xl border border-slate-200 text-xs space-y-1.5">
                  <span className="font-bold text-slate-700">Submitted Verification Documents:</span>
                  <div className="flex items-center space-x-2 text-[11px] text-[#003d9b] bg-white p-2 rounded-xl border border-slate-200/80">
                    <FileText className="w-4 h-4 text-[#003d9b] shrink-0" />
                    <span className="font-semibold truncate">Municipal_Establishment_License_2026.pdf</span>
                    <span className="text-slate-400 font-mono text-[10px] shrink-0">(Verified SHA-256)</span>
                  </div>
                </div>

                <div className="flex items-center space-x-2 pt-1 border-t border-slate-100">
                  <button
                    onClick={() => handleApproveClinic(c.id)}
                    className="flex-1 bg-emerald-600 hover:bg-emerald-700 text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 shadow-sm transition-colors cursor-pointer"
                  >
                    <CheckCircle2 className="w-4 h-4" />
                    <span>Approve &amp; Publish</span>
                  </button>

                  <button
                    onClick={() => handleRejectClinic(c.id)}
                    className="bg-slate-100 hover:bg-rose-50 border border-slate-200 hover:border-rose-200 text-slate-700 hover:text-rose-700 font-bold px-4 py-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 transition-colors cursor-pointer"
                  >
                    <XCircle className="w-4 h-4" />
                    <span>Reject</span>
                  </button>
                </div>
              </div>
            ))
          )}

          {/* Approved Clinics Count */}
          <div className="bg-white p-4 rounded-2xl border border-[#c3c6d6]/60 text-xs text-slate-600 flex items-center justify-between shadow-xs">
            <span className="font-medium">Approved &amp; Public Active Clinics</span>
            <span className="font-bold text-[#003d9b] bg-[#eff4ff] px-2.5 py-1 rounded-lg border border-[#d3e4fe]">
              {approvedClinics.length} Verified
            </span>
          </div>
        </div>
      )}

      {/* TAB 2: Specialty Categories */}
      {activeTab === 'categories' && (
        <div className="space-y-3">
          <div className="flex items-center justify-between px-1">
            <span className="text-xs font-bold text-slate-800">Managed Medical Specialties ({categories.length})</span>
            <span className="text-[11px] text-[#003d9b] font-semibold">Taxonomy</span>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            {categories.map((cat) => (
              <div
                key={cat.id}
                className="bg-white border border-[#c3c6d6]/60 rounded-2xl p-4 space-y-2 shadow-xs hover:border-[#003d9b]/40 transition-all"
              >
                <div className="flex items-center justify-between">
                  <h4 className="text-xs font-extrabold text-[#0b1c30]">{cat.name}</h4>
                  <span className="text-[10px] text-[#003d9b] font-mono font-bold bg-[#eff4ff] px-2 py-0.5 rounded-md border border-[#d3e4fe]">
                    {cat.specialtyTag}
                  </span>
                </div>
                <p className="text-[11px] text-slate-600 leading-relaxed">{cat.description}</p>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* TAB 3: DPDP Rights */}
      {activeTab === 'dpdp_requests' && (
        <div className="space-y-3.5">
          <div className="bg-[#eff4ff]/60 p-4 rounded-2xl border border-[#d3e4fe] text-xs text-slate-700 space-y-1">
            <span className="font-extrabold text-[#003d9b] flex items-center space-x-1.5">
              <ShieldCheck className="w-4 h-4" />
              <span>DPDP Act 2025 Data Subject Rights Queue</span>
            </span>
            <p className="text-slate-600 text-[11px] leading-relaxed">
              All data portability, summary export, and right to erasure requests must be resolved within the statutory 7-day SLA window.
            </p>
          </div>

          {dataRequests.length === 0 ? (
            <div className="bg-white p-8 rounded-3xl border border-slate-200 text-center text-xs text-slate-500 shadow-xs space-y-1">
              <CheckCircle2 className="w-8 h-8 text-emerald-500 mx-auto" />
              <p className="font-bold text-slate-700">No Pending DPDP Requests</p>
              <p className="text-slate-400">All data subject requests are up to date.</p>
            </div>
          ) : (
            dataRequests.map((req) => (
              <div
                key={req.id}
                className="bg-white border border-[#c3c6d6]/60 rounded-2xl p-4 space-y-2 text-xs shadow-xs hover:border-[#003d9b]/40 transition-all"
              >
                <div className="flex items-center justify-between">
                  <span className="font-extrabold text-[#0b1c30] uppercase tracking-wide text-[11px]">
                    {req.type === 'export' ? 'Data Portability (Export)' : 'Right to Erasure (Delete)'}
                  </span>
                  <span className="bg-amber-50 text-amber-800 text-[10px] font-bold px-2.5 py-0.5 rounded-full border border-amber-200">
                    SLA: {req.slaDays} Days
                  </span>
                </div>
                <p className="text-slate-700"><strong>Subject:</strong> {req.subjectName} ({req.subjectPhone})</p>
                <p className="text-slate-500 text-[11px]">Requested: {new Date(req.requestedAt).toLocaleString()}</p>
              </div>
            ))
          )}
        </div>
      )}

      {/* TAB 4: Audit Logs */}
      {activeTab === 'audit_logs' && (
        <div className="space-y-3">
          <div className="flex items-center justify-between px-1">
            <span className="text-xs font-bold text-slate-800">Immutable Platform Audit Trail</span>
            <span className="text-[11px] text-[#003d9b] font-semibold">Security Logs</span>
          </div>

          <div className="space-y-2 max-h-[550px] overflow-y-auto pr-1">
            {auditLogs.map((log) => (
              <div
                key={log.id}
                className="bg-white border border-slate-200/80 rounded-2xl p-3.5 text-[11px] space-y-1.5 shadow-xs hover:bg-slate-50/80 transition-colors"
              >
                <div className="flex items-center justify-between text-slate-600">
                  <span className="text-[#003d9b] font-bold font-mono text-xs">{log.action}</span>
                  <span className="text-slate-400 font-mono text-[10px]">
                    {new Date(log.timestamp).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' })}
                  </span>
                </div>
                <p className="text-slate-800 font-medium">{log.details}</p>
                <div className="flex flex-wrap items-center gap-x-2 text-[10px] text-slate-500 font-mono pt-0.5 border-t border-slate-100">
                  <span>Actor: {log.actorId} ({log.actorType})</span>
                  <span>&bull;</span>
                  <span>Entity: {log.entityType} ({log.entityId})</span>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* TAB 5: Application Logs Telemetry Console */}
      {activeTab === 'app_logs' && (
        <ApplicationLogsConsole />
      )}

      {/* TAB 6: API Swagger Console & Schema Validation */}
      {activeTab === 'api_swagger' && (
        <ApiSwaggerConsole />
      )}
    </div>
  );
};
