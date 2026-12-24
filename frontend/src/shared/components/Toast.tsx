import React, { useEffect, useRef } from 'react';
import { CheckCircle2, CircleAlert, Info, X } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { focusRing, toneClass } from './styles';

interface ToastProps {
  text: string;
  tone?: 'good' | 'bad' | 'info';
  action?: { label: string; onPress: () => void };
  onClose: () => void;
  /** Milliseconds. An error, or a message with an action, stays until the person closes it. */
  closesAfter?: number;
}

const icons = { good: CheckCircle2, bad: CircleAlert, info: Info };

/** A short message about what just happened. The screen decides where it stands. */
export const Toast: React.FC<ToastProps> = ({ text, tone = 'good', action, onClose, closesAfter = 6000 }) => {
  const { t } = useI18n();
  const stays = tone === 'bad' || action !== undefined;
  const close = useRef(onClose);
  useEffect(() => {
    close.current = onClose;
  });
  useEffect(() => {
    if (stays) return;
    const timer = setTimeout(() => close.current(), closesAfter);
    return () => clearTimeout(timer);
  }, [text, stays, closesAfter]);

  const Icon = icons[tone];
  return (
    <div
      role={tone === 'bad' ? 'alert' : 'status'}
      className={`flex w-full max-w-md flex-wrap items-center gap-x-2 rounded-card border py-1 pl-3 text-base font-semibold shadow-lg ${toneClass[tone]}`}
    >
      <Icon className="h-5 w-5 shrink-0" aria-hidden="true" />
      <span className="min-w-0 flex-1 basis-40 py-2 break-words">{text}</span>
      {action && (
        <button type="button" onClick={action.onPress} className={`min-h-12 rounded-control px-3 font-bold underline ${focusRing}`}>
          {action.label}
        </button>
      )}
      <button type="button" onClick={onClose} aria-label={t('common.action.close')} className={`flex h-12 w-12 shrink-0 items-center justify-center rounded-control ${focusRing}`}>
        <X className="h-5 w-5" aria-hidden="true" />
      </button>
    </div>
  );
};
