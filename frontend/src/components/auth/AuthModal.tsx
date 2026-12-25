import React, { useEffect, useRef, useState } from 'react';
import { LogOut, X } from 'lucide-react';
import { useProfile } from '../../features/account/hooks';
import { signOut } from '../../features/login/hooks';
import { Avatar } from '../../shared/components/Avatar';
import { Button } from '../../shared/components/Button';
import { CustomerAuthView } from './CustomerAuthView';
import { DemoSignIn, DemoStaffAccount } from './DemoSignIn';
import { StaffSignIn } from './StaffSignIn';
import type { SessionUser } from '../../shared/session/types';
import { useI18n } from '../../shared/i18n/useI18n';

interface AuthModalProps {
  user: SessionUser | null;
  onClose: () => void;
}

const focusRing = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';

export const AuthModal: React.FC<AuthModalProps> = ({ user, onClose }) => {
  const { t } = useI18n();
  const profile = useProfile().data;
  const dialogRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const opener = document.activeElement;
    dialogRef.current?.focus();
    return () => {
      if (opener instanceof HTMLElement) opener.focus();
    };
  }, []);

  const [isStaff, setIsStaff] = useState(false);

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
              <Avatar name={profile?.name ?? t(`auth.signIn.${user.portal}`)} />
              <div className="min-w-0">
                <p className="font-extrabold text-[#0b1c30]">{profile?.name ?? t(`auth.signIn.${user.portal}`)}</p>
                {profile && <p className="break-words text-sm text-slate-600">{profile.email}</p>}
              </div>
            </div>
            {__DEMO__ && <DemoStaffAccount portal={user.portal} onSuccess={onClose} />}
            <button
              type="button"
              onClick={() => {
                void signOut();
                onClose();
              }}
              className={`flex min-h-12 w-full items-center justify-center gap-2 rounded-xl border border-slate-400 text-sm font-bold text-slate-800 hover:bg-slate-100 ${focusRing}`}
            >
              <LogOut className="h-5 w-5" aria-hidden="true" />
              {t('auth.signIn.signOut')}
            </button>
            {!__DEMO__ && (
              <Button
                variant="quiet"
                className="w-full"
                onClick={() => {
                  void signOut({ everywhere: true });
                  onClose();
                }}
              >
                {t('auth.signIn.signOutEverywhere')}
              </Button>
            )}
          </>
        ) : __DEMO__ ? (
          <DemoSignIn onSuccess={onClose} />
        ) : (
          <>
            <div className="flex flex-wrap gap-2">
              {[false, true].map((staff) => (
                <Button
                  key={String(staff)}
                  variant={staff === isStaff ? 'primary' : 'secondary'}
                  aria-pressed={staff === isStaff}
                  className="flex-1"
                  onClick={() => setIsStaff(staff)}
                >
                  {staff ? t('auth.signIn.staff') : t('auth.signIn.patient')}
                </Button>
              ))}
            </div>
            {isStaff ? <StaffSignIn /> : <CustomerAuthView />}
          </>
        )}
      </div>
    </div>
  );
};
