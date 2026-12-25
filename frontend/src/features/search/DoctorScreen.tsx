import React, { useState } from 'react';
import { ArrowLeft, Building2, ExternalLink, Phone } from 'lucide-react';
import { nativeFeedback } from '../../services/nativeFeedback';
import { Avatar } from '../../shared/components/Avatar';
import { Button } from '../../shared/components/Button';
import { DayStrip } from '../../shared/components/DayStrip';
import { NextFreeTime } from '../../shared/components/NextFreeTime';
import { RatingSummary } from '../../shared/components/RatingSummary';
import { SlotGrid } from '../../shared/components/SlotGrid';
import { card, focusRing } from '../../shared/components/styles';
import { VerifiedMark } from '../../shared/components/VerifiedMark';
import { addDays, indiaDay } from '../../shared/day';
import { localText } from '../../shared/i18n/localText';
import { useI18n } from '../../shared/i18n/useI18n';
import { Loaded } from '../../shared/query/Loaded';
import type { FreeSlot, PublicDoctor } from './data';
import { useSlots } from './hooks';
import { DoctorReviews } from './DoctorReviews';

type Workplace = NonNullable<PublicDoctor['clinics']>[number];

interface DoctorScreenProps {
  doctor: PublicDoctor;
  /** One of the clinics of the doctor. The times are for this one. */
  clinic: Workplace;
  onBack: () => void;
  onOpenClinic: () => void;
  onChangeClinic: (slug: string) => void;
  onBookSlot: (slot: FreeSlot) => void;
}

/** P4: a doctor at one clinic. The times come before everything that a person does not need for booking. */
export const DoctorScreen: React.FC<DoctorScreenProps> = ({ doctor, clinic, onBack, onOpenClinic, onChangeClinic, onBookSlot }) => {
  const { t, format, language } = useI18n();
  const others = (doctor.clinics ?? []).filter((other) => other.id !== clinic.id);
  const kind = [doctor.category && localText(doctor.category, language), doctor.specialisation].filter((part, i, all) => part && all.indexOf(part) === i).join(' · ');

  return (
    <div className="space-y-4">
      <Button variant="secondary" onClick={onBack} icon={<ArrowLeft className="h-5 w-5 shrink-0" aria-hidden="true" />}>{t('common.action.back')}</Button>

      <section className={`${card} space-y-3`} aria-labelledby="doctor-name">
        <div className="flex items-start gap-3">
          <Avatar name={doctor.name} className="h-16 w-16 rounded-card text-lg" />
          <div className="min-w-0 flex-1">
            <h2 id="doctor-name" className="text-heading font-bold break-words">{doctor.name}</h2>
            <VerifiedMark isVerified of="doctor" />
            {kind && <p className="text-base break-words">{kind}</p>}
            <p className="text-base break-words">{doctor.qualification}</p>
          </div>
        </div>
        <p className="text-base break-words text-on-surface-variant">
          {t('common.label.registration', { number: doctor.registrationNumber })} · {doctor.registrationCouncil}
        </p>
        <RatingSummary rating={doctor.ratingAverage} count={doctor.ratingCount ?? 0} hiddenCount={doctor.hiddenReviewCount} />
        <dl className="grid gap-x-6 gap-y-2 text-base sm:grid-cols-3">
          {doctor.experienceYears !== undefined && <Fact name={t('patient.doctor.experience')}>{t('common.label.years', { count: format.number(doctor.experienceYears) })}</Fact>}
          {!!doctor.languages?.length && <Fact name={t('common.field.languages')}>{doctor.languages.join(', ')}</Fact>}
          <Fact name={t('common.field.fee')}>
            {doctor.consultationFee == null ? t('patient.doctor.askFee') : t('patient.doctor.payAtClinic', { fee: format.money(doctor.consultationFee) })}
          </Fact>
        </dl>
        {doctor.contactNumber && (
          <a href={`tel:${doctor.contactNumber}`} className={`inline-flex min-h-12 items-center gap-2 font-bold text-primary underline ${focusRing}`}>
            <Phone className="h-5 w-5 shrink-0" aria-hidden="true" />
            {t('patient.clinic.call', { phone: doctor.contactNumber })}
          </a>
        )}
      </section>

      <section className={`${card} space-y-3`} aria-labelledby="doctor-times">
        <h3 id="doctor-times" className="text-lg font-bold">{t('patient.doctor.pickTime')}</h3>
        <button type="button" onClick={onOpenClinic} className={`flex min-h-12 w-full items-center gap-2 text-left text-base font-bold text-primary underline ${focusRing}`}>
          <Building2 className="h-5 w-5 shrink-0" aria-hidden="true" />
          <span className="min-w-0 break-words">{clinic.name}</span>
        </button>
        {/* The key starts again with the first free day when the clinic changes. */}
        {clinic.nextFreeAt ? (
          <Times key={clinic.id} doctorSlug={doctor.slug} clinicId={clinic.id} nextFreeAt={clinic.nextFreeAt} onBookSlot={onBookSlot} />
        ) : (
          <p className="rounded-card border border-outline-variant bg-surface-container-low p-4">
            <strong className="block">{t('patient.doctor.noFree')}</strong>
            {t('patient.doctor.noFreeHelp')}
          </p>
        )}
        {others.length > 0 && (
          <div className="space-y-2 border-t border-outline-variant pt-3">
            <h4 className="text-base font-bold">{t('patient.doctor.otherClinics')}</h4>
            <ul className="space-y-2">
              {others.map((other) => (
                <li key={other.id}>
                  <button type="button" onClick={() => onChangeClinic(other.slug)} className={`min-h-12 w-full rounded-control border border-outline p-3 text-left hover:bg-surface-container-low ${focusRing}`}>
                    <span className="block font-bold break-words">{other.name}</span>
                    <NextFreeTime at={other.nextFreeAt} />
                  </button>
                </li>
              ))}
            </ul>
          </div>
        )}
      </section>

      <DoctorReviews doctor={doctor} />
      <About doctor={doctor} />
    </div>
  );
};

