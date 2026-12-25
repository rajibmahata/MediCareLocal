import React from 'react';
import { ChevronRight, MapPin } from 'lucide-react';
import type { Schemas } from '../api/client';
import { localText } from '../i18n/localText';
import { useI18n } from '../i18n/useI18n';
import { NextFreeTime } from './NextFreeTime';
import { VerifiedMark } from './VerifiedMark';
import { card, focusRing } from './styles';

export type ClinicCardData = Omit<Schemas['ClinicCard'], 'id' | 'slug'>;

/** A clinic in a list. The API lists only clinics that we have checked. */
export const ClinicCard: React.FC<{ clinic: ClinicCardData; onOpen: () => void }> = ({ clinic, onOpen }) => {
  const { t, format, language } = useI18n();
  const specialties = clinic.specialties ?? [];
  return (
    <article className={`${card} relative space-y-2 has-[button:hover]:border-primary`}>
      <h3 className="text-lg font-bold break-words">
        {/* The button covers the whole card, and a screen reader hears only the name. */}
        <button type="button" onClick={onOpen} className={`flex min-h-12 w-full items-center justify-between gap-2 rounded-control text-left after:absolute after:inset-0 ${focusRing}`}>
          <span className="min-w-0">{clinic.name}</span>
          <ChevronRight className="h-5 w-5 shrink-0 text-primary" aria-hidden="true" />
        </button>
      </h3>
      <VerifiedMark isVerified of="clinic" />
      {clinic.distanceKm !== null && (
        <p className="flex items-center gap-2 text-base text-on-surface-variant">
          <MapPin className="h-4 w-4 shrink-0" aria-hidden="true" />
          {t('ui.clinic.distance', { km: format.number(clinic.distanceKm, { maximumFractionDigits: 1 }) })}
        </p>
      )}
      <p className="text-base font-semibold">{t('ui.clinic.doctors', { count: format.number(clinic.doctorCount) })}</p>
      {specialties.length > 0 && (
        <p className="text-base break-words text-on-surface-variant">{specialties.map((name) => localText(name, language)).join(' · ')}</p>
      )}
      <NextFreeTime at={clinic.nextFreeAt} />
    </article>
  );
};
