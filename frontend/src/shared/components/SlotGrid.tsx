import React from 'react';
import { Check } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { focusRing } from './styles';

export interface SlotChoice {
  id: string;
  startAt: string;
  /** The API gives only free times, so this is open when it is empty. */
  status?: 'open' | 'held' | 'booked';
}

const isOpen = ({ status = 'open' }: SlotChoice) => status === 'open';

interface SlotGridProps {
  slots: SlotChoice[];
  chosen: string | null;
  onChoose: (id: string) => void;
  /** Shown when the day has no free time. */
  nextFreeDate?: string;
}

export const SlotGrid: React.FC<SlotGridProps> = ({ slots, chosen, onChoose, nextFreeDate }) => {
  const { t, format } = useI18n();
  if (!slots.some(isOpen)) {
    return (
      <p className="rounded-card border border-outline-variant bg-clinical-white p-4 text-base text-on-surface">
        {t('ui.slots.none')} {nextFreeDate && <strong className="block">{t('ui.slots.noneNext', { date: format.date(nextFreeDate) })}</strong>}
      </p>
    );
  }
  return (
    <div role="group" aria-label={t('ui.slots.label')} className="grid grid-cols-[repeat(auto-fill,minmax(7rem,1fr))] gap-2">
      {slots.map((slot) => {
        const isChosen = slot.id === chosen;
        return (
          <button
            key={slot.id}
            type="button"
            aria-pressed={isChosen}
            disabled={!isOpen(slot)}
            onClick={() => onChoose(slot.id)}
            className={`flex min-h-14 flex-col items-center justify-center rounded-control border px-2 py-1 text-base font-bold disabled:border-outline-variant disabled:bg-surface-container-low disabled:font-normal disabled:text-on-surface-variant ${
              isChosen ? 'border-primary bg-primary text-on-primary' : 'border-outline bg-clinical-white text-on-surface hover:bg-surface-container-low'
            } ${focusRing}`}
          >
            <span>{format.timeOfDay(slot.startAt)}</span>
            {isChosen && (
              <span className="flex items-center gap-1 text-sm">
                <Check className="h-4 w-4" aria-hidden="true" />
                {t('ui.slots.chosen')}
              </span>
            )}
            {slot.status && !isOpen(slot) && <span className="text-sm">{t(`common.status.${slot.status}`)}</span>}
          </button>
        );
      })}
    </div>
  );
};