const Fact: React.FC<{ name: string; children: React.ReactNode }> = ({ name, children }) => (
  <div className="min-w-0">
    <dt className="text-sm text-on-surface-variant">{name}</dt>
    <dd className="font-semibold break-words">{children}</dd>
  </div>
);

const DAYS_AT_ONCE = 14;

interface TimesProps {
  doctorSlug: string;
  clinicId: string;
  nextFreeAt: string;
  onBookSlot: (slot: FreeSlot) => void;
}

const Times: React.FC<TimesProps> = ({ doctorSlug, clinicId, nextFreeAt, onBookSlot }) => {
  const { t } = useI18n();
  const firstFree = indiaDay(nextFreeAt);
  const [picked, setPicked] = useState<string | null>(null);
  const [dayCount, setDayCount] = useState(DAYS_AT_ONCE);
  const chosen = picked ?? firstFree;
  const slots = useSlots({ doctorSlug, clinicId, date: chosen });

  // A first free time that is weeks away would be out of sight, so the days start there.
  const today = indiaDay();
  const start = firstFree < addDays(today, DAYS_AT_ONCE) ? today : firstFree;
  const days = Array.from({ length: dayCount }, (_, i) => addDays(start, i));

  return (
    <>
      <NextFreeTime at={nextFreeAt} />
      <DayStrip
        chosen={chosen}
        onChoose={(day) => {
          nativeFeedback.tap();
          setPicked(day);
        }}
        days={days.map((date) => ({ date, freeCount: date < firstFree ? 0 : undefined }))}
      />
      <Button variant="quiet" className="px-0" onClick={() => setDayCount(dayCount + DAYS_AT_ONCE)}>{t('patient.doctor.laterDays')}</Button>
      <Loaded query={slots}>
        {(free) => (
          <SlotGrid
            slots={free}
            chosen={null}
            nextFreeDate={chosen === firstFree ? undefined : firstFree}
            onChoose={(id) => {
              nativeFeedback.tap();
              onBookSlot(free.find((slot) => slot.id === id)!);
            }}
          />
        )}
      </Loaded>
    </>
  );
};

const About: React.FC<{ doctor: PublicDoctor }> = ({ doctor }) => {
  const { t } = useI18n();
  const lists = [
    { title: t('patient.doctor.education'), lines: doctor.education ?? [] },
    { title: t('patient.doctor.awards'), lines: doctor.awards ?? [] },
  ].filter(({ lines }) => lines.length > 0);
  // The API accepts only https. An address that could run a script must never become a link.
  const links = (doctor.links ?? []).filter(({ url }) => url.startsWith('https://'));
  if (!doctor.bio && lists.length === 0 && links.length === 0) return null;

  return (
    <section className={`${card} space-y-4`} aria-labelledby="doctor-about">
      <h3 id="doctor-about" className="text-lg font-bold">{t('common.field.bio')}</h3>
      {doctor.bio && <p className="text-base break-words whitespace-pre-line">{doctor.bio}</p>}
      {lists.map(({ title, lines }) => (
        <div key={title}>
          <h4 className="text-base font-bold">{title}</h4>
          <ul className="list-disc space-y-1 pl-5">{lines.map((line, i) => <li key={i} className="break-words">{line}</li>)}</ul>
        </div>
      ))}
      {links.length > 0 && (
        <div>
          <h4 className="text-base font-bold">{t('patient.doctor.sites')}</h4>
          <p className="text-sm text-on-surface-variant">{t('patient.doctor.sitesFrom')}</p>
          <ul>
            {links.map(({ label, url }) => (
              <li key={url}>
                <a href={url} target="_blank" rel="noopener noreferrer nofollow" className={`inline-flex min-h-12 items-center gap-2 font-bold break-words text-primary underline ${focusRing}`}>
                  <ExternalLink className="h-5 w-5 shrink-0" aria-hidden="true" />
                  <span className="min-w-0 break-words">{label}</span>
                </a>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
};
