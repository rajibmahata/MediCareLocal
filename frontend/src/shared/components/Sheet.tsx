import React, { useEffect, useId, useRef } from 'react';
import { X } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { focusRing } from './styles';

interface SheetProps {
  title: string;
  onClose: () => void;
  children: React.ReactNode;
  footer: React.ReactNode;
  /** A question that must be answered, such as "Cancel this booking?". */
  isAlert?: boolean;
}

/** A window over the screen. The browser keeps the keyboard inside it and Escape closes it. Render it to open it. */
export const Sheet: React.FC<SheetProps> = ({ title, onClose, children, footer, isAlert }) => {
  const { t } = useI18n();
  const ref = useRef<HTMLDialogElement>(null);
  const titleId = useId();

  useEffect(() => {
    const dialog = ref.current!;
    const opener = document.activeElement;
    if (!dialog.open) dialog.showModal();
    return () => {
      dialog.close();
      if (opener instanceof HTMLElement) opener.focus();
    };
  }, []);

  return (
    <dialog
      ref={ref}
      role={isAlert ? 'alertdialog' : undefined}
      aria-labelledby={titleId}
      onCancel={(e) => {
        e.preventDefault();
        onClose();
      }}
      className="m-auto max-h-[90dvh] w-[calc(100%-2rem)] max-w-md overflow-y-auto rounded-card border border-outline-variant bg-clinical-white p-4 text-left text-base text-on-surface backdrop:bg-on-surface/60"
    >
      <div className="flex items-start justify-between gap-2">
        <h2 id={titleId} className="min-w-0 pt-2 text-lg font-bold break-words">{title}</h2>
        <button
          type="button"
          onClick={onClose}
          aria-label={t('common.action.close')}
          className={`flex h-12 w-12 shrink-0 items-center justify-center rounded-control ${focusRing}`}
        >
          <X className="h-5 w-5" aria-hidden="true" />
        </button>
      </div>
      <div className="space-y-4 py-2">{children}</div>
      <div className="flex flex-wrap justify-end gap-2 pt-2">{footer}</div>
    </dialog>
  );
};
