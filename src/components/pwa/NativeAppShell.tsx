import React, { useState, useEffect } from 'react';
import { 
  Wifi, 
  WifiOff, 
  Download, 
  RotateCw, 
  Globe, 
  User, 
  Stethoscope, 
  Building2, 
  ShieldCheck, 
  Smartphone, 
  Monitor, 
  CheckCircle2, 
  AlertCircle,
  Database,
  X,
  Volume2,
  VolumeX,
  Lock,
  Bell,
  FlaskConical,
  LogIn,
  Fingerprint
} from 'lucide-react';
import { PortalRole, LanguageCode } from '../../types';
import { TRANSLATIONS, SUPPORTED_LANGUAGES } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { notificationService } from '../../services/notificationService';
import { authService, UserProfile } from '../../services/authService';
import { NotificationDrawer } from '../notifications/NotificationDrawer';
import { AuthModal } from '../auth/AuthModal';
import { QaTestRunnerModal } from '../qa/QaTestRunnerModal';

interface NativeAppShellProps {
  currentRole: PortalRole;
  onRoleChange: (role: PortalRole) => void;
  currentLanguage: LanguageCode;
  onLanguageChange: (lang: LanguageCode) => void;
  children: React.ReactNode;
  onOpenDiagnostics: () => void;
  onOpenPrivacy: () => void;
}

