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

interface OfflineDiagnosticsModalProps {
  onClose: () => void;
}

export const OfflineDiagnosticsModal: React.FC<OfflineDiagnosticsModalProps> = ({ onClose }) => {
  const [isOnline, setIsOnline] = useState<boolean>(navigator.onLine);
  const [syncQueue, setSyncQueue] = useState<SyncQueueItem[]>([]);
  const [isSyncing, setIsSyncing] = useState<boolean>(false);
  const [storeCounts, setStoreCounts] = useState<Record<string, number>>({});
  const [swStatus, setSwStatus] = useState<string>('Checking...');
  const [showResetConfirm, setShowResetConfirm] = useState<boolean>(false);

  useEffect(() => {
    loadDiagnosticsData();

    if ('serviceWorker' in navigator && navigator.serviceWorker.controller) {
      setSwStatus('Active & Controlling Shell (Cache-First)');
    } else {
      setSwStatus('Registered & Standby');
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
      Clinics: clinics.length,
      Doctors: doctors.length,
      Appointments: bookings.length,
      Reviews: reviews.length,
      Consents: consents.length,
      AuditLogs: logs.length,
      PendingSync: queue.filter((i) => i.status === 'pending').length,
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
          <span>Back</span>
        </button>

        <h2 className="text-sm font-extrabold text-[#0b1c30]">
          PWA Offline Engine &amp; Storage Inspector
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
          IndexedDB Active
        </span>
      </div>

      <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 text-[#0b1c30] shadow-xs space-y-5">
        {/* Network & Service Worker Status */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs">
          <div className="bg-slate-50 p-3.5 rounded-2xl border border-slate-200 space-y-1">
            <span className="text-[10px] text-slate-400 uppercase font-mono font-bold">CONNECTION STATE</span>
            <div className="flex items-center space-x-2">
              {isOnline ? (
                <>
                  <Wifi className="w-4 h-4 text-emerald-600" />
                  <span className="font-bold text-emerald-800">Online (Cloud Gateway Active)</span>
                </>
              ) : (
                <>
                  <WifiOff className="w-4 h-4 text-amber-600" />
                  <span className="font-bold text-amber-800">Offline Mode Active</span>
                </>
              )}
            </div>
          </div>

          <div className="bg-slate-50 p-3.5 rounded-2xl border border-slate-200 space-y-1">
            <span className="text-[10px] text-slate-400 uppercase font-mono font-bold">SERVICE WORKER CACHE</span>
            <p className="font-bold text-[#003d9b] text-xs truncate">{swStatus}</p>
          </div>
        </div>

        {/* Local Stores Record Count */}
        <div className="space-y-2">
          <span className="text-xs font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
            <HardDrive className="w-4 h-4 text-[#003d9b]" />
            <span>IndexedDB Object Stores (Schema v1)</span>
          </span>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-2 text-xs">
            {Object.entries(storeCounts).map(([storeName, count]) => (
              <div key={storeName} className="bg-slate-50 p-3 rounded-xl border border-slate-200">
                <span className="text-[11px] text-slate-500 block truncate">{storeName}</span>
                <span className="text-base font-extrabold text-[#003d9b] font-mono">{count}</span>
              </div>
            ))}
          </div>
        </div>

        {/* Sync Queue Table */}
        <div className="space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs font-extrabold text-[#0b1c30] flex items-center space-x-1.5">
              <Layers className="w-4 h-4 text-[#003d9b]" />
              <span>Background Outbox Queue ({syncQueue.length})</span>
            </span>

            <button
              onClick={handleManualSync}
              disabled={isSyncing}
              className="bg-[#003d9b] hover:bg-[#002d73] text-white text-xs font-bold px-3 py-1.5 rounded-xl flex items-center space-x-1.5 shadow-xs cursor-pointer"
            >
              <RefreshCw className={`w-3.5 h-3.5 ${isSyncing ? 'animate-spin' : ''}`} />
              <span>{isSyncing ? 'Syncing...' : 'Force Sync'}</span>
            </button>
          </div>

          <div className="bg-slate-50 rounded-2xl border border-slate-200 overflow-hidden max-h-48 overflow-y-auto">
            {syncQueue.length === 0 ? (
              <div className="p-6 text-center text-xs text-slate-500 flex flex-col items-center justify-center space-y-1">
                <CheckCircle2 className="w-5 h-5 text-emerald-600" />
                <p className="font-semibold">Outbox is clear. All transactions synced.</p>
              </div>
            ) : (
              <div className="divide-y divide-slate-200 text-xs">
                {syncQueue.map((item) => (
                  <div key={item.id} className="p-3 flex items-center justify-between">
                    <div>
                      <span className="font-mono text-[11px] text-[#003d9b] uppercase font-bold">{item.action}</span>
                      <p className="text-[10px] text-slate-500">{item.id}</p>
                    </div>
                    <span className={`text-[10px] font-bold px-2 py-0.5 rounded-full ${
                      item.status === 'synced' ? 'bg-emerald-50 text-emerald-700' : 'bg-amber-50 text-amber-700'
                    }`}>
                      {item.status}
                    </span>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>

        {/* Database Reset Action */}
        <div className="pt-2 border-t border-slate-200 flex flex-col sm:flex-row items-center justify-between gap-3">
          <p className="text-xs text-slate-500">
            Storage Engine complies with offline-first PWA requirements.
          </p>

          {showResetConfirm ? (
            <div className="flex items-center space-x-2">
              <span className="text-xs text-rose-600 font-bold">Are you sure?</span>
              <button
                onClick={executeResetData}
                className="bg-rose-600 hover:bg-rose-700 text-white font-bold px-3 py-1.5 rounded-xl text-xs cursor-pointer"
              >
                Yes, Reset All
              </button>
              <button
                onClick={() => setShowResetConfirm(false)}
                className="bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold px-3 py-1.5 rounded-xl text-xs cursor-pointer"
              >
                Cancel
              </button>
            </div>
          ) : (
            <button
              onClick={() => setShowResetConfirm(true)}
              className="bg-rose-50 hover:bg-rose-100 text-rose-700 border border-rose-200 font-bold px-3 py-1.5 rounded-xl text-xs flex items-center space-x-1.5 cursor-pointer"
            >
              <Trash2 className="w-3.5 h-3.5" />
              <span>Purge &amp; Re-seed IndexedDB</span>
            </button>
          )}
        </div>
      </div>
    </div>
  );
};
