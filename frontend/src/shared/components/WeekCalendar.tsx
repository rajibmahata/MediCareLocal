import React from 'react';
import { ChevronLeft, ChevronRight } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { focusRing } from './styles';

export interface CalendarSession {
  id: string;
  /** "2026-12-24" */
  date: string;
  startTime: string;
  endTime: string;
  place: string;
  bookedCount: number;
}

interface WeekCalendarProps {
  /** The first day of the week, "2026-12-21". */
  weekStart: string;
  sessions: CalendarSession[];
  onWeekChange: (weekStart: string) => void;
  onOpen: (id: string) => void;
}

const addDays = (date: string, days: number) => {
  const day = new Date(`${date}T00:00:00Z`);
  day.setUTCDate(day.getUTCDate() + days);
  return day.toISOString().slice(0, 10);
};
const arrow = `flex h-12 w-12 shrink-0 items-center justify-center rounded-control border border-outline bg-clinical-white text-primary ${focusRing}`;

/** Seven days, one under the other on a phone and side by side on a wide screen. */
export const WeekCalendar: React.FC<WeekCalendarProps> = ({ weekStart, sessions, onWeekChange, onOpen }) => {
  const { t, format } = useI18n();
  const days = Array.from({ length: 7 }, (_, i) => addDays(weekStart, i));
  const title = t('ui.calendar.label', { start: format.shortDate(days[0]), end: format.shortDate(days[6]) });
  return (
    <section aria-label={title} className="text-on-surface">
      <div className="mb-2 flex items-center justify-between gap-2">
        <button type="button" onClick={() => onWeekChange(addDays(weekStart, -7))} aria-label={t('ui.calendar.previous')} className={arrow}>
          <ChevronLeft className="h-5 w-5" aria-hidden="true" />
        </button>
        <p aria-live="polite" className="text-center text-base font-bold">{title}</p>
        <button type="button" onClick={() => onWeekChange(addDays(weekStart, 7))} aria-label={t('ui.calendar.next')} className={arrow}>
          <ChevronRight className="h-5 w-5" aria-hidden="true" />
        </button>
      </div>
      <ol className="grid gap-2 lg:grid-cols-7">
        {days.map((date) => {
          const ofDay = sessions.filter((session) => session.date === date);
          return (
            <li key={date} className="min-w-0 rounded-card border border-outline-variant bg-clinical-white p-2">
              <p className="text-sm font-bold">{format.weekday(date)}, {format.shortDate(date)}</p>
              {ofDay.length === 0 && <p className="text-sm text-on-surface-variant">{t('ui.calendar.empty')}</p>}
              {ofDay.map((session) => (
                <button
                  key={session.id}
                  type="button"
                  onClick={() => onOpen(session.id)}
                  className={`mt-2 block min-h-12 w-full rounded-control border border-primary bg-surface-container-low p-2 text-left text-sm hover:bg-surface-container ${focusRing}`}
                >
                  <strong className="block">{format.time(session.startTime)} – {format.time(session.endTime)}</strong>
                  <span className="block break-words">{session.place}</span>
                  <span className="block">{t('ui.calendar.bookings', { count: format.number(session.bookedCount) })}</span>
                </button>
              ))}
            </li>
          );
        })}
      </ol>
    </section>
  );
};
