import React, { useState, useEffect } from 'react';
import { 
  X, 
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
import { dbService } from '../../services/db';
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

  useEffect(() => {
    loadDiagnosticsData();

    if ('serviceWorker' in navigator && navigator.serviceWorker.controller) {
      setSwStatus('Active & Controlling Shell (Cache-First)');
    } else {
      setSwStatus('Registered & Standby');
    }
  }, []);

  const loadDiagnosticsData = async () => {
    const [clinics, doctors, slots, bookings, reviews, consents, logs, queue] = await Promise.all([
      dbService.getClinics(),
      dbService.getDoctors(),
      dbService.getSlotsByDoctor('doc-001'),
      dbService.getBookings(),
      dbService.getReviewsByDoctor('doc-001', true),
      dbService.getConsentsBySubject('pat-default'),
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

  const handleResetData = () => {
    if (!confirm('Reset local IndexedDB cache and reload seed data?')) return;
    localStorage.clear();
    if (window.indexedDB) {
      window.indexedDB.deleteDatabase('CareLocal_DB_v1');
    }
    window.location.reload();
  };

  return (
    <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex items-center justify-center p-3 sm:p-4 overflow-y-auto">
      <div className="bg-slate-900 border border-slate-800 rounded-3xl w-full max-w-lg p-5 text-slate-100 shadow-2xl relative my-auto space-y-4">
        {/* Header */}
        <div className="flex items-center justify-between border-b border-slate-800 pb-3">
          <div className="flex items-center space-x-2.5">
            <div className="w-9 h-9 rounded-xl bg-teal-950 border border-teal-700 flex items-center justify-center text-teal-300">
              <Database className="w-5 h-5" />
            </div>
            <div>
              <h3 className="text-sm font-extrabold text-white">PWA Offline Engine &amp; Storage Inspector</h3>
              <p className="text-[11px] text-slate-400">IndexedDB Client Cache &amp; Background Sync Queue</p>
            </div>
          </div>

          <button
            onClick={onClose}
            className="p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800 transition-colors"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Network & Service Worker Status */}
        <div className="grid grid-cols-2 gap-2 text-xs">
          <div className="bg-slate-950 p-3 rounded-2xl border border-slate-800 space-y-1">
            <span className="text-[10px] text-slate-400 uppercase font-mono">CONNECTION STATE</span>
            <div className="flex items-center space-x-1.5">
              {isOnline ? (
                <>
                  <Wifi className="w-4 h-4 text-emerald-400" />
                  <span className="font-bold text-emerald-300">Online (Cloud Gateway Active)</span>
                </>
              ) : (
                <>
                  <WifiOff className="w-4 h-4 text-amber-400" />
                  <span className="font-bold text-amber-300">Offline Mode Active</span>
                </>
              )}
            </div>
          </div>

          <div className="bg-slate-950 p-3 rounded-2xl border border-slate-800 space-y-1">
            <span className="text-[10px] text-slate-400 uppercase font-mono">SERVICE WORKER CACHE</span>
            <p className="font-bold text-teal-300 text-[11px] truncate">{swStatus}</p>
          </div>
        </div>

        {/* IndexedDB Object Store Breakdown */}
        <div className="bg-slate-950 p-3.5 rounded-2xl border border-slate-800 space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-xs font-bold text-slate-200 flex items-center space-x-1.5">
              <HardDrive className="w-3.5 h-3.5 text-teal-400" />
              <span>Local IndexedDB Database Metrics</span>
            </span>
            <span className="text-[10px] font-mono text-teal-400">CareLocal_DB_v1</span>
          </div>

          <div className="grid grid-cols-3 sm:grid-cols-4 gap-1.5 text-center">
            {Object.entries(storeCounts).map(([store, count]) => (
              <div key={store} className="bg-slate-900/90 p-2 rounded-xl border border-slate-800">
                <span className="text-[10px] text-slate-400 block">{store}</span>
                <span className="text-xs font-bold text-white font-mono">{count}</span>
              </div>
            ))}
          </div>
        </div>

        {/* Pending Sync Queue Items List */}
        <div className="bg-slate-950 p-3.5 rounded-2xl border border-slate-800 space-y-2.5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-bold text-slate-200 flex items-center space-x-1.5">
              <RotateCw className={`w-3.5 h-3.5 text-amber-400 ${isSyncing ? 'animate-spin' : ''}`} />
              <span>Offline Mutation Sync Queue ({syncQueue.length})</span>
            </span>

            <button
              onClick={handleManualSync}
              disabled={isSyncing}
              className="bg-amber-500 hover:bg-amber-400 disabled:opacity-50 text-slate-950 text-xs font-bold px-2.5 py-1 rounded-lg flex items-center space-x-1"
            >
              <span>{isSyncing ? 'Syncing...' : 'Process Queue'}</span>
            </button>
          </div>

          {syncQueue.length === 0 ? (
            <p className="text-xs text-slate-500 italic text-center py-2">
              Sync queue is empty. All local actions are synchronized.
            </p>
          ) : (
            <div className="space-y-1.5 max-h-36 overflow-y-auto pr-1">
              {syncQueue.map((item) => (
                <div
                  key={item.id}
                  className="bg-slate-900 border border-slate-800 rounded-xl p-2 text-[11px] flex items-center justify-between"
                >
                  <div>
                    <span className="font-bold text-white font-mono">{item.action}</span>
                    <p className="text-[10px] text-slate-400 font-mono">{item.id}</p>
                  </div>

                  <span
                    className={`text-[10px] font-bold px-2 py-0.5 rounded uppercase ${
                      item.status === 'synced'
                        ? 'bg-emerald-950 text-emerald-300 border border-emerald-800'
                        : 'bg-amber-950 text-amber-300 border border-amber-800 animate-pulse'
                    }`}
                  >
                    {item.status}
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>

        {/* Footer Actions */}
        <div className="flex items-center justify-between pt-1 text-xs">
          <button
            onClick={handleResetData}
            className="text-rose-400 hover:text-rose-300 font-semibold flex items-center space-x-1"
          >
            <Trash2 className="w-3.5 h-3.5" />
            <span>Reset Local Database</span>
          </button>

          <button
            onClick={onClose}
            className="bg-teal-600 hover:bg-teal-500 text-white font-bold px-4 py-2 rounded-xl"
          >
            Done
          </button>
        </div>
      </div>
    </div>
  );
};
