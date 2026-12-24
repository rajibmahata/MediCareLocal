import React, { useEffect, useRef, useState } from 'react';
import { Building2, Lock, LogOut, Stethoscope, User, X } from 'lucide-react';
import type { PortalRole } from '../../types';
import { authService, type UserProfile } from '../../services/authService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { Avatar } from '../../shared/components/Avatar';
import { AdminAuthView } from './AdminAuthView';
import { ClinicAuthView } from './ClinicAuthView';
import { CustomerAuthView } from './CustomerAuthView';
import { DoctorAuthView } from './DoctorAuthView';
import { useI18n } from '../../shared/i18n/useI18n';

interface AuthModalProps {
  user: UserProfile | null;
  onClose: () => void;
}

const focusRing = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';

export const AuthModal: React.FC<AuthModalProps> = ({ user, onClose }) => {
  const { t } = useI18n();
  const [role, setRole] = useState<PortalRole>('patient');
  const [doctorMode, setDoctorMode] = useState<'login' | 'register' | 'account'>('login');
  const [clinicMode, setClinicMode] = useState<'login' | 'register' | 'account'>('login');
  const dialogRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const opener = document.activeElement;
    dialogRef.current?.focus();
    return () => {
      if (opener instanceof HTMLElement) opener.focus();
    };
  }, []);

  const roles: { id: PortalRole; label: string; Icon: typeof User }[] = [
    { id: 'patient', label: t('auth.signIn.patient'), Icon: User },
    { id: 'doctor', label: t('auth.signIn.doctor'), Icon: Stethoscope },
    { id: 'clinic', label: t('auth.signIn.clinic'), Icon: Building2 },
    { id: 'admin', label: t('auth.signIn.admin'), Icon: Lock },
  ];

  const signInForms = (
    <>
      <div className="grid grid-cols-2 gap-2">
        {roles.map(({ id, label, Icon }) => (
          <button
            key={id}
            type="button"
            aria-pressed={role === id}
            onClick={() => {
              setRole(id);
              nativeFeedback.tap();
            }}
            className={`flex min-h-12 items-center gap-2 rounded-xl border-2 px-3 text-left text-sm font-bold ${focusRing} ${
              role === id ? 'border-[#003d9b] bg-[#eff4ff] text-[#003d9b]' : 'border-slate-300 text-slate-700'
            }`}
          >
            <Icon className="h-5 w-5 shrink-0" aria-hidden="true" />
            {label}
          </button>
        ))}
      </div>
      {role === 'patient' && <CustomerAuthView onSuccess={onClose} />}
      {role === 'doctor' && <DoctorAuthView mode={doctorMode} onModeChange={setDoctorMode} onSuccess={onClose} />}
      {role === 'clinic' && <ClinicAuthView mode={clinicMode} onModeChange={setClinicMode} onSuccess={onClose} />}
      {role === 'admin' && <AdminAuthView onSuccess={onClose} />}
    </>
  );

  return (
    <div className="fixed inset-0 z-50 flex items-start justify-center overflow-y-auto bg-slate-900/60 p-3 sm:p-4">
      <div
        ref={dialogRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby="auth-title"
        tabIndex={-1}
        onKeyDown={(e) => {
          if (e.key === 'Escape') onClose();
        }}
        className="my-auto w-full max-w-xl space-y-4 rounded-3xl bg-white p-5 text-slate-800 shadow-2xl outline-none sm:p-6"
      >
        <div className="flex items-center justify-between gap-2">
          <h2 id="auth-title" className="text-lg font-extrabold text-[#0b1c30]">{user ? t('app.menu.myAccount') : t('auth.signIn.title')}</h2>
          <button
            type="button"
            onClick={onClose}
            aria-label={t('common.action.close')}
            className={`flex h-12 w-12 items-center justify-center rounded-xl bg-slate-100 text-slate-700 hover:bg-slate-200 ${focusRing}`}
          >
            <X className="h-5 w-5" aria-hidden="true" />
          </button>
        </div>

        {user ? (
          <>
            <div className="flex items-center gap-3">
              <Avatar name={user.name} />
              <div className="min-w-0">
                <p className="font-extrabold text-[#0b1c30]">{user.name}</p>
                <p className="break-words text-sm text-slate-600">{user.email}</p>
              </div>
            </div>
            {user.role === 'doctor' && <DoctorAuthView mode="account" onModeChange={setDoctorMode} onSuccess={onClose} />}
            {user.role === 'clinic' && <ClinicAuthView mode="account" onModeChange={setClinicMode} onSuccess={onClose} />}
            <button
              type="button"
              onClick={() => {
                authService.logout();
                onClose();
              }}
              className={`flex min-h-12 w-full items-center justify-center gap-2 rounded-xl border border-slate-400 text-sm font-bold text-slate-800 hover:bg-slate-100 ${focusRing}`}
            >
              <LogOut className="h-5 w-5" aria-hidden="true" />
              {t('auth.signIn.signOut')}
            </button>
          </>
        ) : __DEMO__ ? (
          signInForms
        ) : (
          <p className="rounded-xl border border-slate-300 bg-slate-50 p-3 text-sm">{t('auth.signIn.notReady')}</p>
        )}
      </div>
    </div>
  );
};
