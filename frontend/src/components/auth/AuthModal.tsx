import React, { useState } from 'react';
import { 
  X, 
  ShieldCheck, 
  User, 
  Stethoscope, 
  Building2, 
  Lock, 
  ArrowRight,
  Sparkles,
  Fingerprint,
  Layers,
  ChevronRight
} from 'lucide-react';
import { authService, DEMO_PRESET_PROFILES, UserProfile } from '../../services/authService';
import { PortalRole } from '../../types';
import { nativeFeedback } from '../../services/nativeFeedback';
import { CustomerAuthView } from './CustomerAuthView';
import { DoctorAuthView } from './DoctorAuthView';
import { ClinicAuthView } from './ClinicAuthView';
import { AdminAuthView } from './AdminAuthView';

interface AuthModalProps {
  isOpen: boolean;
  onClose: () => void;
  onRoleChange: (role: PortalRole) => void;
}

export const AuthModal: React.FC<AuthModalProps> = ({
  isOpen,
  onClose,
  onRoleChange,
}) => {
  const [selectedEntity, setSelectedEntity] = useState<PortalRole | 'presets'>('patient');
  const [customerMode, setCustomerMode] = useState<'login' | 'register' | 'account'>('login');
  const [doctorMode, setDoctorMode] = useState<'login' | 'register' | 'account'>('login');
  const [clinicMode, setClinicMode] = useState<'login' | 'register' | 'account'>('login');
  const [adminMode, setAdminMode] = useState<'login' | 'account'>('login');

  const currentUser = authService.getCurrentUser();

  if (!isOpen) return null;

  const handleAuthSuccess = (user: UserProfile, targetRole?: PortalRole) => {
    const role = targetRole || user.role;
    onRoleChange(role);
    onClose();
  };

  const handleSelectPreset = (profile: UserProfile) => {
    authService.switchProfile(profile);
    onRoleChange(profile.role);
    onClose();
  };

  return (
    <div className="fixed inset-0 bg-slate-900/60 backdrop-blur-xs z-50 flex items-center justify-center p-3 sm:p-4 overflow-y-auto animate-in fade-in-50 duration-150">
      <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl w-full max-w-xl p-5 sm:p-6 text-slate-800 shadow-2xl relative my-auto space-y-4">
        {/* Modal Header */}
        <div className="flex items-center justify-between border-b border-slate-100 pb-3">
          <div className="flex items-center space-x-3">
            <div className="w-10 h-10 rounded-2xl bg-[#eff4ff] text-[#003d9b] border border-[#d3e4fe] flex items-center justify-center shadow-xs">
              <ShieldCheck className="w-5 h-5" />
            </div>
            <div>
              <h3 className="text-base font-extrabold text-[#0b1c30]">Multi-Entity Authentication &amp; Accounts</h3>
              <p className="text-xs text-slate-500">Customer &bull; Clinic &bull; Doctor &bull; Root Admin</p>
            </div>
          </div>

          <button
            onClick={onClose}
            className="p-2 rounded-xl text-slate-400 hover:text-slate-700 bg-slate-100 hover:bg-slate-200 transition-colors cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* 4 Entities + Presets Primary Navigation Tabs */}
        <div className="grid grid-cols-5 gap-1 bg-slate-100/90 p-1.5 rounded-2xl text-xs font-bold">
          <button
            onClick={() => { setSelectedEntity('patient'); nativeFeedback.tap(); }}
            className={`py-2 px-1 rounded-xl transition-all cursor-pointer text-center flex flex-col items-center justify-center space-y-0.5 ${
              selectedEntity === 'patient' 
                ? 'bg-white text-[#003d9b] shadow-xs' 
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            <User className="w-4 h-4" />
            <span className="text-[11px]">Customer</span>
          </button>

          <button
            onClick={() => { setSelectedEntity('clinic'); nativeFeedback.tap(); }}
            className={`py-2 px-1 rounded-xl transition-all cursor-pointer text-center flex flex-col items-center justify-center space-y-0.5 ${
              selectedEntity === 'clinic' 
                ? 'bg-white text-[#003d9b] shadow-xs' 
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            <Building2 className="w-4 h-4" />
            <span className="text-[11px]">Clinic</span>
          </button>

          <button
            onClick={() => { setSelectedEntity('doctor'); nativeFeedback.tap(); }}
            className={`py-2 px-1 rounded-xl transition-all cursor-pointer text-center flex flex-col items-center justify-center space-y-0.5 ${
              selectedEntity === 'doctor' 
                ? 'bg-white text-[#003d9b] shadow-xs' 
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            <Stethoscope className="w-4 h-4" />
            <span className="text-[11px]">Doctor</span>
          </button>

          <button
            onClick={() => { setSelectedEntity('admin'); nativeFeedback.tap(); }}
            className={`py-2 px-1 rounded-xl transition-all cursor-pointer text-center flex flex-col items-center justify-center space-y-0.5 ${
              selectedEntity === 'admin' 
                ? 'bg-white text-[#003d9b] shadow-xs' 
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            <Lock className="w-4 h-4" />
            <span className="text-[11px]">Admin</span>
          </button>

          <button
            onClick={() => { setSelectedEntity('presets'); nativeFeedback.tap(); }}
            className={`py-2 px-1 rounded-xl transition-all cursor-pointer text-center flex flex-col items-center justify-center space-y-0.5 ${
              selectedEntity === 'presets' 
                ? 'bg-white text-[#003d9b] shadow-xs' 
                : 'text-slate-600 hover:text-[#0b1c30]'
            }`}
          >
            <Sparkles className="w-4 h-4 text-amber-500" />
            <span className="text-[11px]">Personas</span>
          </button>
        </div>

        {/* --- ENTITY 1: CUSTOMER (PATIENT) --- */}
        {selectedEntity === 'patient' && (
          <CustomerAuthView
            mode={customerMode}
            onModeChange={setCustomerMode}
            onSuccess={(user) => handleAuthSuccess(user, 'patient')}
          />
        )}

        {/* --- ENTITY 2: CLINIC (ESTABLISHMENT) --- */}
        {selectedEntity === 'clinic' && (
          <ClinicAuthView
            mode={clinicMode}
            onModeChange={setClinicMode}
            onSuccess={(user) => handleAuthSuccess(user, 'clinic')}
          />
        )}

        {/* --- ENTITY 3: DOCTOR (PRACTITIONER) --- */}
        {selectedEntity === 'doctor' && (
          <DoctorAuthView
            mode={doctorMode}
            onModeChange={setDoctorMode}
            onSuccess={(user) => handleAuthSuccess(user, 'doctor')}
          />
        )}

        {/* --- ENTITY 4: ROOT ADMIN --- */}
        {selectedEntity === 'admin' && (
          <AdminAuthView
            mode={adminMode}
            onModeChange={setAdminMode}
            onSuccess={(user) => handleAuthSuccess(user, 'admin')}
          />
        )}

        {/* --- ENTITY 5: PRESET QUICK PERSONAS --- */}
        {selectedEntity === 'presets' && (
          <div className="space-y-2.5">
            <p className="text-xs text-slate-500">
              Select any pre-configured identity to instantly test their respective portal &amp; workspace:
            </p>

            <div className="space-y-2 max-h-80 overflow-y-auto pr-1">
              {DEMO_PRESET_PROFILES.map((p) => {
                const isSelected = currentUser.id === p.id;
                return (
                  <div
                    key={p.id}
                    onClick={() => handleSelectPreset(p)}
                    className={`p-3 rounded-2xl border cursor-pointer flex items-center justify-between transition-all ${
                      isSelected
                        ? 'bg-[#eff4ff] border-[#003d9b] shadow-xs'
                        : 'bg-white border-[#c3c6d6]/60 hover:border-[#003d9b]/40 hover:bg-slate-50/80'
                    }`}
                  >
                    <div className="flex items-center space-x-3">
                      <img
                        src={p.avatarUrl}
                        alt={p.name}
                        referrerPolicy="no-referrer"
                        className="w-10 h-10 rounded-xl object-cover border border-slate-200"
                      />
                      <div>
                        <div className="flex items-center space-x-1.5">
                          <h4 className="text-xs font-bold text-[#0b1c30]">{p.name}</h4>
                          <span className="text-[10px] uppercase px-1.5 py-0.5 rounded-md font-bold bg-[#eff4ff] text-[#003d9b] border border-[#d3e4fe]">
                            {p.role}
                          </span>
                        </div>
                        <p className="text-[11px] text-slate-500">{p.phone} &bull; {p.email}</p>
                        {p.specialtyOrClinicName && (
                          <p className="text-[10px] text-[#003d9b] font-medium mt-0.5">{p.specialtyOrClinicName}</p>
                        )}
                      </div>
                    </div>

                    <ArrowRight className={`w-4 h-4 ${isSelected ? 'text-[#003d9b]' : 'text-slate-400'}`} />
                  </div>
                );
              })}
            </div>
          </div>
        )}
      </div>
    </div>
  );
};
