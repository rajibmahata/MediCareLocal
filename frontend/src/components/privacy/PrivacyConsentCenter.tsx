import React, { useState } from 'react';
import { 
  ArrowLeft, 
  Lock, 
  ShieldCheck, 
  Download, 
  Trash2, 
  CheckCircle2, 
  AlertCircle, 
  FileText, 
  Check, 
  RotateCw,
  UserRound
} from 'lucide-react';
import type { ConsentItem } from '../../features/account/data';
import { useConsents, useEraseData, useExportData, useSetConsent } from '../../features/account/hooks';
import { signOut } from '../../features/login/hooks';
import { nativeFeedback } from '../../services/nativeFeedback';
import type { SessionUser } from '../../shared/session/types';
import { APP_NAME, APP_SLUG } from '../../config';
import { downloadJson } from '../shared/downloadJson';
import { ConfirmDialog } from '../../shared/components/ConfirmDialog';
import { useI18n } from '../../shared/i18n/useI18n';
import { Loaded } from '../../shared/query/Loaded';

interface PrivacyConsentCenterProps {
  user: SessionUser | null;
  onSignIn: () => void;
  onBack: () => void;
}

export const PrivacyConsentCenter: React.FC<PrivacyConsentCenterProps> = ({
  user,
  onSignIn,
  onBack,
}) => {
  const { t, format } = useI18n();
  const consents = useConsents();
  const setConsent = useSetConsent();
  const exportData = useExportData();
  const eraseData = useEraseData();
  const [closing, setClosing] = useState<ConsentItem | null>(null);
  const [exportJson, setExportJson] = useState<string | null>(null);
  const [actionSuccessMsg, setActionSuccessMsg] = useState<string | null>(null);

  const showDone = (text: string) => {
    setActionSuccessMsg(text);
    setTimeout(() => setActionSuccessMsg(null), 4000);
  };

  const handleSet = ({ purpose, closesAccount }: ConsentItem, granted: boolean) => {
    nativeFeedback.tap();
    setConsent.mutate(
      { purpose, granted },
      {
        onSuccess: () => {
          showDone(granted ? t('privacy.center.granted') : t('privacy.center.withdrawn'));
          // The account is closed now, so the login ends as well.
          if (!granted && closesAccount) void signOut();
        },
      },
    );
  };

  const handleExportData = () => {
    nativeFeedback.tap();
    exportData.mutate(undefined, {
      onSuccess: (data) => {
        setExportJson(JSON.stringify(data, null, 2));
        downloadJson(`${APP_SLUG}-my-data.json`, data);
        nativeFeedback.success();
      },
    });
  };

  const [isErasing, setIsErasing] = useState(false);

  const handleEraseData = () => {
    setIsErasing(false);
    nativeFeedback.warning();
    eraseData.mutate(undefined, {
      onSuccess: (count) => showDone(t('privacy.center.erased', { count: format.number(count) })),
    });
  };

  return (
    <div className="space-y-4">
      {/* Header */}
      <div className="flex items-center justify-between">
        <button
          onClick={() => { onBack(); nativeFeedback.tap(); }}
          className="bg-slate-800 hover:bg-slate-700 text-slate-200 p-2 rounded-xl text-xs flex items-center space-x-1 transition-colors"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>{t('common.action.back')}</span>
        </button>

        <span className="text-xs font-bold text-teal-800 flex items-center space-x-1">
          <ShieldCheck className="w-4 h-4" />
          <span>{t('privacy.center.law')}</span>
        </span>
      </div>

      {/* Main Overview Card */}
      <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 shadow-xl space-y-3">
        <div className="flex items-center space-x-3">
          <div className="w-10 h-10 rounded-xl bg-teal-950 border border-teal-700 flex items-center justify-center text-teal-300 shrink-0">
            <Lock className="w-5 h-5" />
          </div>
          <div>
            <h2 className="text-sm font-extrabold text-white">{t('privacy.center.title')}</h2>
            <p className="text-[11px] text-teal-400 font-semibold">{t('privacy.center.about')}</p>
          </div>
        </div>

        <p className="text-xs text-slate-300 leading-relaxed bg-slate-900/60 p-3 rounded-xl border border-slate-800">
          {t('privacy.center.nameAndPromise', { app: APP_NAME, promise: t('privacy.center.promise') })}
        </p>
      </div>

      {actionSuccessMsg && (
        <div className="bg-emerald-950 border border-emerald-700 p-3 rounded-xl text-xs text-emerald-200 flex items-center space-x-2">
          <CheckCircle2 className="w-4 h-4 text-emerald-400" />
          <span>{actionSuccessMsg}</span>
        </div>
      )}

      {!user && (
        <div className="space-y-3 rounded-2xl border border-slate-300 bg-white p-4 text-center text-sm text-slate-800">
          <UserRound className="mx-auto h-8 w-8 text-slate-500" aria-hidden="true" />
          <p>{t('privacy.center.signInFirst')}</p>
          <button
            type="button"
            onClick={onSignIn}
            className="min-h-12 w-full rounded-xl bg-[#003d9b] font-bold text-white hover:bg-[#002f78] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]"
          >
            {t('auth.signIn.button')}
          </button>
        </div>
      )}

      {/* Purpose-Specific Consents List */}
      {user && <div className="space-y-2.5">
        <h3 className="text-xs font-bold text-slate-800 px-1">{t('privacy.center.consents')}</h3>

        <Loaded query={consents}>{(items) => items.map((c) => {
          const { isActive } = c;
          return (
            <div
              key={c.purpose}
              className="bg-slate-950 rounded-2xl border border-slate-800 p-3.5 space-y-2 shadow-md"
            >
              <div className="flex items-start justify-between">
                <div>
                  <h4 className="text-xs font-bold text-white font-mono">{c.title}</h4>
                  <p className="text-[10px] text-slate-400 font-mono">{t('privacy.center.version', { version: c.version })}</p>
                </div>

                <span
                  className={`text-[10px] font-bold px-2 py-0.5 rounded-full border ${
                    isActive
                      ? 'bg-emerald-950 text-emerald-300 border-emerald-700'
                      : 'bg-rose-950 text-rose-300 border-rose-800'
                  }`}
                >
                  {isActive ? t('privacy.center.active') : t('privacy.center.inactive')}
                </span>
              </div>

              <p className="text-[11px] text-slate-300">{c.text}</p>

              <div className="flex items-center justify-between pt-1 border-t border-slate-900 text-xs">
                <span className="text-[10px] text-slate-400">
                  {t('privacy.center.since', { date: format.date(c.grantedAt) })}
                </span>

                {isActive ? (
                  <button
                    disabled={setConsent.isPending}
                    onClick={() => (c.closesAccount ? setClosing(c) : handleSet(c, false))}
                    className="text-xs text-rose-400 hover:text-rose-300 font-semibold"
                  >
                    {t('privacy.center.withdraw')}
                  </button>
                ) : (
                  <button
                    disabled={setConsent.isPending}
                    onClick={() => handleSet(c, true)}
                    className="text-xs text-teal-400 hover:text-teal-300 font-semibold"
                  >
                    {t('privacy.center.regrant')}
                  </button>
                )}
              </div>
            </div>
          );
        })}</Loaded>
      </div>}

      {/* User Data Rights (Portability & Erasure) */}
      {user && <div className="bg-slate-950 rounded-2xl border border-slate-800 p-4 space-y-3 shadow-xl">
        <h3 className="text-xs font-bold text-slate-200">{t('privacy.center.rights')}</h3>

        <div className="grid grid-cols-2 gap-2 pt-1">
          <button
            onClick={handleExportData}
            className="bg-teal-600/20 hover:bg-teal-600/30 border border-teal-500/50 text-teal-300 font-bold p-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 transition-colors"
          >
            <Download className="w-4 h-4 text-teal-400" />
            <span>{t('common.action.downloadData')}</span>
          </button>

          <button
            onClick={() => setIsErasing(true)}
            className="bg-rose-950/40 hover:bg-rose-950/70 border border-rose-800 text-rose-300 font-bold p-2.5 rounded-xl text-xs flex items-center justify-center space-x-1.5 transition-colors"
          >
            <Trash2 className="w-4 h-4 text-rose-400" />
            <span>{t('privacy.center.erase')}</span>
          </button>
        </div>

        {exportJson && (
          <div className="bg-slate-900 p-3 rounded-xl border border-slate-800 text-[10px] font-mono text-slate-300 max-h-36 overflow-y-auto">
            <span className="text-teal-400 font-bold block mb-1">{t('privacy.center.exported')}</span>
            <pre className="whitespace-pre-wrap">{exportJson}</pre>
          </div>
        )}
      </div>}

      {closing && (
        <ConfirmDialog
          isDanger
          title={t('privacy.center.withdrawTitle')}
          text={closing.closesAccount ?? ''}
          confirmLabel={t('privacy.center.withdrawYes')}
          onConfirm={() => {
            setClosing(null);
            handleSet(closing, false);
          }}
          onCancel={() => setClosing(null)}
        />
      )}

      {isErasing && (
        <ConfirmDialog
          isDanger
          title={t('privacy.center.eraseTitle')}
          text={t('privacy.center.eraseText')}
          confirmLabel={t('privacy.center.eraseYes')}
          onConfirm={handleEraseData}
          onCancel={() => setIsErasing(false)}
        />
      )}
    </div>
  );
};
