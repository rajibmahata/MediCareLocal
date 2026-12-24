import React, { useEffect, useState } from 'react';
import { Bell, CheckCircle2, Download, Lock, LogIn, Search, Stethoscope, Ticket, User, Volume2, VolumeX, WifiOff, X } from 'lucide-react';
import { APP_NAME } from '../../config';
import { applyUpdate, onUpdateReady } from '../../pwa/registerServiceWorker';
import type { UserProfile } from '../../services/authService';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { notificationService } from '../../services/notificationService';
import { AuthModal } from '../auth/AuthModal';
import { DemoBar } from '../demo/DemoBar';
import { NotificationDrawer } from '../notifications/NotificationDrawer';
import { LanguageSwitch } from '../../shared/components/LanguageSwitch';
import { focusRing } from '../../shared/components/styles';
import { useI18n } from '../../shared/i18n/useI18n';

export type PatientTab = 'home' | 'my_bookings' | 'account';

interface NativeAppShellProps {
  user: UserProfile | null;
  /** The marked item of the patient menu, or null on a screen that is not in the menu. */
  patientTab: PatientTab | null;
  onPatientTab: (tab: PatientTab) => void;
  /** True during a booking. The update notice waits until it is finished. */
  isBooking: boolean;
  onOpenPrivacy: () => void;
  isSignInOpen: boolean;
  onSignInOpenChange: (open: boolean) => void;
  children: React.ReactNode;
}

const iconButton = `relative flex h-12 w-12 shrink-0 items-center justify-center rounded-xl text-slate-700 hover:bg-slate-100 ${focusRing}`;

