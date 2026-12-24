import React from 'react';
import { Ban, CalendarClock, CheckCircle2, CircleAlert, Clock3, Hourglass, Stethoscope, Ticket, UserX, type LucideIcon } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { toneClass, type Tone } from './styles';

// Every status has a word, an icon and a colour, so colour is never the only sign.
const STATUSES = {
  open: ['good', CheckCircle2],
  held: ['held', Hourglass],
  booked: ['info', Ticket],
  waiting: ['waiting', Clock3],
  in_progress: ['held', Stethoscope],
  done: ['good', CheckCircle2],
  no_show: ['plain', UserX],
  cancelled: ['bad', Ban],
  rescheduled: ['waiting', CalendarClock],
  pending: ['waiting', Clock3],
  approved: ['good', CheckCircle2],
  rejected: ['bad', CircleAlert],
  suspended: ['bad', Ban],
} satisfies Record<string, [Tone, LucideIcon]>;

export type Status = keyof typeof STATUSES;
export const ALL_STATUSES = Object.keys(STATUSES) as Status[];

export const StatusBadge: React.FC<{ status: Status }> = ({ status }) => {
  const { t } = useI18n();
  const [tone, Icon] = STATUSES[status];
  return (
    <span className={`inline-flex items-center gap-1 rounded-control border px-2 py-1 text-sm font-bold ${toneClass[tone]}`}>
      <Icon className="h-4 w-4 shrink-0" aria-hidden="true" />
      {t(`common.status.${status}`)}
    </span>
  );
};
