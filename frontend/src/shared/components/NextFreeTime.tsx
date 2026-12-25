import React from 'react';
import { CalendarClock } from 'lucide-react';
import { addDays, indiaDay } from '../day';
import { useI18n } from '../i18n/useI18n';

/** When the next free time is, in words, or that there is none. */
export const NextFreeTime: React.FC<{ at: string | null | undefined }> = ({ at }) => {
  const { t, format } = useI18n();
  const dayName = (moment: string) => {
    const day = indiaDay(moment);
    if (day === indiaDay()) return t('common.label.today');
    return day === addDays(indiaDay(), 1) ? t('common.label.tomorrow') : `${format.weekday(day)}, ${format.shortDate(day)}`;
  };
  return (
    <p className="flex items-center gap-2 text-base">
      <CalendarClock className="h-5 w-5 shrink-0 text-primary" aria-hidden="true" />
      {at ? t('ui.clinic.nextFree', { time: `${dayName(at)}, ${format.timeOfDay(at)}` }) : t('ui.clinic.noFree')}
    </p>
  );
};