export const NativeAppShell: React.FC<NativeAppShellProps> = ({
  user,
  patientTab,
  onPatientTab,
  isBooking,
  onOpenPrivacy,
  isSignInOpen,
  onSignInOpenChange,
  children,
}) => {
  const { t } = useI18n();
  const isPatient = !user || user.role === 'patient';
  const [isOnline, setIsOnline] = useState(navigator.onLine);
  const [updateReady, setUpdateReady] = useState(false);
  const [isSoundOn, setIsSoundOn] = useState(true);
  const [showInstall, setShowInstall] = useState(false);
  const [showNotifications, setShowNotifications] = useState(false);
  const [unreadCount, setUnreadCount] = useState(0);

  useEffect(() => onUpdateReady(setUpdateReady), []);
  useEffect(
    () => notificationService.subscribe((list) => setUnreadCount(list.filter((m) => m.status !== 'read').length)),
    [],
  );

  useEffect(() => {
    const handleOnline = () => {
      setIsOnline(true);
      dbService.processSyncQueue();
    };
    const handleOffline = () => setIsOnline(false);
    window.addEventListener('online', handleOnline);
    window.addEventListener('offline', handleOffline);
    return () => {
      window.removeEventListener('online', handleOnline);
      window.removeEventListener('offline', handleOffline);
    };
  }, []);

  const menu: { id: PatientTab; label: string; Icon: typeof Search }[] = [
    { id: 'home', label: t('app.menu.findCare'), Icon: Search },
    { id: 'my_bookings', label: t('app.menu.myBookings'), Icon: Ticket },
    { id: 'account', label: t('app.menu.myAccount'), Icon: User },
  ];

  return (
    <div className="flex min-h-screen flex-col items-center bg-slate-100 text-slate-800">
      <div className={`flex min-h-screen w-full flex-col bg-white ${isPatient ? 'max-w-md' : 'max-w-6xl'}`}>
        {__DEMO__ && <DemoBar />}

        {!isOnline && (
          <p role="status" className="flex items-center gap-2 bg-slate-800 p-3 text-sm font-semibold text-white">
            <WifiOff className="h-5 w-5 shrink-0" aria-hidden="true" />
            {t('app.shell.offline')}
          </p>
        )}

        {updateReady && !isBooking && (
          <div role="status" className="flex items-center justify-between gap-2 bg-surface-container-low px-3 py-1 text-sm font-semibold text-primary">
            <span>{t('app.shell.updateReady')}</span>
            <button type="button" onClick={applyUpdate} className={`min-h-12 rounded-xl px-3 font-bold underline ${focusRing}`}>
              {t('app.shell.updateNow')}
            </button>
          </div>
        )}

        <header className="sticky top-0 z-20 border-b border-slate-200 bg-white px-3 py-2">
          <div className="flex items-center justify-between gap-2">
            <div className="flex min-w-0 items-center gap-2">
              <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-teal-700" aria-hidden="true">
                <Stethoscope className="h-5 w-5 text-white" />
              </span>
              <h1 className="truncate text-lg font-extrabold text-slate-900">{APP_NAME}</h1>
            </div>
            <button
              type="button"
              onClick={() => onSignInOpenChange(true)}
              className={`flex min-h-12 min-w-0 shrink-0 items-center gap-2 rounded-xl bg-primary px-3 text-sm font-bold text-white hover:bg-primary-hover ${focusRing}`}
            >
              {user ? <User className="hidden h-5 w-5 min-[360px]:block" aria-hidden="true" /> : <LogIn className="hidden h-5 w-5 min-[360px]:block" aria-hidden="true" />}
              <span>{user ? t('app.menu.myAccount') : t('auth.signIn.button')}</span>
            </button>
          </div>

          <div className="mt-1 flex flex-wrap items-center justify-between">
            <LanguageSwitch />

            <div className="flex">
              <button
                type="button"
                onClick={() => setIsSoundOn(nativeFeedback.toggleSound())}
                aria-label={isSoundOn ? t('app.shell.soundOff') : t('app.shell.soundOn')}
                className={iconButton}
              >
                {isSoundOn ? <Volume2 className="h-5 w-5" aria-hidden="true" /> : <VolumeX className="h-5 w-5" aria-hidden="true" />}
              </button>
              <button type="button" onClick={() => setShowInstall(true)} aria-label={t('app.install.button')} className={iconButton}>
                <Download className="h-5 w-5" aria-hidden="true" />
              </button>
              <button
                type="button"
                onClick={() => setShowNotifications(true)}
                aria-label={unreadCount > 0 ? t('app.menu.openMessages', { count: unreadCount }) : t('app.menu.messages')}
                className={iconButton}
              >
                <Bell className="h-5 w-5" aria-hidden="true" />
                {unreadCount > 0 && (
                  <span aria-hidden="true" className="absolute right-0 top-0 flex h-5 min-w-5 items-center justify-center rounded-full bg-rose-700 px-1 text-xs font-bold text-white">
                    {unreadCount}
                  </span>
                )}
              </button>
              <button type="button" onClick={onOpenPrivacy} aria-label={t('app.menu.privacy')} className={iconButton}>
                <Lock className="h-5 w-5" aria-hidden="true" />
              </button>
            </div>
          </div>
        </header>

        <main className="flex-1 bg-slate-50 p-3 pb-6 sm:p-4">{children}</main>

        {isPatient && (
          <nav aria-label={t('app.menu.label')} className="sticky bottom-0 z-20 flex border-t border-slate-200 bg-white">
            {menu.map(({ id, label, Icon }) => (
              <button
                key={id}
                type="button"
                aria-current={patientTab === id ? 'page' : undefined}
                onClick={() => {
                  nativeFeedback.tap();
                  onPatientTab(id);
                }}
                className={`flex min-h-14 flex-1 flex-col items-center justify-center border-t-4 px-1 py-1 text-sm ${focusRing} ${
                  patientTab === id ? 'border-teal-700 font-bold text-teal-800' : 'border-transparent text-slate-600'
                }`}
              >
                <Icon className="h-5 w-5" aria-hidden="true" />
                <span className="text-center leading-tight">{label}</span>
              </button>
            ))}
          </nav>
        )}

        {showInstall && (
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="install-title"
            className="fixed inset-0 z-50 flex items-end justify-center bg-slate-900/60 sm:items-center sm:p-4"
          >
            <div className="w-full max-w-md space-y-4 rounded-t-3xl bg-white p-5 text-sm sm:rounded-3xl">
              <div className="flex items-start justify-between gap-2">
                <h2 id="install-title" className="text-lg font-extrabold text-slate-900">{t('app.install.title')}</h2>
                <button type="button" onClick={() => setShowInstall(false)} aria-label={t('common.action.close')} className={iconButton}>
                  <X className="h-5 w-5" aria-hidden="true" />
                </button>
              </div>
              <p>{t('app.install.about')}</p>
              <ul className="space-y-2 rounded-2xl border border-slate-200 bg-slate-50 p-4">
                <li><strong>{t('app.install.iphoneName')}</strong> {t('app.install.iphoneSteps')}</li>
                <li><strong>{t('app.install.androidName')}</strong> {t('app.install.androidSteps')}</li>
                <li><strong>{t('app.install.computerName')}</strong> {t('app.install.computerSteps')}</li>
              </ul>
              <button
                type="button"
                onClick={() => setShowInstall(false)}
                className={`flex min-h-12 w-full items-center justify-center gap-2 rounded-2xl bg-teal-700 font-bold text-white hover:bg-teal-800 ${focusRing}`}
              >
                <CheckCircle2 className="h-5 w-5" aria-hidden="true" />
                {t('common.action.close')}
              </button>
            </div>
          </div>
        )}

        <NotificationDrawer isOpen={showNotifications} onClose={() => setShowNotifications(false)} />
        {isSignInOpen && <AuthModal user={user} onClose={() => onSignInOpenChange(false)} />}
      </div>
    </div>
  );
};
