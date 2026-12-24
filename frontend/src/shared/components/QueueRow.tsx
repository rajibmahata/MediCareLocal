import React from 'react';
import { LogIn, LogOut, Undo2, UserX } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { Button } from './Button';
import { StatusBadge } from './StatusBadge';

export type QueueAction = 'in' | 'out' | 'no_show' | 'undo';

export interface QueueRowData {
  token: number;
  patientName: string;
  time: string;
  status: 'booked' | 'waiting' | 'in_progress' | 'done' | 'no_show' | 'cancelled';
}

interface QueueRowProps {
  visit: QueueRowData;
  onAction: (action: QueueAction) => void;
  /** The action that is being saved. */
  busyAction?: QueueAction;
}

const icon = 'h-5 w-5 shrink-0';

export const QueueRow: React.FC<QueueRowProps> = ({ visit, onAction, busyAction }) => {
  const { t, format } = useI18n();
  const action = (id: QueueAction, label: string, Icon: typeof LogIn, variant: 'primary' | 'secondary' = 'secondary') => (
    <Button
      variant={variant}
      isBusy={busyAction === id}
      disabled={busyAction !== undefined}
      onClick={() => onAction(id)}
      icon={<Icon className={icon} aria-hidden="true" />}
    >
      {label}
    </Button>
  );
  return (
    <div
      role="group"
      aria-label={t('ui.queue.actions', { name: visit.patientName, token: format.number(visit.token) })}
      className="flex flex-wrap items-center gap-3 rounded-card border border-outline-variant bg-clinical-white p-3 text-on-surface"
    >
      <span className="min-w-12 text-center text-heading font-extrabold text-primary tabular-nums">{format.number(visit.token)}</span>
      <div className="min-w-0 flex-1 basis-40">
        <p className="text-base font-bold break-words">{visit.patientName}</p>
        <p className="text-sm text-on-surface-variant">{format.time(visit.time)}</p>
      </div>
      <StatusBadge status={visit.status} />
      <div className="flex flex-wrap gap-2">
        {(visit.status === 'booked' || visit.status === 'waiting') && (
          <>
            {action('in', t('ui.queue.in'), LogIn, 'primary')}
            {action('no_show', t('ui.queue.noShow'), UserX)}
          </>
        )}
        {visit.status === 'in_progress' && action('out', t('ui.queue.out'), LogOut, 'primary')}
        {(visit.status === 'done' || visit.status === 'no_show') && action('undo', t('ui.queue.undo'), Undo2)}
      </div>
    </div>
  );
};
