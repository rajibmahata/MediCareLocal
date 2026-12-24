import React from 'react';
import { useI18n } from '../i18n/useI18n';
import { StatusBadge, type Status } from './StatusBadge';

export interface SerialTicketData {
  token: number;
  serialNumber: string;
  status: Extract<Status, 'booked' | 'waiting' | 'in_progress' | 'done' | 'no_show' | 'cancelled' | 'rescheduled'>;
  patientName: string;
  doctorName: string;
  clinicName: string;
  date: string;
  time: string;
}

/** The number that a person shows at the desk. */
export const SerialTicket: React.FC<{ ticket: SerialTicketData }> = ({ ticket }) => {
  const { t, format } = useI18n();
  const isOver = ticket.status === 'cancelled' || ticket.status === 'rescheduled';
  return (
    <article className="overflow-hidden rounded-card border border-primary bg-clinical-white text-on-surface">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-dashed border-primary bg-surface-container-low p-4">
        <p className={`text-title font-extrabold text-primary ${isOver ? 'line-through' : ''}`}>
          {t('common.label.token', { number: format.number(ticket.token) })}
        </p>
        <StatusBadge status={ticket.status} />
      </div>
      <div className="space-y-1 p-4 text-base">
        <p className="text-lg font-bold break-words">{ticket.doctorName}</p>
        <p className="break-words text-on-surface-variant">{ticket.clinicName}</p>
        <p className="font-bold">{format.date(ticket.date)}, {format.time(ticket.time)}</p>
        <p className="break-words">{t('common.label.patient')} <strong>{ticket.patientName}</strong></p>
        <p className="text-sm text-on-surface-variant">{ticket.serialNumber}</p>
      </div>
    </article>
  );
};
