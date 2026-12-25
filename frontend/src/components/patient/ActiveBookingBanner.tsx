import React from 'react';
import { ChevronRight, Ticket } from 'lucide-react';
import { useMyBookings } from '../../features/booking/hooks';
import { focusRing } from '../../shared/components/styles';
import { useI18n } from '../../shared/i18n/useI18n';

/** The next visit of a signed-in patient, above the search. */
export const ActiveBookingBanner: React.FC<{ onOpen: () => void }> = ({ onOpen }) => {
  const { t } = useI18n();
  const next = (useMyBookings().data ?? [])
    .map(({ booking }) => booking)
    .find((b) => b.status === 'waiting' || b.status === 'in_progress' || b.status === 'booked');
  if (!next) return null;
  return (
    <button type="button" onClick={onOpen} className={`mb-4 flex w-full items-center gap-3 rounded-card bg-primary p-4 text-left text-on-primary hover:bg-primary-hover ${focusRing}`}>
      <Ticket className="h-6 w-6 shrink-0" aria-hidden="true" />
      <span className="min-w-0 flex-1 break-words">
        <span className="block text-base font-bold">
          {t('patient.home.activeToken', { serial: next.serialNumber, token: next.queueToken })} · {t(`common.status.${next.status}`)}
        </span>
        <span className="block text-sm">{next.doctorName} · {next.clinicName}</span>
      </span>
      <ChevronRight className="h-5 w-5 shrink-0" aria-hidden="true" />
    </button>
  );
};
