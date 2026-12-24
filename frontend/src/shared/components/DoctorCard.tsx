import React from 'react';
import { CalendarClock } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { Avatar } from './Avatar';
import { RatingSummary } from './RatingSummary';
import { VerifiedMark } from './VerifiedMark';
import { card, focusRing } from './styles';

export interface DoctorCardData {
  name: string;
  specialty: string;
  isVerified: boolean;
  experienceYears: number;
  fee: number;
  rating: number;
  reviewCount: number;
  hiddenReviewCount?: number;
  /** "2026-12-24" and "09:30 AM", or null when no time is free. */
  nextFree: { date: string; time: string } | null;
}

export const DoctorCard: React.FC<{ doctor: DoctorCardData; onOpen: () => void }> = ({ doctor, onOpen }) => {
  const { t, format } = useI18n();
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
          <p className="text-base text-on-surface-variant">
            {doctor.specialty} · {t('common.label.years', { count: format.number(doctor.experienceYears) })}
          </p>
        </div>
      </div>
      <VerifiedMark isVerified={doctor.isVerified} of="doctor" />
      <RatingSummary rating={doctor.rating} count={doctor.reviewCount} hiddenCount={doctor.hiddenReviewCount} />
      <p className="text-base font-bold">{t('common.label.feeAmount', { fee: format.money(doctor.fee) })}</p>
      <p className="flex items-center gap-2 text-base">
        <CalendarClock className="h-5 w-5 shrink-0 text-primary" aria-hidden="true" />
        {doctor.nextFree
          ? t('ui.clinic.nextFree', { time: `${format.shortDate(doctor.nextFree.date)}, ${format.time(doctor.nextFree.time)}` })
          : t('ui.clinic.noFree')}
      </p>
    </article>
  );
};
