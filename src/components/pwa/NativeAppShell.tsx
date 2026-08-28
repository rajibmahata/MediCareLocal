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
  Lock
} from 'lucide-react';
import { PortalRole, LanguageCode } from '../../types';
import { TRANSLATIONS, SUPPORTED_LANGUAGES } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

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
    <div className="min-h-screen bg-slate-950 text-slate-100 flex flex-col items-center justify-start p-0 md:p-3 selection:bg-teal-600 selection:text-white">
      {/* Outer Shell Wrapper (Native Mobile Frame on Desktop or Responsive Canvas) */}
      <div 
        className={`w-full ${
          platformMode === 'desktop' 
            ? 'max-w-6xl' 
            : 'max-w-md shadow-2xl rounded-none md:rounded-3xl border-0 md:border md:border-slate-800'
        } bg-slate-900 min-h-screen flex flex-col relative overflow-hidden transition-all duration-300`}
      >
        {/* Top Native Device Status Bar */}
        <div className="bg-slate-950/90 backdrop-blur-md px-4 pt-2 pb-1.5 flex items-center justify-between text-xs text-slate-400 border-b border-slate-800/80 select-none z-30">
          <div className="flex items-center space-x-1.5">
            <span className="font-semibold text-slate-200 tracking-tight">{currentTime || '09:41'}</span>
            <span className="text-[10px] text-teal-400 bg-teal-950/80 px-1.5 py-0.5 rounded border border-teal-800/50">
              PWA Standalone
            </span>
          </div>

          <div className="flex items-center space-x-2.5">
            {/* Online / Offline status badge */}
            <div 
              onClick={onOpenDiagnostics}
              className={`flex items-center space-x-1 px-2 py-0.5 rounded-full cursor-pointer transition-all ${
                isOnline 
                  ? 'bg-emerald-950/70 text-emerald-300 border border-emerald-800/60 hover:bg-emerald-900/60' 
                  : 'bg-amber-950/80 text-amber-300 border border-amber-800 animate-pulse'
              }`}
              title="Click to open PWA Offline Diagnostics"
            >
              {isOnline ? <Wifi className="w-3 h-3 text-emerald-400" /> : <WifiOff className="w-3 h-3 text-amber-400" />}
              <span className="text-[11px] font-medium">{isOnline ? 'Online' : 'Offline Engine'}</span>
              {pendingSyncCount > 0 && (
                <span className="bg-amber-500 text-slate-950 text-[10px] font-bold px-1 rounded-full ml-0.5">
                  {pendingSyncCount}
                </span>
              )}
            </div>

            {/* Platform device style preview switcher */}
            <div className="hidden sm:flex items-center bg-slate-800/90 rounded-lg p-0.5 border border-slate-700">
              <button 
                onClick={() => { setPlatformMode('android'); nativeFeedback.tap(); }}
                className={`p-1 rounded text-[10px] ${platformMode === 'android' ? 'bg-teal-600 text-white font-bold' : 'text-slate-400'}`}
                title="Android Material Native View"
              >
                <Smartphone className="w-3 h-3" />
              </button>
              <button 
                onClick={() => { setPlatformMode('desktop'); nativeFeedback.tap(); }}
                className={`p-1 rounded text-[10px] ${platformMode === 'desktop' ? 'bg-teal-600 text-white font-bold' : 'text-slate-400'}`}
                title="Desktop Responsive View"
              >
                <Monitor className="w-3 h-3" />
              </button>
            </div>

            {/* Sound Toggle */}
            <button 
              onClick={toggleSound}
              className="p-1 rounded text-slate-400 hover:text-slate-200 transition-colors"
              title={isSoundOn ? 'Sound Chimes On' : 'Sound Muted'}
            >
              {isSoundOn ? <Volume2 className="w-3.5 h-3.5 text-teal-400" /> : <VolumeX className="w-3.5 h-3.5" />}
            </button>
          </div>
        </div>

        {/* Global Offline Sync Banner (Always visible when offline or pending items exist) */}
        {(!isOnline || pendingSyncCount > 0) && (
          <div className="bg-amber-950/90 border-b border-amber-800/80 px-3.5 py-2 flex items-center justify-between text-xs text-amber-200 z-20 shadow-md">
            <div className="flex items-center space-x-2">
              <AlertCircle className="w-4 h-4 text-amber-400 shrink-0" />
              <div>
                <span className="font-semibold text-amber-100">
                  {!isOnline ? 'Offline Mode Active' : `${pendingSyncCount} Changes Pending Sync`}
                </span>
                <p className="text-[11px] text-amber-300/90 leading-tight">
                  {!isOnline ? 'All bookings & reviews are saved to IndexedDB.' : 'Click to sync local actions with cloud.'}
                </p>
              </div>
            </div>

            <button
              onClick={handleSyncNow}
              disabled={isSyncing}
              className="bg-amber-500 hover:bg-amber-400 disabled:opacity-50 text-slate-950 font-bold px-2.5 py-1 rounded-md text-[11px] flex items-center space-x-1 shrink-0 active:scale-95 transition-transform"
            >
              <RotateCw className={`w-3 h-3 ${isSyncing ? 'animate-spin' : ''}`} />
              <span>{isSyncing ? 'Syncing...' : 'Sync Now'}</span>
            </button>
          </div>
        )}

        {/* Top Main Navigation Bar */}
        <header className="bg-slate-900/95 backdrop-blur-md px-3.5 py-2.5 border-b border-slate-800 flex items-center justify-between sticky top-0 z-20">
          <div className="flex items-center space-x-2">
            <div className="w-8 h-8 rounded-xl bg-gradient-to-tr from-teal-600 to-emerald-400 flex items-center justify-center shadow-lg shadow-teal-900/40">
              <Stethoscope className="w-4.5 h-4.5 text-white" />
            </div>
            <div>
              <div className="flex items-center space-x-1.5">
                <h1 className="text-base font-extrabold tracking-tight text-white leading-none">
                  CareLocal
                </h1>
                <span className="text-[10px] font-bold uppercase tracking-wider bg-teal-900/70 text-teal-300 px-1.5 py-0.5 rounded border border-teal-700/50">
                  IN
                </span>
              </div>
              <p className="text-[10px] text-slate-400 leading-tight mt-0.5">
                {t.tagline}
              </p>
            </div>
          </div>

          <div className="flex items-center space-x-1.5">
            {/* Language Selector */}
            <div className="relative flex items-center bg-slate-800 border border-slate-700 rounded-lg px-1.5 py-1">
              <Globe className="w-3.5 h-3.5 text-teal-400 mr-1" />
              <select
                value={currentLanguage}
                onChange={handleLangSelect}
                className="bg-transparent text-slate-200 text-xs font-medium focus:outline-none cursor-pointer pr-1"
              >
                {SUPPORTED_LANGUAGES.map((lang) => (
                  <option key={lang.code} value={lang.code} className="bg-slate-900 text-slate-200">
                    {lang.nativeName}
                  </option>
                ))}
              </select>
            </div>

            {/* Install PWA Button */}
            <button
              onClick={() => { setShowInstallModal(true); nativeFeedback.tap(); }}
              className="bg-teal-600/20 hover:bg-teal-600/30 border border-teal-500/40 text-teal-300 px-2 py-1 rounded-lg text-xs font-semibold flex items-center space-x-1 transition-colors"
              title="Install CareLocal as Native PWA"
            >
              <Download className="w-3.5 h-3.5 text-teal-400" />
              <span className="hidden sm:inline">Install</span>
            </button>

            {/* Privacy & DPDP Button */}
            <button
              onClick={() => { onOpenPrivacy(); nativeFeedback.tap(); }}
              className="bg-slate-800 hover:bg-slate-700 border border-slate-700 text-slate-300 p-1.5 rounded-lg text-xs transition-colors"
              title="DPDP Privacy & Consent Center"
            >
              <Lock className="w-3.5 h-3.5 text-teal-400" />
            </button>
          </div>
        </header>

        {/* Role Switching Segmented Tab Bar */}
        <div className="bg-slate-950/80 px-2.5 py-1.5 border-b border-slate-800/80 flex items-center justify-between overflow-x-auto no-scrollbar gap-1 text-xs">
          <button
            onClick={() => handleRoleSelect('patient')}
            className={`px-2.5 py-1 rounded-md font-semibold whitespace-nowrap transition-all flex items-center space-x-1 ${
              currentRole === 'patient'
                ? 'bg-teal-600 text-white shadow-sm'
                : 'text-slate-400 hover:text-slate-200 hover:bg-slate-800/60'
            }`}
          >
            <User className="w-3.5 h-3.5" />
            <span>{t.patientPortal}</span>
          </button>

          <button
            onClick={() => handleRoleSelect('doctor')}
            className={`px-2.5 py-1 rounded-md font-semibold whitespace-nowrap transition-all flex items-center space-x-1 ${
              currentRole === 'doctor'
                ? 'bg-teal-600 text-white shadow-sm'
                : 'text-slate-400 hover:text-slate-200 hover:bg-slate-800/60'
            }`}
          >
            <Stethoscope className="w-3.5 h-3.5" />
            <span>{t.doctorPortal}</span>
          </button>

          <button
            onClick={() => handleRoleSelect('clinic')}
            className={`px-2.5 py-1 rounded-md font-semibold whitespace-nowrap transition-all flex items-center space-x-1 ${
              currentRole === 'clinic'
                ? 'bg-teal-600 text-white shadow-sm'
                : 'text-slate-400 hover:text-slate-200 hover:bg-slate-800/60'
            }`}
          >
            <Building2 className="w-3.5 h-3.5" />
            <span>{t.clinicPortal}</span>
          </button>

          <button
            onClick={() => handleRoleSelect('admin')}
            className={`px-2.5 py-1 rounded-md font-semibold whitespace-nowrap transition-all flex items-center space-x-1 ${
              currentRole === 'admin'
                ? 'bg-teal-600 text-white shadow-sm'
                : 'text-slate-400 hover:text-slate-200 hover:bg-slate-800/60'
            }`}
          >
            <ShieldCheck className="w-3.5 h-3.5" />
            <span>{t.adminPortal}</span>
          </button>
        </div>

        {/* Main Content Area */}
        <main className="flex-1 overflow-y-auto pb-20 p-3 sm:p-4">
          {children}
        </main>

        {/* Bottom Native Tab Bar (Fixed for Mobile app feel) */}
        <div className="bg-slate-950/95 backdrop-blur-lg border-t border-slate-800 py-1.5 px-3 flex items-center justify-around sticky bottom-0 z-30 select-none">
          <button
            onClick={() => handleRoleSelect('patient')}
            className={`flex flex-col items-center py-1 px-3 rounded-xl transition-all ${
              currentRole === 'patient' ? 'text-teal-400 font-bold scale-105' : 'text-slate-400 hover:text-slate-200'
            }`}
          >
            <Stethoscope className="w-5 h-5 mb-0.5" />
            <span className="text-[10px]">Find Care</span>
          </button>

          <button
            onClick={() => handleRoleSelect('doctor')}
            className={`flex flex-col items-center py-1 px-3 rounded-xl transition-all ${
              currentRole === 'doctor' ? 'text-teal-400 font-bold scale-105' : 'text-slate-400 hover:text-slate-200'
            }`}
          >
            <User className="w-5 h-5 mb-0.5" />
            <span className="text-[10px]">Doctor OPD</span>
          </button>

          <button
            onClick={() => handleRoleSelect('clinic')}
            className={`flex flex-col items-center py-1 px-3 rounded-xl transition-all ${
              currentRole === 'clinic' ? 'text-teal-400 font-bold scale-105' : 'text-slate-400 hover:text-slate-200'
            }`}
          >
            <Building2 className="w-5 h-5 mb-0.5" />
            <span className="text-[10px]">Front Desk</span>
          </button>

          <button
            onClick={() => { onOpenDiagnostics(); nativeFeedback.tap(); }}
            className="flex flex-col items-center py-1 px-3 rounded-xl text-slate-400 hover:text-slate-200 transition-all relative"
          >
            <Database className="w-5 h-5 mb-0.5 text-amber-400" />
            <span className="text-[10px]">Offline DB</span>
            {pendingSyncCount > 0 && (
              <span className="absolute top-0.5 right-2 w-2 h-2 rounded-full bg-amber-400 ring-2 ring-slate-950 animate-ping" />
            )}
          </button>
        </div>

        {/* Sync Success Toast */}
        {showSyncSuccessToast && (
          <div className="fixed bottom-20 left-1/2 -translate-x-1/2 bg-emerald-900/95 border border-emerald-600 text-emerald-100 px-4 py-2 rounded-xl shadow-2xl flex items-center space-x-2 text-xs font-semibold z-50 animate-bounce">
            <CheckCircle2 className="w-4 h-4 text-emerald-300" />
            <span>{t.synced}</span>
          </div>
        )}

        {/* Install PWA Modal / Native Add to Home Screen Sheet */}
        {showInstallModal && (
          <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex items-end sm:items-center justify-center p-0 sm:p-4">
            <div className="bg-slate-900 border border-slate-800 rounded-t-3xl sm:rounded-2xl w-full max-w-md p-5 text-slate-100 shadow-2xl relative animate-in slide-in-from-bottom duration-200">
              <button
                onClick={() => setShowInstallModal(false)}
                className="absolute top-4 right-4 p-1 rounded-full text-slate-400 hover:text-white bg-slate-800"
              >
                <X className="w-4 h-4" />
              </button>

              <div className="flex items-center space-x-3 mb-3">
                <div className="w-12 h-12 rounded-2xl bg-gradient-to-br from-teal-500 to-emerald-600 flex items-center justify-center shadow-lg shadow-teal-900/50">
                  <Stethoscope className="w-6 h-6 text-white" />
                </div>
                <div>
                  <h3 className="text-base font-bold text-white">CareLocal Progressive Web App</h3>
                  <p className="text-xs text-teal-400 font-medium">100% Offline-First & Cross-Platform</p>
                </div>
              </div>

              <p className="text-xs text-slate-300 mb-4 leading-relaxed">
                Install CareLocal on your Android, iPhone, iPad, Mac, or Windows device for an instant native app experience with zero app store downloads and full offline emergency clinic discovery.
              </p>

              <div className="space-y-2.5 bg-slate-950/80 p-3.5 rounded-xl border border-slate-800 text-xs mb-4">
                <div className="flex items-start space-x-2">
                  <span className="w-5 h-5 rounded-full bg-teal-900/80 text-teal-300 font-bold flex items-center justify-center text-[11px] shrink-0">1</span>
                  <div>
                    <span className="font-semibold text-slate-200">On iOS (Safari):</span>
                    <p className="text-slate-400 text-[11px]">Tap the Share icon at the bottom and select <strong className="text-teal-300">&quot;Add to Home Screen&quot;</strong>.</p>
                  </div>
                </div>
                <div className="flex items-start space-x-2">
                  <span className="w-5 h-5 rounded-full bg-teal-900/80 text-teal-300 font-bold flex items-center justify-center text-[11px] shrink-0">2</span>
                  <div>
                    <span className="font-semibold text-slate-200">On Android (Chrome):</span>
                    <p className="text-slate-400 text-[11px]">Tap the three dots menu and tap <strong className="text-teal-300">&quot;Install app&quot;</strong> or &quot;Add to Home screen&quot;.</p>
                  </div>
                </div>
                <div className="flex items-start space-x-2">
                  <span className="w-5 h-5 rounded-full bg-teal-900/80 text-teal-300 font-bold flex items-center justify-center text-[11px] shrink-0">3</span>
                  <div>
                    <span className="font-semibold text-slate-200">On Desktop (Chrome/Edge):</span>
                    <p className="text-slate-400 text-[11px]">Click the Install icon in the URL address bar.</p>
                  </div>
                </div>
              </div>

              <div className="flex items-center space-x-2">
                <button
                  onClick={() => {
                    setShowInstallModal(false);
                    nativeFeedback.success();
                  }}
                  className="flex-1 bg-teal-600 hover:bg-teal-500 text-white font-bold py-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 shadow-lg shadow-teal-900/30"
                >
                  <CheckCircle2 className="w-4 h-4" />
                  <span>Got It, Continue to App</span>
                </button>
              </div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
};
