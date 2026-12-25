import React, { useState } from 'react';
import { Building2, Lock, Stethoscope, User } from 'lucide-react';
import { nativeFeedback } from '../../services/nativeFeedback';
import { focusRing } from '../../shared/components/styles';
import { useI18n } from '../../shared/i18n/useI18n';
import type { PortalRole } from '../../types';
import { AdminAuthView } from './AdminAuthView';
import { ClinicAuthView } from './ClinicAuthView';
import { CustomerAuthView } from './CustomerAuthView';
import { DoctorAuthView } from './DoctorAuthView';

type Mode = 'login' | 'register' | 'account';

/** Sign-in of the demo, with a form for each role. The real one has a single form for all staff. */
export const DemoSignIn: React.FC<{ onSuccess: () => void }> = ({ onSuccess }) => {
  const { t } = useI18n();
  const [role, setRole] = useState<PortalRole>('patient');
  const [doctorMode, setDoctorMode] = useState<Mode>('login');
  const [clinicMode, setClinicMode] = useState<Mode>('login');
  const roles: { id: PortalRole; label: string; Icon: typeof User }[] = [
    { id: 'patient', label: t('auth.signIn.patient'), Icon: User },
    { id: 'doctor', label: t('auth.signIn.doctor'), Icon: Stethoscope },
    { id: 'clinic', label: t('auth.signIn.clinic'), Icon: Building2 },
    { id: 'admin', label: t('auth.signIn.admin'), Icon: Lock },
  ];

  return (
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
      {role === 'patient' && <CustomerAuthView />}
      {role === 'doctor' && <DoctorAuthView mode={doctorMode} onModeChange={setDoctorMode} onSuccess={onSuccess} />}
      {role === 'clinic' && <ClinicAuthView mode={clinicMode} onModeChange={setClinicMode} onSuccess={onSuccess} />}
      {role === 'admin' && <AdminAuthView onSuccess={onSuccess} />}
    </>
  );
};

/** The details that a doctor or a clinic of the demo can change. */
export const DemoStaffAccount: React.FC<{ portal: PortalRole; onSuccess: () => void }> = ({ portal, onSuccess }) => {
  if (portal === 'doctor') return <DoctorAuthView mode="account" onModeChange={() => {}} onSuccess={onSuccess} />;
  if (portal === 'clinic') return <ClinicAuthView mode="account" onModeChange={() => {}} onSuccess={onSuccess} />;
  return null;
};
