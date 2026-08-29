import React, { useState } from 'react';
import { 
  ShieldCheck, 
  Lock, 
  CheckCircle2, 
  RotateCw, 
  Key, 
  Fingerprint, 
  Users, 
  FileSpreadsheet, 
  Database, 
  AlertTriangle,
  Server
} from 'lucide-react';
import { authService, UserProfile } from '../../services/authService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { BiometricAuthCard } from './BiometricAuthCard';

interface AdminAuthViewProps {
  mode: 'login' | 'account';
  onModeChange: (mode: 'login' | 'account') => void;
  onSuccess: (user: UserProfile) => void;
}

export const AdminAuthView: React.FC<AdminAuthViewProps> = ({
  mode,
  onModeChange,
  onSuccess,
}) => {
  const currentUser = authService.getCurrentUser();

  // --- LOGIN STATE ---
  const [mfaCode, setMfaCode] = useState<string>('894021');
  const [adminId, setAdminId] = useState<string>('govind.admin@carelocal.gov.in');
  const [mfaError, setMfaError] = useState<string | null>(null);
  const [isVerifying, setIsVerifying] = useState<boolean>(false);

  // --- HANDLERS ---
  const handleVerifyMfa = (e: React.FormEvent) => {
    e.preventDefault();
    setIsVerifying(true);
    nativeFeedback.tap();

    setTimeout(() => {
      setIsVerifying(false);
      const res = authService.loginAdmin(mfaCode);
      if (res.success && res.user) {
        onSuccess(res.user);
      } else {
        setMfaError(res.error || 'Invalid TOTP MFA Code. Use sample code 894021.');
        nativeFeedback.error();
      }
    }, 400);
  };

  return (
    <div className="space-y-4">
      {/* Mode Switcher */}
      <div className="flex items-center justify-between border-b border-slate-100 pb-2">
        <div className="flex items-center space-x-1.5 bg-slate-100 p-1 rounded-xl text-xs font-bold">
          <button
            type="button"
            onClick={() => { onModeChange('login'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'login' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Admin MFA Login
          </button>
          <button
            type="button"
            onClick={() => { onModeChange('account'); nativeFeedback.tap(); }}
            className={`px-3 py-1.5 rounded-lg transition-all cursor-pointer ${
              mode === 'account' ? 'bg-white text-[#003d9b] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Admin Governance &amp; Security
          </button>
        </div>
      </div>

      {/* 1. ADMIN LOGIN */}
      {mode === 'login' && (
        <form onSubmit={handleVerifyMfa} className="space-y-3.5 text-xs">
          <div className="bg-amber-50/80 p-3.5 rounded-2xl border border-amber-200 text-amber-900 space-y-1">
            <span className="font-bold flex items-center space-x-1.5">
              <Lock className="w-4 h-4 text-amber-700" />
              <span>Multi-Factor Authentication (TOTP / Hardware Enclave)</span>
            </span>
            <p className="text-amber-800 text-[11px]">
              Root Admin access requires mandatory hardware token or TOTP authenticator code.
            </p>
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1">Root Admin Account ID</label>
            <input
              type="text"
              required
              value={adminId}
              onChange={(e) => setAdminId(e.target.value)}
              className="w-full bg-white border border-[#c3c6d6] rounded-xl px-3 py-2 text-slate-800 font-medium focus:border-[#003d9b] focus:outline-none"
            />
          </div>

          <div>
            <label className="block text-slate-700 font-bold mb-1 text-center">6-Digit Authenticator TOTP Code</label>
            <input
              type="text"
              maxLength={6}
              required
              value={mfaCode}
              onChange={(e) => setMfaCode(e.target.value)}
              placeholder="894021"
              className="w-full bg-slate-50 border border-[#c3c6d6] rounded-xl px-3 py-2 text-center text-xl font-mono tracking-widest text-[#0b1c30] font-bold focus:border-[#003d9b] focus:outline-none"
            />
            <span className="text-[10px] text-slate-500 mt-1 block text-center">
              Active test token: <strong className="text-[#003d9b] font-mono">894021</strong>
            </span>
          </div>

          {mfaError && (
            <p className="text-rose-600 text-xs text-center font-semibold">{mfaError}</p>
          )}

          <button
            type="submit"
            disabled={isVerifying}
            className="w-full bg-[#003d9b] hover:bg-[#002f78] text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-2 shadow-sm cursor-pointer transition-all"
          >
            {isVerifying ? <RotateCw className="w-4 h-4 animate-spin" /> : <ShieldCheck className="w-4 h-4" />}
            <span>Verify &amp; Enter Platform Governance</span>
          </button>

          {/* Biometric Passkey Alternative for Admin */}
          <div className="pt-2 border-t border-slate-100">
            <BiometricAuthCard
              targetRole="admin"
              onSuccess={(user) => onSuccess(user)}
            />
          </div>
        </form>
      )}

      {/* 2. ADMIN ACCOUNT MANAGEMENT */}
      {mode === 'account' && (
        <div className="space-y-3.5 text-xs max-h-96 overflow-y-auto pr-1">
          <div className="bg-white border border-[#c3c6d6] rounded-2xl p-4 shadow-xs flex items-start justify-between">
            <div className="flex items-center space-x-3">
              <img
                src={currentUser.avatarUrl || 'https://images.unsplash.com/photo-1472099645785-5658abf4ff4e?auto=format&fit=crop&w=120&q=80'}
                alt={currentUser.name}
                referrerPolicy="no-referrer"
                className="w-12 h-12 rounded-2xl object-cover border border-slate-200"
              />
              <div>
                <div className="flex items-center space-x-1.5">
                  <h4 className="text-sm font-extrabold text-[#0b1c30]">{currentUser.name}</h4>
                  <span className="bg-purple-50 text-purple-700 text-[10px] font-bold px-1.5 py-0.5 rounded border border-purple-200">
                    Root Platform Admin
                  </span>
                </div>
                <p className="text-slate-500 text-[11px]">{currentUser.email}</p>
                <p className="text-emerald-700 font-mono text-[10px] mt-0.5 flex items-center space-x-1">
                  <CheckCircle2 className="w-3 h-3 text-emerald-600" />
                  <span>Hardware WebAuthn Passkey &bull; TOTP Enforced</span>
                </p>
              </div>
            </div>
          </div>

          <div className="grid grid-cols-2 gap-2">
            <div className="p-3 bg-slate-50 border border-slate-200 rounded-xl space-y-1">
              <span className="text-[10px] font-bold text-slate-500 uppercase">Session Security</span>
              <p className="font-bold text-slate-800">256-bit AES Token</p>
              <span className="text-[10px] text-emerald-600">Active TLS 1.3</span>
            </div>

            <div className="p-3 bg-slate-50 border border-slate-200 rounded-xl space-y-1">
              <span className="text-[10px] font-bold text-slate-500 uppercase">DPDP 2025 SLA</span>
              <p className="font-bold text-slate-800">72-hr Compliance</p>
              <span className="text-[10px] text-[#003d9b]">Zero Violations</span>
            </div>
          </div>

          {/* Biometric Enclave */}
          <BiometricAuthCard
            targetRole="admin"
            onSuccess={(user) => onSuccess(user)}
          />
        </div>
      )}
    </div>
  );
};
