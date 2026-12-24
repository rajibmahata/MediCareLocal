import React from 'react';
import { useI18n } from '../i18n/useI18n';
import { Button } from './Button';
import { Sheet } from './Sheet';

interface ConfirmDialogProps {
  /** The question, such as "Cancel this booking?". */
  title: string;
  /** What will happen. */
  text?: string;
  /** What the button does, such as "Yes, cancel it", not "OK". */
  confirmLabel: string;
  cancelLabel?: string;
  isDanger?: boolean;
  isBusy?: boolean;
  error?: string | null;
  onConfirm: () => void;
  onCancel: () => void;
  children?: React.ReactNode;
}

/** Asks before something that cannot be undone. Render it to open it. */
export const ConfirmDialog: React.FC<ConfirmDialogProps> = ({
  title, text, confirmLabel, cancelLabel, isDanger, isBusy, error, onConfirm, onCancel, children,
}) => {
  const { t } = useI18n();
  return (
    <Sheet
      isAlert
      title={title}
      onClose={onCancel}
      footer={
        <>
          <Button variant="secondary" onClick={onCancel}>{cancelLabel ?? t('common.action.cancel')}</Button>
          <Button variant={isDanger ? 'danger' : 'primary'} isBusy={isBusy} onClick={onConfirm}>{confirmLabel}</Button>
        </>
      }
    >
      {text && <p>{text}</p>}
      {children}
      {error && <p role="alert" className="font-semibold text-status-error-text">{error}</p>}
    </Sheet>
  );
};
