import React from 'react';
import { ChevronRight, MapPin } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { RatingSummary } from './RatingSummary';
import { VerifiedMark } from './VerifiedMark';
import { card, focusRing } from './styles';

export interface ClinicCardData {
  name: string;
  area: string;
  isVerified: boolean;
  isOpenToday: boolean;
  distanceKm?: number;
  doctorCount: number;
  rating: number;
  reviewCount: number;
}

export const ClinicCard: React.FC<{ clinic: ClinicCardData; onOpen: () => void }> = ({ clinic, onOpen }) => {
  const { t, format } = useI18n();
  return (
    <article className={`${card} relative space-y-2 has-[button:hover]:border-primary`}>
      <h3 className="text-lg font-bold break-words">
        {/* The button covers the whole card, and a screen reader hears only the name. */}
        <button type="button" onClick={onOpen} className={`flex min-h-12 w-full items-center justify-between gap-2 rounded-control text-left after:absolute after:inset-0 ${focusRing}`}>
          <span className="min-w-0">{clinic.name}</span>
          <ChevronRight className="h-5 w-5 shrink-0 text-primary" aria-hidden="true" />
        </button>
      </h3>
      <VerifiedMark isVerified={clinic.isVerified} of="clinic" />
      <p className="flex flex-wrap items-center gap-x-2 text-base text-on-surface-variant">
        <MapPin className="h-4 w-4 shrink-0" aria-hidden="true" />
        <span className="min-w-0 break-words">{clinic.area}</span>
        {clinic.distanceKm !== undefined && <span>{t('ui.clinic.distance', { km: format.number(clinic.distanceKm, { maximumFractionDigits: 1 }) })}</span>}
      </p>
      <RatingSummary rating={clinic.rating} count={clinic.reviewCount} />
      <p className="text-base font-semibold">
        {clinic.isOpenToday ? t('ui.clinic.doctors', { count: format.number(clinic.doctorCount) }) : t('ui.clinic.closed')}
      </p>
    </article>
  );
};
