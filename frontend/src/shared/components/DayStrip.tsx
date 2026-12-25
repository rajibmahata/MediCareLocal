import React, { useEffect, useRef } from 'react';
import { useI18n } from '../i18n/useI18n';
import { focusRing } from './styles';

export interface DayChoice {
  /** "2026-12-24" */
  date: string;
  /** Empty when we do not know it yet. The day can be chosen then. */
  freeCount?: number;
  isClosed?: boolean;
}

interface DayStripProps {
  days: DayChoice[];
  chosen: string | null;
  onChoose: (date: string) => void;
}

export const DayStrip: React.FC<DayStripProps> = ({ days, chosen, onChoose }) => {
  const { t, format } = useI18n();
  const strip = useRef<HTMLDivElement>(null);
  // The chosen day can be further on than the screen is wide. Only the strip moves, not the page.
  useEffect(() => {
    const day = strip.current?.querySelector<HTMLElement>('[aria-pressed="true"]');
    if (day) strip.current!.scrollLeft += day.getBoundingClientRect().left - strip.current!.getBoundingClientRect().left - 4;
  }, []);
  return (
    <div ref={strip} role="group" aria-label={t('ui.days.label')} className="flex gap-2 overflow-x-auto p-1">
      {days.map((day) => {
        const isFree = !day.isClosed && day.freeCount !== 0;
        const isChosen = day.date === chosen;
        return (
          <button
            key={day.date}
            type="button"
            aria-pressed={isChosen}
            disabled={!isFree}
            onClick={() => onChoose(day.date)}
            className={`flex min-h-16 min-w-20 shrink-0 flex-col items-center justify-center rounded-control border px-3 py-2 text-sm disabled:border-outline-variant disabled:bg-surface-container-low disabled:text-on-surface-variant ${
              isChosen ? 'border-primary bg-primary text-on-primary' : 'border-outline bg-clinical-white text-on-surface hover:bg-surface-container-low'
            } ${focusRing}`}
          >
            <span>{format.weekday(day.date)}</span>
            <span className="text-base font-bold">{format.shortDate(day.date)}</span>
            {day.isClosed && <span>{t('ui.days.closed')}</span>}
            {!day.isClosed && day.freeCount !== undefined && (
              <span>{isFree ? t('ui.days.free', { count: format.number(day.freeCount) }) : t('ui.days.full')}</span>
            )}
          </button>
        );
      })}
    </div>
  );
};
