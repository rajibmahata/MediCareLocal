import React from 'react';
import { ArrowLeft, Clock, MapPin, Phone, Share2 } from 'lucide-react';
import { nativeFeedback } from '../../services/nativeFeedback';
import { Button } from '../../shared/components/Button';
import { DoctorCard } from '../../shared/components/DoctorCard';
import { EmptyState } from '../../shared/components/ScreenState';
import { card, focusRing } from '../../shared/components/styles';
import { VerifiedMark } from '../../shared/components/VerifiedMark';
import { addDays, indiaDay, weekdayOf } from '../../shared/day';
import { useI18n } from '../../shared/i18n/useI18n';
import type { PublicClinic } from './data';

const linkButton = `inline-flex min-h-12 items-center justify-center gap-2 rounded-control border border-primary bg-clinical-white px-4 py-2 text-base font-bold text-primary hover:bg-surface-container-low ${focusRing}`;

interface ClinicScreenProps {
  clinic: PublicClinic;
  onBack: () => void;
  onOpenDoctor: (slug: string) => void;
}

/** P3: a clinic with its hours and its doctors. */
export const ClinicScreen: React.FC<ClinicScreenProps> = ({ clinic, onBack, onOpenDoctor }) => {
  const { t, format } = useI18n();
  const { line1, line2, city, district, state } = clinic.address;
  const address = [line1, line2, city, district, state].filter((part, i, all) => part && all.indexOf(part) === i).join(', ');
  const doctors = clinic.doctors ?? [];

  const share = () => {
    nativeFeedback.tap();
    // Closing the window of the phone without sharing is not a failure.
    navigator.share({ title: clinic.name, text: address, url: window.location.href }).catch(() => {});
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <Button variant="secondary" onClick={onBack} icon={<ArrowLeft className="h-5 w-5 shrink-0" aria-hidden="true" />}>{t('common.action.back')}</Button>
        {'share' in navigator && (
          <Button variant="secondary" onClick={share} icon={<Share2 className="h-5 w-5 shrink-0" aria-hidden="true" />}>{t('patient.clinic.share')}</Button>
        )}
      </div>

      <section className={`${card} space-y-3`} aria-labelledby="clinic-name">
        <h2 id="clinic-name" className="text-heading font-bold break-words">{clinic.name}</h2>
        <VerifiedMark isVerified of="clinic" />
        <p className="flex items-start gap-2 text-base">
          <MapPin className="mt-1 h-5 w-5 shrink-0 text-primary" aria-hidden="true" />
          <span className="min-w-0 break-words">{address}</span>
        </p>
        <div className="flex flex-wrap gap-2">
          {clinic.phone && (
            <a href={`tel:${clinic.phone.replace(/[^\d+]/g, '')}`} className={linkButton}>
              <Phone className="h-5 w-5 shrink-0" aria-hidden="true" />
              {t('patient.clinic.call', { phone: clinic.phone })}
            </a>
          )}
          {/* A link and not a map on the page, so no map company learns who looks at which clinic. */}
          <a
            href={`https://www.google.com/maps/search/?api=1&query=${clinic.location.lat},${clinic.location.lng}`}
            target="_blank"
            rel="noopener noreferrer"
            className={linkButton}
          >
            <MapPin className="h-5 w-5 shrink-0" aria-hidden="true" />
            {t('patient.clinic.map')}
          </a>
        </div>
      </section>

      <OpeningHours hours={clinic.openingHours ?? []} />

      <section className="space-y-3" aria-labelledby="clinic-doctors">
        <h3 id="clinic-doctors" className="text-lg font-bold">{t('patient.clinic.doctors', { count: format.number(doctors.length) })}</h3>
        {doctors.length === 0 && <EmptyState title={t('patient.clinic.noDoctors')} text={t('patient.clinic.noDoctorsHelp')} />}
        <ul className="space-y-3">
          {doctors.map((doctor) => (
            <li key={doctor.id}><DoctorCard doctor={doctor} onOpen={() => onOpenDoctor(doctor.slug)} /></li>
          ))}
        </ul>
      </section>
    </div>
  );
};

const OpeningHours: React.FC<{ hours: NonNullable<PublicClinic['openingHours']> }> = ({ hours }) => {
  const { t, format } = useI18n();
  const today = indiaDay();
  const timesOn = (day: string) =>
    hours
      .filter((time) => time.weekday === weekdayOf(day))
      .sort((a, b) => a.opens.localeCompare(b.opens))
      .map((time) => `${format.time(time.opens)} – ${format.time(time.closes)}`)
      .join(', ');
  const week = Array.from({ length: 7 }, (_, i) => addDays(today, i)).sort((a, b) => weekdayOf(a) - weekdayOf(b));

  return (
    <section className={`${card} space-y-2`} aria-labelledby="clinic-hours">
      <h3 id="clinic-hours" className="flex items-center gap-2 text-lg font-bold">
        <Clock className="h-5 w-5 shrink-0 text-primary" aria-hidden="true" />
        {t('common.field.openingHours')}
      </h3>
      {hours.length === 0 ? (
        <p>{t('patient.clinic.noHours')}</p>
      ) : (
        <>
          <p className="font-bold">{timesOn(today) ? t('patient.clinic.openToday', { times: timesOn(today) }) : t('ui.clinic.closed')}</p>
          <details>
            <summary className={`flex min-h-12 cursor-pointer items-center font-bold text-primary underline ${focusRing}`}>{t('patient.clinic.allHours')}</summary>
            <dl className="space-y-1">
              {week.map((day) => (
                <div key={day} className={`flex flex-wrap justify-between gap-x-4 ${day === today ? 'font-bold' : ''}`}>
                  <dt>{format.longWeekday(day)}</dt>
                  <dd>{timesOn(day) || t('ui.days.closed')}</dd>
                </div>
              ))}
            </dl>
          </details>
        </>
      )}
    </section>
  );
};