export const NativeAppShell: React.FC<NativeAppShellProps> = ({
  currentRole,
  onRoleChange,
  currentLanguage,
  onLanguageChange,
  children,
  onOpenDiagnostics,
  onOpenPrivacy,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [isOnline, setIsOnline] = useState<boolean>(true);
  const [pendingSyncCount, setPendingSyncCount] = useState<number>(0);
  const [isSyncing, setIsSyncing] = useState<boolean>(false);
  const [platformMode, setPlatformMode] = useState<'ios' | 'android' | 'desktop'>('android');
  const [showInstallModal, setShowInstallModal] = useState<boolean>(false);
  const [isSoundOn, setIsSoundOn] = useState<boolean>(true);
  const [showSyncSuccessToast, setShowSyncSuccessToast] = useState<boolean>(false);
  const [currentTime, setCurrentTime] = useState<string>('');

  // Modals state
  const [showNotifications, setShowNotifications] = useState<boolean>(false);
  const [showAuthModal, setShowAuthModal] = useState<boolean>(false);
  const [showQaRunner, setShowQaRunner] = useState<boolean>(false);
  const [unreadNotificationsCount, setUnreadNotificationsCount] = useState<number>(0);
  const [currentUser, setCurrentUser] = useState<UserProfile>(authService.getCurrentUser());

  useEffect(() => {
    const unsubAuth = authService.subscribe((u) => {
      setCurrentUser(u);
    });
    const unsubNotif = notificationService.subscribe((list) => {
      setUnreadNotificationsCount(list.filter((m) => m.status !== 'read').length);
    });
    return () => {
      unsubAuth();
      unsubNotif();
    };
  }, []);

  useEffect(() => {
    const updateTime = () => {
      const now = new Date();
      setCurrentTime(now.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }));
    };
    updateTime();
    const interval = setInterval(updateTime, 10000);
    return () => clearInterval(interval);
  }, []);

  useEffect(() => {
    setIsOnline(navigator.onLine);
    const handleOnline = () => {
      setIsOnline(true);
      nativeFeedback.tap();
      handleSyncNow();
    };
    const handleOffline = () => {
      setIsOnline(false);
      nativeFeedback.warning();
    };

    window.addEventListener('online', handleOnline);
    window.addEventListener('offline', handleOffline);

    const unsubscribe = dbService.onSyncChange((count, syncing) => {
      setPendingSyncCount(count);
      setIsSyncing(syncing);
    });

    return () => {
      window.removeEventListener('online', handleOnline);
      window.removeEventListener('offline', handleOffline);
      unsubscribe();
    };
  }, []);

  const handleSyncNow = async () => {
    nativeFeedback.tap();
    setIsSyncing(true);
    const result = await dbService.processSyncQueue();
    setIsSyncing(false);
    if (result.syncedCount > 0) {
      nativeFeedback.syncComplete();
      setShowSyncSuccessToast(true);
      setTimeout(() => setShowSyncSuccessToast(false), 3000);
    }
  };

  const handleRoleSelect = (role: PortalRole) => {
    nativeFeedback.tap();
    onRoleChange(role);
  };

  const handleLangSelect = (e: React.ChangeEvent<HTMLSelectElement>) => {
    nativeFeedback.tap();
    onLanguageChange(e.target.value as LanguageCode);
  };

  const toggleSound = () => {
    const state = nativeFeedback.toggleSound();
    setIsSoundOn(state);
    nativeFeedback.tap();
  };

  return (
    <div className="min-h-screen bg-slate-100/80 text-slate-800 flex flex-col items-center justify-start p-0 md:p-3 selection:bg-teal-500 selection:text-white">
      {/* Outer Shell Wrapper (Native Mobile Frame on Desktop or Responsive Canvas) */}
      <div 
        className={`w-full ${
          platformMode === 'desktop' 
            ? 'max-w-6xl' 
            : 'max-w-md shadow-2xl shadow-slate-300/60 rounded-none md:rounded-3xl border-0 md:border md:border-slate-200/80'
        } bg-white min-h-screen flex flex-col relative overflow-hidden transition-all duration-300`}
      >
        {/* Top Native Device Status Bar */}
        <div className="bg-slate-50/95 backdrop-blur-md px-4 pt-2.5 pb-1.5 flex items-center justify-between text-xs text-slate-500 border-b border-slate-200/70 select-none z-30">
          <div className="flex items-center space-x-1.5">
            <span className="font-bold text-slate-800 tracking-tight">{currentTime || '09:41'}</span>
            <span className="text-[10px] font-semibold text-teal-700 bg-teal-50 px-1.5 py-0.5 rounded-full border border-teal-200/60">
              PWA Standalone
            </span>
          </div>

          <div className="flex items-center space-x-2">
            {/* Online / Offline status badge */}
            <div 
              onClick={onOpenDiagnostics}
              className={`flex items-center space-x-1 px-2 py-0.5 rounded-full cursor-pointer transition-all ${
                isOnline 
                  ? 'bg-emerald-50 text-emerald-700 border border-emerald-200 hover:bg-emerald-100' 
                  : 'bg-amber-50 text-amber-800 border border-amber-300 animate-pulse'
              }`}
              title="Click to open PWA Offline Diagnostics"
            >
              {isOnline ? <Wifi className="w-3 h-3 text-emerald-600" /> : <WifiOff className="w-3 h-3 text-amber-600" />}
              <span className="text-[11px] font-semibold">{isOnline ? 'Online' : 'Offline'}</span>
              {pendingSyncCount > 0 && (
                <span className="bg-amber-500 text-white text-[10px] font-bold px-1.5 rounded-full ml-0.5">
                  {pendingSyncCount}
                </span>
              )}
            </div>

            {/* QA Test Runner Button */}
            <button
              onClick={() => { setShowQaRunner(true); nativeFeedback.tap(); }}
              className="bg-purple-50 hover:bg-purple-100 border border-purple-200 text-purple-700 px-2 py-0.5 rounded-full text-[11px] font-semibold flex items-center space-x-1 transition-colors"
              title="Open Automated QA Test Suite"
            >
              <FlaskConical className="w-3 h-3 text-purple-600" />
              <span className="hidden sm:inline">QA Suites</span>
            </button>

            {/* Platform device style preview switcher */}
            <div className="hidden sm:flex items-center bg-slate-100 rounded-lg p-0.5 border border-slate-200">
              <button 
                onClick={() => { setPlatformMode('android'); nativeFeedback.tap(); }}
                className={`p-1 rounded text-[10px] transition-colors ${platformMode === 'android' ? 'bg-teal-600 text-white shadow-xs font-bold' : 'text-slate-500 hover:text-slate-800'}`}
                title="Mobile View"
              >
                <Smartphone className="w-3 h-3" />
              </button>
              <button 
                onClick={() => { setPlatformMode('desktop'); nativeFeedback.tap(); }}
                className={`p-1 rounded text-[10px] transition-colors ${platformMode === 'desktop' ? 'bg-teal-600 text-white shadow-xs font-bold' : 'text-slate-500 hover:text-slate-800'}`}
                title="Desktop View"
              >
                <Monitor className="w-3 h-3" />
              </button>
            </div>

            {/* Sound Toggle */}
            <button 
              onClick={toggleSound}
              className="p-1 rounded text-slate-500 hover:text-slate-800 transition-colors"
              title={isSoundOn ? 'Sound Chimes On' : 'Sound Muted'}
            >
              {isSoundOn ? <Volume2 className="w-3.5 h-3.5 text-teal-600" /> : <VolumeX className="w-3.5 h-3.5" />}
            </button>
          </div>
        </div>

        {/* Global Offline Sync Banner (Always visible when offline or pending items exist) */}
        {(!isOnline || pendingSyncCount > 0) && (
          <div className="bg-gradient-to-r from-amber-500 to-orange-500 text-white px-3.5 py-2 flex items-center justify-between text-xs z-20 shadow-md">
            <div className="flex items-center space-x-2">
              <AlertCircle className="w-4 h-4 text-white shrink-0" />
              <div>
                <span className="font-bold">
                  {!isOnline ? 'Offline Mode Active' : `${pendingSyncCount} Changes Pending Sync`}
                </span>
                <p className="text-[11px] text-amber-100 leading-tight">
                  {!isOnline ? 'All bookings & reviews saved offline in IndexedDB.' : 'Click to sync local actions with cloud.'}
                </p>
              </div>
            </div>

            <button
              onClick={handleSyncNow}
              disabled={isSyncing}
              className="bg-white hover:bg-slate-50 text-slate-900 font-bold px-2.5 py-1 rounded-lg text-[11px] flex items-center space-x-1 shrink-0 active:scale-95 transition-transform shadow-xs"
            >
              <RotateCw className={`w-3 h-3 ${isSyncing ? 'animate-spin text-teal-600' : 'text-teal-600'}`} />
              <span>{isSyncing ? 'Syncing...' : 'Sync Now'}</span>
            </button>
          </div>
        )}

        {/* Top Main Navigation Bar */}
        <header className="bg-white/95 backdrop-blur-md px-3.5 py-2.5 border-b border-slate-100 flex items-center justify-between sticky top-0 z-20 shadow-xs">
          <div className="flex items-center space-x-2.5">
            <div className="w-9 h-9 rounded-xl bg-gradient-to-tr from-teal-600 to-emerald-500 flex items-center justify-center shadow-md shadow-teal-600/20 ring-2 ring-teal-50">
              <Stethoscope className="w-5 h-5 text-white" />
            </div>
            <div>
              <div className="flex items-center space-x-1.5">
                <h1 className="text-base font-extrabold tracking-tight text-slate-900 leading-none">
                  MediCare<span className="text-teal-600">Local</span>
                </h1>
                <span className="text-[9px] font-extrabold uppercase tracking-wider bg-teal-50 text-teal-700 px-1.5 py-0.5 rounded-full border border-teal-200">
                  Verified
                </span>
              </div>
              <p className="text-[10px] text-slate-500 font-medium leading-tight mt-0.5 line-clamp-1">
                {t.tagline}
              </p>
            </div>
          </div>

          <div className="flex items-center space-x-1.5">
            {/* Language Selector */}
            <div className="relative flex items-center bg-slate-50 border border-slate-200/80 rounded-lg px-1.5 py-1 hover:border-slate-300 transition-colors">
              <Globe className="w-3.5 h-3.5 text-teal-600 mr-1" />
              <select
                value={currentLanguage}
                onChange={handleLangSelect}
                className="bg-transparent text-slate-700 text-xs font-semibold focus:outline-none cursor-pointer pr-1"
              >
                {SUPPORTED_LANGUAGES.map((lang) => (
                  <option key={lang.code} value={lang.code} className="bg-white text-slate-800">
                    {lang.nativeName}
                  </option>
                ))}
              </select>
            </div>

            {/* Install PWA Button */}
            <button
              onClick={() => { setShowInstallModal(true); nativeFeedback.tap(); }}
              className="bg-teal-50 hover:bg-teal-100 border border-teal-200 text-teal-700 px-2 py-1 rounded-lg text-xs font-bold flex items-center space-x-1 transition-colors"
              title="Install MediCareLocal as Native PWA"
            >
              <Download className="w-3.5 h-3.5 text-teal-600" />
              <span className="hidden sm:inline">Install</span>
            </button>

            {/* Notification Bell */}
            <button
              onClick={() => { setShowNotifications(true); nativeFeedback.tap(); }}
              className="bg-slate-50 hover:bg-slate-100 border border-slate-200 text-slate-700 p-1.5 rounded-lg text-xs transition-colors relative"
              title="SMS/WhatsApp Notification Center"
            >
              <Bell className="w-3.5 h-3.5 text-teal-600" />
              {unreadNotificationsCount > 0 && (
                <span className="absolute -top-1 -right-1 bg-amber-500 text-white text-[9px] font-extrabold w-4 h-4 rounded-full flex items-center justify-center shadow-xs animate-pulse">
                  {unreadNotificationsCount}
                </span>
              )}
            </button>

            {/* Biometric Passkey Quick Auth */}
            <button
              onClick={() => { setShowAuthModal(true); nativeFeedback.tap(); }}
              className="bg-[#eff4ff] hover:bg-[#dbeafe] border border-[#d3e4fe] text-[#003d9b] p-1.5 rounded-lg text-xs transition-colors flex items-center space-x-1 cursor-pointer"
              title="Biometric Passkey Sign-In (WebAuthn)"
            >
              <Fingerprint className="w-3.5 h-3.5" />
              <span className="hidden md:inline text-[11px] font-bold">Passkey</span>
            </button>

            {/* User Auth & Persona Switcher */}
            <button
              onClick={() => { setShowAuthModal(true); nativeFeedback.tap(); }}
              className="bg-[#003d9b] hover:bg-[#002f78] text-white px-2.5 py-1 rounded-lg text-xs font-semibold flex items-center space-x-1.5 shadow-sm shadow-[#003d9b]/20 transition-all cursor-pointer"
              title={`Logged in as ${currentUser.name} (${currentUser.role})`}
            >
              <User className="w-3.5 h-3.5 text-white" />
              <span className="hidden sm:inline text-[11px] font-bold truncate max-w-[80px]">{currentUser.name.split(' ')[0]}</span>
            </button>

            {/* Privacy & DPDP Button */}
            <button
              onClick={() => { onOpenPrivacy(); nativeFeedback.tap(); }}
              className="bg-slate-50 hover:bg-slate-100 border border-slate-200 text-slate-700 p-1.5 rounded-lg text-xs transition-colors"
              title="DPDP Privacy & Consent Center"
            >
              <Lock className="w-3.5 h-3.5 text-teal-600" />
            </button>
          </div>
        </header>

        {/* Role Switching Segmented Tab Bar */}
        <div className="bg-slate-50/90 px-3 py-1.5 border-b border-slate-200/70 flex items-center justify-between overflow-x-auto no-scrollbar gap-1.5 text-xs">
          <button
            onClick={() => handleRoleSelect('patient')}
            className={`px-3 py-1.5 rounded-xl font-bold whitespace-nowrap transition-all flex items-center space-x-1.5 ${
              currentRole === 'patient'
                ? 'bg-teal-600 text-white shadow-sm shadow-teal-600/30'
                : 'text-slate-600 hover:text-slate-900 hover:bg-slate-200/60'
            }`}
          >
            <User className="w-3.5 h-3.5" />
            <span>{t.patientPortal}</span>
          </button>

          <button
            onClick={() => handleRoleSelect('doctor')}
            className={`px-3 py-1.5 rounded-xl font-bold whitespace-nowrap transition-all flex items-center space-x-1.5 ${
              currentRole === 'doctor'
                ? 'bg-teal-600 text-white shadow-sm shadow-teal-600/30'
                : 'text-slate-600 hover:text-slate-900 hover:bg-slate-200/60'
            }`}
          >
            <Stethoscope className="w-3.5 h-3.5" />
            <span>{t.doctorPortal}</span>
          </button>

          <button
            onClick={() => handleRoleSelect('clinic')}
            className={`px-3 py-1.5 rounded-xl font-bold whitespace-nowrap transition-all flex items-center space-x-1.5 ${
              currentRole === 'clinic'
                ? 'bg-teal-600 text-white shadow-sm shadow-teal-600/30'
                : 'text-slate-600 hover:text-slate-900 hover:bg-slate-200/60'
            }`}
          >
            <Building2 className="w-3.5 h-3.5" />
            <span>{t.clinicPortal}</span>
          </button>

          <button
            onClick={() => handleRoleSelect('admin')}
            className={`px-3 py-1.5 rounded-xl font-bold whitespace-nowrap transition-all flex items-center space-x-1.5 ${
              currentRole === 'admin'
                ? 'bg-teal-600 text-white shadow-sm shadow-teal-600/30'
                : 'text-slate-600 hover:text-slate-900 hover:bg-slate-200/60'
            }`}
          >
            <ShieldCheck className="w-3.5 h-3.5" />
            <span>{t.adminPortal}</span>
          </button>
        </div>

        {/* Main Content Area */}
        <main className="flex-1 overflow-y-auto pb-20 p-3 sm:p-4 bg-slate-50/50">
          {children}
        </main>

        {/* Bottom Native Tab Bar (Fixed for Mobile app feel) */}
        <div className="bg-white/95 backdrop-blur-lg border-t border-slate-200/80 py-2 px-3 flex items-center justify-around sticky bottom-0 z-30 select-none shadow-lg shadow-slate-200/50">
          <button
            onClick={() => handleRoleSelect('patient')}
            className={`flex flex-col items-center py-1 px-3 rounded-xl transition-all ${
              currentRole === 'patient' ? 'text-teal-600 font-bold scale-105' : 'text-slate-500 hover:text-slate-800'
            }`}
          >
            <Stethoscope className="w-5 h-5 mb-0.5" />
            <span className="text-[10px] font-semibold">Find Care</span>
          </button>

          <button
            onClick={() => handleRoleSelect('doctor')}
            className={`flex flex-col items-center py-1 px-3 rounded-xl transition-all ${
              currentRole === 'doctor' ? 'text-teal-600 font-bold scale-105' : 'text-slate-500 hover:text-slate-800'
            }`}
          >
            <User className="w-5 h-5 mb-0.5" />
            <span className="text-[10px] font-semibold">Doctor OPD</span>
          </button>

          <button
            onClick={() => handleRoleSelect('clinic')}
            className={`flex flex-col items-center py-1 px-3 rounded-xl transition-all ${
              currentRole === 'clinic' ? 'text-teal-600 font-bold scale-105' : 'text-slate-500 hover:text-slate-800'
            }`}
          >
            <Building2 className="w-5 h-5 mb-0.5" />
            <span className="text-[10px] font-semibold">Front Desk</span>
          </button>

          <button
            onClick={() => { onOpenDiagnostics(); nativeFeedback.tap(); }}
            className="flex flex-col items-center py-1 px-3 rounded-xl text-slate-500 hover:text-slate-800 transition-all relative"
          >
            <Database className="w-5 h-5 mb-0.5 text-amber-500" />
            <span className="text-[10px] font-semibold">Offline DB</span>
            {pendingSyncCount > 0 && (
              <span className="absolute top-0.5 right-2 w-2 h-2 rounded-full bg-amber-500 ring-2 ring-white animate-ping" />
            )}
          </button>
        </div>

        {/* Sync Success Toast */}
        {showSyncSuccessToast && (
          <div className="fixed bottom-20 left-1/2 -translate-x-1/2 bg-emerald-600 text-white px-4 py-2.5 rounded-2xl shadow-xl flex items-center space-x-2 text-xs font-bold z-50 animate-bounce">
            <CheckCircle2 className="w-4 h-4 text-emerald-100" />
            <span>{t.synced}</span>
          </div>
        )}

        {/* Install PWA Modal / Native Add to Home Screen Sheet */}
        {showInstallModal && (
          <div className="fixed inset-0 bg-slate-900/60 backdrop-blur-xs z-50 flex items-end sm:items-center justify-center p-0 sm:p-4">
            <div className="bg-white border border-slate-200 rounded-t-3xl sm:rounded-3xl w-full max-w-md p-6 text-slate-800 shadow-2xl relative animate-in slide-in-from-bottom duration-200">
              <button
                onClick={() => setShowInstallModal(false)}
                className="absolute top-4 right-4 p-1.5 rounded-full text-slate-400 hover:text-slate-700 bg-slate-100 hover:bg-slate-200 transition-colors"
              >
                <X className="w-4 h-4" />
              </button>

              <div className="flex items-center space-x-3.5 mb-4">
                <div className="w-12 h-12 rounded-2xl bg-gradient-to-tr from-teal-600 to-emerald-500 flex items-center justify-center shadow-lg shadow-teal-600/30">
                  <Stethoscope className="w-6 h-6 text-white" />
                </div>
                <div>
                  <h3 className="text-base font-extrabold text-slate-900">MediCareLocal PWA</h3>
                  <p className="text-xs text-teal-600 font-semibold">100% Offline-Ready Progressive Web App</p>
                </div>
              </div>

              <p className="text-xs text-slate-600 mb-4 leading-relaxed">
                Install MediCareLocal on your phone or computer for instant access to verified local clinics, offline token booking, live OPD queues, and doctor chamber rosters.
              </p>

              <div className="space-y-2.5 bg-slate-50 p-4 rounded-2xl border border-slate-200/80 text-xs mb-5">
                <div className="flex items-start space-x-2.5">
                  <span className="w-5 h-5 rounded-full bg-teal-100 text-teal-700 font-bold flex items-center justify-center text-[11px] shrink-0">1</span>
                  <div>
                    <span className="font-bold text-slate-800">On iOS (Safari):</span>
                    <p className="text-slate-500 text-[11px]">Tap Share icon at bottom &gt; tap <strong className="text-teal-700">&quot;Add to Home Screen&quot;</strong>.</p>
                  </div>
                </div>
                <div className="flex items-start space-x-2.5">
                  <span className="w-5 h-5 rounded-full bg-teal-100 text-teal-700 font-bold flex items-center justify-center text-[11px] shrink-0">2</span>
                  <div>
                    <span className="font-bold text-slate-800">On Android (Chrome):</span>
                    <p className="text-slate-500 text-[11px]">Tap three dots &gt; tap <strong className="text-teal-700">&quot;Install app&quot;</strong> or &quot;Add to Home screen&quot;.</p>
                  </div>
                </div>
                <div className="flex items-start space-x-2.5">
                  <span className="w-5 h-5 rounded-full bg-teal-100 text-teal-700 font-bold flex items-center justify-center text-[11px] shrink-0">3</span>
                  <div>
                    <span className="font-bold text-slate-800">On Desktop (Chrome/Edge):</span>
                    <p className="text-slate-500 text-[11px]">Click the Install icon in the browser address bar.</p>
                  </div>
                </div>
              </div>

              <div className="flex items-center space-x-2">
                <button
                  onClick={() => {
                    setShowInstallModal(false);
                    nativeFeedback.success();
                  }}
                  className="flex-1 bg-teal-600 hover:bg-teal-700 text-white font-bold py-3 rounded-2xl text-xs flex items-center justify-center space-x-2 shadow-lg shadow-teal-600/30 active:scale-98 transition-all"
                >
                  <CheckCircle2 className="w-4 h-4" />
                  <span>Got It, Continue to MediCareLocal</span>
                </button>
              </div>
            </div>
          </div>
        )}

        {/* Notifications Multi-Channel Drawer */}
        <NotificationDrawer
          isOpen={showNotifications}
          onClose={() => setShowNotifications(false)}
        />

        {/* Multi-Persona Auth & Phone OTP Modal */}
        <AuthModal
          isOpen={showAuthModal}
          onClose={() => setShowAuthModal(false)}
          onRoleChange={onRoleChange}
        />

        {/* Automated QA Suite Test Runner Modal */}
        <QaTestRunnerModal
          isOpen={showQaRunner}
          onClose={() => setShowQaRunner(false)}
        />
      </div>
    </div>
  );
};
