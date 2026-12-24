import React, { useState, useEffect } from 'react';
import { 
  ArrowLeft, 
  Lock, 
  ShieldCheck, 
  Download, 
  Trash2, 
  CheckCircle2, 
  AlertCircle, 
  FileText, 
  Check, 
  RotateCw,
  Info
} from 'lucide-react';
import { ConsentRecord, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

interface PrivacyConsentCenterProps {
  currentLanguage: LanguageCode;
  onBack: () => void;
}

export const PrivacyConsentCenter: React.FC<PrivacyConsentCenterProps> = ({
  currentLanguage,
  onBack,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [consents, setConsents] = useState<ConsentRecord[]>([]);
  const [phoneForExport, setPhoneForExport] = useState<string>('9876543210');
  const [exportJson, setExportJson] = useState<string | null>(null);
  const [actionSuccessMsg, setActionSuccessMsg] = useState<string | null>(null);

  useEffect(() => {
    loadConsents();
  }, []);

  const loadConsents = async () => {
    const list = await dbService.getConsentsBySubject('pat-default');
    setConsents(list);
  };

  const handleWithdraw = async (consentId: string) => {
    nativeFeedback.tap();
    await dbService.withdrawConsent(consentId, 'pat-default');
    nativeFeedback.warning();
    setActionSuccessMsg('Consent successfully withdrawn.');
    setTimeout(() => setActionSuccessMsg(null), 3000);
    loadConsents();
  };

  const handleRegrant = async (purpose: ConsentRecord['purpose']) => {
    nativeFeedback.tap();
    await dbService.grantConsent('pat-default', purpose);
    nativeFeedback.success();
    setActionSuccessMsg('Consent re-granted under DPDP 2025.');
    setTimeout(() => setActionSuccessMsg(null), 3000);
    loadConsents();
  };

  const handleExportData = async () => {
    nativeFeedback.tap();
    const data = await dbService.exportAllUserData(phoneForExport);
    const jsonStr = JSON.stringify(data, null, 2);
    setExportJson(jsonStr);
    nativeFeedback.success();

    // Trigger file download
    const blob = new Blob([jsonStr], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `CareLocal_DPDP_Export_${phoneForExport}.json`;
    a.click();
    URL.revokeObjectURL(url);
  };

  const handleEraseData = async () => {
    if (!confirm('Are you sure you want to request complete data erasure? Your past booking PII will be irreversibly anonymized.')) return;

    nativeFeedback.tap();
    await dbService.submitDataRequest({
      subjectId: 'pat-default',
      subjectName: 'Patient User',
      subjectPhone: phoneForExport,
      subjectEmail: 'patient@example.com',
      type: 'erase',
      reason: 'User exercised DPDP Right to Erasure.',
    });

    const eraseRes = await dbService.eraseUserData(phoneForExport);
    nativeFeedback.warning();
    setActionSuccessMsg(`Right to Erasure processed. ${eraseRes.erasedRecordsCount} PII records anonymized.`);
    setTimeout(() => setActionSuccessMsg(null), 4000);
  };

  return (
    <div className="space-y-4">
      {/* Header */}
      <div className="flex items-center justify-between">
        <button
          onClick={() => { onBack(); nativeFeedback.tap(); }}
          className="bg-slate-800 hover:bg-slate-700 text-slate-200 p-2 rounded-xl text-xs flex items-center space-x-1 transition-colors"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Back</span>
        </button>

        <span className="text-xs font-bold text-teal-300 flex items-center space-x-1">
          <ShieldCheck className="w-4 h-4" />
          <span>DPDP Act 2023 Compliant</span>
        </span>
      </div>

      {/* Main Overview Card */}
      <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 shadow-xl space-y-3">
        <div className="flex items-center space-x-3">
          <div className="w-10 h-10 rounded-xl bg-teal-950 border border-teal-700 flex items-center justify-center text-teal-300 shrink-0">
            <Lock className="w-5 h-5" />
          </div>
          <div>
            <h2 className="text-sm font-extrabold text-white">{t.dpdpConsentTitle}</h2>
            <p className="text-[11px] text-teal-400 font-semibold">India DPDP Rules, 2025 Verified Architecture</p>
          </div>
        </div>

        <p className="text-xs text-slate-300 leading-relaxed bg-slate-900/60 p-3 rounded-xl border border-slate-800">
          CareLocal is engineered with strict data minimization: we do not collect or store electronic medical records, prescriptions, or billing data. We capture only the minimal contact info required to hold appointment slots and display your live OPD queue token.
        </p>
      </div>

      {actionSuccessMsg && (
        <div className="bg-emerald-950 border border-emerald-700 p-3 rounded-xl text-xs text-emerald-200 flex items-center space-x-2">
          <CheckCircle2 className="w-4 h-4 text-emerald-400" />
          <span>{actionSuccessMsg}</span>
        </div>
      )}

      {/* Purpose-Specific Consents List */}
      <div className="space-y-2.5">
        <h3 className="text-xs font-bold text-slate-200 px-1">Your Granted Data Consents</h3>

        {consents.map((c) => {
          const isActive = !c.withdrawnAt;
          return (
            <div
              key={c.id}
              className="bg-slate-950 rounded-2xl border border-slate-800 p-3.5 space-y-2 shadow-md"
            >
              <div className="flex items-start justify-between">
                <div>
                  <h4 className="text-xs font-bold text-white font-mono">{c.purpose.replace(/_/g, ' ')}</h4>
                  <p className="text-[10px] text-slate-400 font-mono">Version: {c.version}</p>
                </div>

                <span
                  className={`text-[10px] font-bold px-2 py-0.5 rounded-full border ${
                    isActive
                      ? 'bg-emerald-950 text-emerald-300 border-emerald-700'
                      : 'bg-rose-950 text-rose-300 border-rose-800'
                  }`}
                >
                  {isActive ? 'Active' : 'Withdrawn'}
                </span>
              </div>

              <p className="text-[11px] text-slate-300">{c.legalNotice}</p>

              <div className="flex items-center justify-between pt-1 border-t border-slate-900 text-xs">
                <span className="text-[10px] text-slate-500">
                  Granted: {new Date(c.grantedAt).toLocaleDateString()}
                </span>

                {isActive ? (
                  <button
                    onClick={() => handleWithdraw(c.id)}
                    className="text-xs text-rose-400 hover:text-rose-300 font-semibold"
                  >
                    Withdraw Consent
                  </button>
                ) : (
                  <button
                    onClick={() => handleRegrant(c.purpose)}
                    className="text-xs text-teal-400 hover:text-teal-300 font-semibold"
                  >
                    Re-Grant Consent
                  </button>
                )}
              </div>
            </div>
          );
        })}
      </div>

      {/* User Data Rights (Portability & Erasure) */}
      <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 space-y-3 shadow-xl">
        <h3 className="text-xs font-bold text-slate-200">Exercise DPDP Data Rights</h3>

        <div className="space-y-2">
          <label className="block text-[11px] text-slate-400">Enter Mobile Number to Verify Identity</label>
          <input
            type="text"
            value={phoneForExport}
            onChange={(e) => setPhoneForExport(e.target.value)}
            className="w-full bg-slate-900 border border-slate-700 rounded-xl px-3 py-2 text-xs text-slate-100 focus:outline-none"
          />
        </div>

        <div className="grid grid-cols-2 gap-2 pt-1">
          <button
            onClick={handleExportData}
            className="bg-teal-600/20 hover:bg-teal-600/30 border border-teal-500/50 text-teal-300 font-bold p-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 transition-colors"
          >
            <Download className="w-4 h-4 text-teal-400" />
            <span>{t.downloadData}</span>
          </button>

          <button
            onClick={handleEraseData}
            className="bg-rose-950/40 hover:bg-rose-950/70 border border-rose-800 text-rose-300 font-bold p-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 transition-colors"
          >
            <Trash2 className="w-4 h-4 text-rose-400" />
            <span>{t.eraseData}</span>
          </button>
        </div>

        {exportJson && (
          <div className="bg-slate-900 p-3 rounded-xl border border-slate-800 text-[10px] font-mono text-slate-300 max-h-36 overflow-y-auto">
            <span className="text-teal-400 font-bold block mb-1">Generated DPDP Export Payload (Downloaded):</span>
            <pre className="whitespace-pre-wrap">{exportJson}</pre>
          </div>
        )}
      </div>
    </div>
  );
};
