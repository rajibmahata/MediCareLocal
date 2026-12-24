import React, { useState, useEffect } from 'react';
import { 
  X, 
  ArrowLeft,
  Database, 
  Wifi, 
  WifiOff, 
  RotateCw, 
  CheckCircle2, 
  AlertCircle, 
  Trash2, 
  HardDrive, 
  Layers, 
  Check, 
  Radio, 
  RefreshCw 
} from 'lucide-react';
import { SyncQueueItem } from '../../types';
import { DB_NAME, STORAGE_PREFIX, dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';
import { useI18n } from '../../shared/i18n/useI18n';

const STORES = ['clinics', 'doctors', 'bookings', 'reviews', 'consents', 'audit', 'pending'] as const;
type StoreName = (typeof STORES)[number];

interface OfflineDiagnosticsModalProps {
  onClose: () => void;
}

export const OfflineDiagnosticsModal: React.FC<OfflineDiagnosticsModalProps> = ({ onClose }) => {
  const { t, format } = useI18n();
  const [isOnline, setIsOnline] = useState<boolean>(navigator.onLine);
  const [syncQueue, setSyncQueue] = useState<SyncQueueItem[]>([]);
  const [isSyncing, setIsSyncing] = useState<boolean>(false);
  const [storeCounts, setStoreCounts] = useState<Partial<Record<StoreName, number>>>({});
  const [swStatus, setSwStatus] = useState<'checking' | 'active' | 'standby'>('checking');
  const [showResetConfirm, setShowResetConfirm] = useState<boolean>(false);

  useEffect(() => {
    loadDiagnosticsData();

    if ('serviceWorker' in navigator && navigator.serviceWorker.controller) {
      setSwStatus('active');
    } else {
      setSwStatus('standby');
    }

    const handleOnline = () => setIsOnline(true);
    const handleOffline = () => setIsOnline(false);

    window.addEventListener('online', handleOnline);
    window.addEventListener('offline', handleOffline);

    return () => {
      window.removeEventListener('online', handleOnline);
      window.removeEventListener('offline', handleOffline);
    };
  }, []);

  const loadDiagnosticsData = async () => {
    const [clinics, doctors, slots, bookings, reviews, consents, logs, queue] = await Promise.all([
      dbService.getClinics(),
      dbService.getDoctors(),
      dbService.getSlotsByDoctor('doc-001'),
      dbService.getBookings(),
      dbService.getReviewsByDoctor('doc-001', true),
      dbService.getConsentsBySubject('pat-001'),
      dbService.getAuditLogs(),
      dbService.getSyncQueue(),
    ]);

    setStoreCounts({
      clinics: clinics.length,
      doctors: doctors.length,
      bookings: bookings.length,
      reviews: reviews.length,
      consents: consents.length,
      audit: logs.length,
      pending: queue.filter((i) => i.status === 'pending').length,
    });

    setSyncQueue(queue);
  };

  const handleManualSync = async () => {
    nativeFeedback.tap();
    setIsSyncing(true);
    await dbService.processSyncQueue();
    setIsSyncing(false);
    nativeFeedback.syncComplete();
    loadDiagnosticsData();
  };

  const executeResetData = () => {
    Object.keys(localStorage)
      .filter((key) => key.startsWith(STORAGE_PREFIX))
      .forEach((key) => localStorage.removeItem(key));
    if (window.indexedDB) {
      window.indexedDB.deleteDatabase(DB_NAME);
    }
    window.location.reload();
  };

  return (
    <div className="w-full max-w-3xl mx-auto space-y-4 pb-12 animate-in fade-in-50 duration-200">
      {/* Top Header */}
      <div className="flex items-center justify-between bg-white border border-[#c3c6d6]/60 rounded-2xl px-4 py-3 shadow-xs">
        <button
          onClick={() => {
            onClose();
            nativeFeedback.tap();
          }}
          className="flex items-center space-x-2 text-slate-700 hover:text-[#003d9b] font-bold text-xs transition-colors cursor-pointer"
        >
          <ArrowLeft className="w-4 h-4 text-[#003d9b]" />
          <span>{t('common.action.back')}</span>
        </button>

        <h2 className="text-sm font-extrabold text-[#0b1c30]">
          {t('demo.storage.title')}
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
          {t('demo.storage.badge')}
        </span>
      </div>

      <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 text-[#0b1c30] shadow-xs space-y-5">
        {/* Network & Service Worker Status */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs">
          <div className="bg-slate-50 p-3.5 rounded-2xl border border-slate-200 space-y-1">
            <span className="text-[10px] text-slate-600 uppercase font-mono font-bold">{t('demo.storage.connection')}</span>
            <div className="flex items-center space-x-2">
              {isOnline ? (
                <>
                  <Wifi className="w-4 h-4 text-emerald-700" />
                  <span className="font-bold text-emerald-800">{t('demo.storage.online')}</span>
                </>
              ) : (
                <>
                  <WifiOff className="w-4 h-4 text-amber-800" />
                  <span className="font-bold text-amber-800">{t('demo.storage.offline')}</span>
                </>
              )}
            </div>
          </div>

          <div className="bg-slate-50 p-3.5 rounded-2xl border border-slate-200 space-y-1">
            <span className="text-[10px] text-slate-600 uppercase font-mono font-bold">{t('demo.storage.copy')}</span>
            <p className="font-bold text-[#003d9b] text-xs truncate">{t(`demo.storage.${swStatus}`)}</p>
          </div>
        </div>

        {/* Local Stores Record Count */}
        <div className="space-y-2">
          <span className="text-xs font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
            <HardDrive className="w-4 h-4 text-[#003d9b]" />
            <span>{t('demo.storage.saved')}</span>
          </span>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-2 text-xs">
            {STORES.map((storeName) => (
              <div key={storeName} className="bg-slate-50 p-3 rounded-xl border border-slate-200">
                <span className="text-[11px] text-slate-600 block truncate">{t(`demo.storage.${storeName}`)}</span>
                <span className="text-base font-extrabold text-[#003d9b] font-mono">{format.number(storeCounts[storeName] ?? 0)}</span>
              </div>
            ))}
          </div>
        </div>

        {/* Sync Queue Table */}
        <div className="space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
              <Layers className="w-4 h-4 text-[#003d9b]" />
              <span>{t('demo.storage.outbox', { count: format.number(syncQueue.length) })}</span>
            </span>

            <button
              onClick={handleManualSync}
              disabled={isSyncing}
              className="bg-[#003d9b] hover:bg-[#002d73] text-white text-xs font-bold px-3 py-1.5 rounded-xl flex items-center space-x-1.5 shadow-xs cursor-pointer"
            >
              <RefreshCw className={`w-3.5 h-3.5 ${isSyncing ? 'animate-spin' : ''}`} />
              <span>{isSyncing ? t('demo.storage.sending') : t('demo.storage.send')}</span>
            </button>
          </div>

          <div className="bg-slate-50 rounded-2xl border border-slate-200 overflow-hidden max-h-48 overflow-y-auto">
            {syncQueue.length === 0 ? (
              <div className="p-6 text-center text-xs text-slate-600 flex flex-col items-center justify-center space-y-1">
                <CheckCircle2 className="w-5 h-5 text-emerald-700" />
                <p className="font-semibold">{t('demo.storage.outboxEmpty')}</p>
              </div>
            ) : (
              <div className="divide-y divide-slate-200 text-xs">
                {syncQueue.map((item) => (
                  <div key={item.id} className="p-3 flex items-center justify-between">
                    <div>
                      <span className="font-mono text-[11px] text-[#003d9b] uppercase font-bold">{item.action}</span>
                      <p className="text-[10px] text-slate-600">{item.id}</p>
                    </div>
                    <span className={`text-[10px] font-bold px-2 py-0.5 rounded-full ${
                      item.status === 'synced' ? 'bg-emerald-50 text-emerald-700' : 'bg-amber-50 text-amber-700'
                    }`}>{t(`common.status.${item.status}`)}</span>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>

        {/* Database Reset Action */}
        <div className="pt-2 border-t border-slate-200 flex flex-col sm:flex-row items-center justify-between gap-3">
          <p className="text-xs text-slate-600">
            {t('demo.storage.about')}
          </p>

          {showResetConfirm ? (
            <div className="flex items-center space-x-2">
              <span className="text-xs text-rose-700 font-bold">{t('common.label.areYouSure')}</span>
              <button
                onClick={executeResetData}
                className="bg-rose-600 hover:bg-rose-700 text-white font-bold px-3 py-1.5 rounded-xl text-xs cursor-pointer"
              >
                {t('demo.storage.resetYes')}
              </button>
              <button
                onClick={() => setShowResetConfirm(false)}
                className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold px-3 py-1.5 rounded-xl text-xs cursor-pointer"
              >
                {t('common.action.cancel')}
              </button>
            </div>
          ) : (
            <button
              onClick={() => setShowResetConfirm(true)}
              className="bg-rose-50 hover:bg-rose-100 text-rose-700 border border-rose-200 font-bold px-3 py-1.5 rounded-xl text-xs flex items-center space-x-1.5 cursor-pointer"
            >
              <Trash2 className="w-3.5 h-3.5" />
              <span>{t('demo.storage.reset')}</span>
            </button>
          )}
        </div>
      </div>
    </div>
  );
};
