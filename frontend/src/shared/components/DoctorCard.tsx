import React from 'react';
import type { Schemas } from '../api/client';
import { localText } from '../i18n/localText';
import { useI18n } from '../i18n/useI18n';
import { Avatar } from './Avatar';
import { NextFreeTime } from './NextFreeTime';
import { RatingSummary } from './RatingSummary';
import { VerifiedMark } from './VerifiedMark';
import { card, focusRing } from './styles';

export type DoctorCardData = Omit<Schemas['DoctorCard'], 'id' | 'slug'>;

/** A doctor in a list. The API lists only doctors that we have checked. */
export const DoctorCard: React.FC<{ doctor: DoctorCardData; onOpen: () => void }> = ({ doctor, onOpen }) => {
  const { language } = useI18n();
  return (
    <article className={`${card} relative space-y-2 has-[button:hover]:border-primary`}>
      <div className="flex items-start gap-3">
        <Avatar name={doctor.name} className="h-12 w-12 rounded-card text-base" />
        <div className="min-w-0 flex-1">
          <h3 className="text-lg font-bold break-words">
            <button type="button" onClick={onOpen} className={`min-h-12 w-full rounded-control text-left after:absolute after:inset-0 ${focusRing}`}>
              {doctor.name}
            </button>
          </h3>
          {doctor.category && <p className="text-base text-on-surface-variant">{localText(doctor.category, language)}</p>}
        </div>
      </div>
      <VerifiedMark isVerified of="doctor" />
      <RatingSummary rating={doctor.ratingAverage} count={doctor.ratingCount ?? 0} />
      <NextFreeTime at={doctor.nextFreeAt} />
    </article>
  );
};
