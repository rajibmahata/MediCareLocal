import React, { useState, useEffect } from 'react';
import { 
  X, 
  Bell, 
  MessageSquare, 
  Smartphone, 
  Mail, 
  CheckCheck, 
  Clock, 
  Trash2, 
  CheckCircle2, 
  AlertCircle,
  ExternalLink
} from 'lucide-react';
import { notificationService, NotificationMessage, NotificationChannel } from '../../services/notificationService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { useI18n } from '../../shared/i18n/useI18n';

interface NotificationDrawerProps {
  isOpen: boolean;
  onClose: () => void;
}

export const NotificationDrawer: React.FC<NotificationDrawerProps> = ({
  isOpen,
  onClose,
}) => {
  const { t, format } = useI18n();
  const [messages, setMessages] = useState<NotificationMessage[]>([]);
  const [filterChannel, setFilterChannel] = useState<'ALL' | NotificationChannel>('ALL');

  useEffect(() => {
    const unsub = notificationService.subscribe((list) => {
      setMessages(list);
    });
    return () => unsub();
  }, []);

  if (!isOpen) return null;

  const handleMarkAllRead = () => {
    nativeFeedback.tap();
    notificationService.markAllAsRead();
  };

  const handleClear = () => {
    nativeFeedback.tap();
    notificationService.clearHistory();
  };

  const filteredMessages = filterChannel === 'ALL'
    ? messages
    : messages.filter((m) => m.activeChannel === filterChannel);

  return (
    <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex justify-end animate-in fade-in duration-200">
      <div className="bg-slate-900 border-l border-slate-800 w-full max-w-md h-full flex flex-col shadow-2xl animate-in slide-in-from-right duration-300">
        {/* Drawer Header */}
        <div className="p-4 border-b border-slate-800 flex items-center justify-between bg-slate-950/80">
          <div className="flex items-center space-x-2.5">
            <div className="w-8 h-8 rounded-xl bg-teal-950 text-teal-300 border border-teal-700 flex items-center justify-center">
              <Bell className="w-4 h-4" />
            </div>
            <div>
              <h3 className="text-sm font-extrabold text-white">{t('app.messages.title')}</h3>
              <p className="text-[11px] text-teal-400">{t('app.messages.about')}</p>
            </div>
          </div>

          <button
            type="button"
            aria-label={t('common.action.close')}
            onClick={onClose}
            className="p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800 transition-colors"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Action Controls & Channel Filter */}
        <div className="p-3 border-b border-slate-800/80 bg-slate-950/40 flex items-center justify-between gap-2">
          <div className="flex items-center space-x-1 overflow-x-auto text-[10px] font-semibold">
            {(['ALL', 'WHATSAPP', 'SMS', 'EMAIL'] as const).map((ch) => (
              <button
                key={ch}
                onClick={() => { setFilterChannel(ch); nativeFeedback.tap(); }}
                className={`px-2.5 py-1 rounded-lg border transition-all ${
                  filterChannel === ch
                    ? 'bg-teal-700 text-white border-teal-500 font-bold'
                    : 'bg-slate-800 text-slate-400 border-slate-700 hover:text-slate-200'
                }`}
              >{t(`app.messages.channel${ch}`)}</button>
            ))}
          </div>

          <div className="flex items-center space-x-1 shrink-0">
            <button
              onClick={handleMarkAllRead}
              className="text-[10px] text-teal-400 hover:text-teal-300 font-semibold px-2 py-1 bg-teal-950/60 rounded border border-teal-800/60"
            >
              {t('app.messages.markRead')}
            </button>
            <button
              onClick={handleClear}
              className="p-1 text-slate-300 hover:text-rose-300"
              title={t('app.messages.clear')}
            >
              <Trash2 className="w-3.5 h-3.5" />
            </button>
          </div>
        </div>

        {/* Message Feed */}
        <div className="flex-1 overflow-y-auto p-3 space-y-2.5">
          {filteredMessages.length === 0 ? (
            <div className="text-center py-16 space-y-2 text-slate-400">
              <Bell className="w-8 h-8 mx-auto text-slate-400" />
              <p className="text-xs">{t('app.messages.empty')}</p>
              <p className="text-[11px] text-slate-400">
                {t('app.messages.emptyHelp')}
              </p>
            </div>
          ) : (
            filteredMessages.map((msg) => (
              <div
                key={msg.id}
                onClick={() => {
                  notificationService.markAsRead(msg.id);
                  nativeFeedback.tap();
                }}
                className={`bg-slate-950 rounded-2xl border p-3.5 space-y-2 cursor-pointer transition-all ${
                  msg.status !== 'read'
                    ? 'border-teal-600/70 shadow-lg shadow-teal-950/40 ring-1 ring-teal-500/20'
                    : 'border-slate-800 opacity-80'
                }`}
              >
                <div className="flex items-start justify-between">
                  <div className="flex items-center space-x-1.5">
                    {msg.activeChannel === 'WHATSAPP' && (
                      <span className="bg-emerald-950 text-emerald-300 text-[10px] font-bold px-2 py-0.5 rounded-md border border-emerald-700 flex items-center space-x-1">
                        <MessageSquare className="w-3 h-3" />
                        <span>{t('app.messages.channelWHATSAPP')}</span>
                      </span>
                    )}
                    {msg.activeChannel === 'SMS' && (
                      <span className="bg-amber-950 text-amber-300 text-[10px] font-bold px-2 py-0.5 rounded-md border border-amber-700 flex items-center space-x-1">
                        <Smartphone className="w-3 h-3" />
                        <span>{t('app.messages.channelSMS')}</span>
                      </span>
                    )}
                    {msg.activeChannel === 'EMAIL' && (
                      <span className="bg-indigo-950 text-indigo-300 text-[10px] font-bold px-2 py-0.5 rounded-md border border-indigo-700 flex items-center space-x-1">
                        <Mail className="w-3 h-3" />
                        <span>{t('app.messages.channelEMAIL')}</span>
                      </span>
                    )}

                    <span className="text-[10px] font-mono text-slate-400">
                      {format.clock(msg.timestamp)}
                    </span>
                  </div>

                  <span className={`text-[10px] font-bold uppercase ${
                    msg.status === 'read'
                      ? 'text-teal-400'
                      : msg.status === 'delivered'
                      ? 'text-emerald-400'
                      : 'text-amber-400'
                  }`}>{t(`common.status.${msg.status}`)}</span>
                </div>

                <div>
                  <h4 className="text-xs font-bold text-slate-100">{msg.title}</h4>
                  <p className="text-xs text-slate-300 mt-1 leading-relaxed">{msg.body}</p>
                </div>

                <div className="flex items-center justify-between text-[10px] text-slate-400 pt-1 border-t border-slate-900 font-mono">
                  <span>{t('app.messages.to', { name: msg.recipientName, phone: msg.recipientPhone })}</span>
                  {msg.status === 'read' && <CheckCheck className="w-3.5 h-3.5 text-teal-400" />}
                </div>
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
};
