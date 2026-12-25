import React, { useState } from 'react';
import { ArrowRight } from 'lucide-react';
import { Avatar } from '../shared/components/Avatar';
import { Button } from '../shared/components/Button';
import { ClinicCard, type ClinicCardData } from '../shared/components/ClinicCard';
import { ConfirmDialog } from '../shared/components/ConfirmDialog';
import { DayStrip } from '../shared/components/DayStrip';
import { DoctorCard, type DoctorCardData } from '../shared/components/DoctorCard';
import { FilterSheet } from '../shared/components/FilterSheet';
import { HoldTimer } from '../shared/components/HoldTimer';
import { LanguageSwitch } from '../shared/components/LanguageSwitch';
import { OtpInput } from '../shared/components/OtpInput';
import { QueueRow, type QueueRowData } from '../shared/components/QueueRow';
import { RatingSummary } from '../shared/components/RatingSummary';
import { EmptyState, ErrorState, LoadingCards, OfflineState } from '../shared/components/ScreenState';
import { SearchBox } from '../shared/components/SearchBox';
import { SelectField } from '../shared/components/SelectField';
import { SerialTicket, type SerialTicketData } from '../shared/components/SerialTicket';
import { SlotGrid, type SlotChoice } from '../shared/components/SlotGrid';
import { ALL_STATUSES, StatusBadge } from '../shared/components/StatusBadge';
import { TextField } from '../shared/components/TextField';
import { Toast } from '../shared/components/Toast';
import { VerifiedMark } from '../shared/components/VerifiedMark';
import { WeekCalendar } from '../shared/components/WeekCalendar';
import { specialtyName } from '../shared/i18n/specialty';
import { useI18n } from '../shared/i18n/useI18n';

const MONDAY = '2026-12-21';
const DAYS = [
  { date: '2026-12-21', freeCount: 6 },
  { date: '2026-12-22', freeCount: 2 },
  { date: '2026-12-23', freeCount: 0 },
  { date: '2026-12-24', freeCount: 9 },
  { date: '2026-12-25', freeCount: 0, isClosed: true },
  { date: '2026-12-26' },
];
const SLOTS: SlotChoice[] = [
  { id: 's1', startAt: '2026-12-24T03:30:00Z', status: 'booked' },
  { id: 's2', startAt: '2026-12-24T04:00:00Z' },
  { id: 's3', startAt: '2026-12-24T04:30:00Z', status: 'held' },
  { id: 's4', startAt: '2026-12-24T05:00:00Z' },
  { id: 's5', startAt: '2026-12-24T10:30:00Z' },
];
const nothing = () => {};

// The name of a component is code, so it is the same in every language.
const Section: React.FC<{ component: string; children: React.ReactNode }> = ({ component, children }) => (
  <section id={component} aria-labelledby={`${component}-name`} className="space-y-4 border-t border-outline-variant py-6">
    <h2 id={`${component}-name`} className="text-heading font-bold">{component}</h2>
    {children}
  </section>
);
const State: React.FC<{ name: string; children: React.ReactNode }> = ({ name, children }) => (
  <div className="min-w-0 space-y-2">
    <p className="text-sm font-semibold text-on-surface-variant">{name}</p>
    {children}
  </div>
);
const Grid: React.FC<{ children: React.ReactNode }> = ({ children }) => <div className="grid items-start gap-4 md:grid-cols-2">{children}</div>;

/** Every shared component in each of its states, with invented people. Only the demo build has this page. */
export const ComponentsPage: React.FC = () => {
  const { t } = useI18n();
  const [name, setName] = useState('');
  const [code, setCode] = useState('');
  const [query, setQuery] = useState('700019');
  const [onlyVerified, setOnlyVerified] = useState(true);
  const [available, setAvailable] = useState('');
  const [day, setDay] = useState<string>(DAYS[0].date);
  const [slot, setSlot] = useState<string>('s2');
  const [week, setWeek] = useState(MONDAY);
  const [holdEndsAt] = useState(() => Date.now() + 5 * 60 * 1000);
  const [openDialog, setOpenDialog] = useState<'normal' | 'danger' | null>(null);

  const clinic: ClinicCardData = {
    name: t('preview.sample.clinic'), distanceKm: 1.2, doctorCount: 4, nextFreeAt: '2026-12-24T04:00:00Z',
    specialties: ['cat-cardio', 'cat-ped'].map((id) => ({ en: specialtyName({ id, name: '' }) })),
  };
  const doctor: DoctorCardData = {
    name: t('preview.sample.doctor'), category: { en: specialtyName({ id: 'cat-cardio', name: '' }) },
    ratingAverage: 4.8, ratingCount: 96, nextFreeAt: '2026-12-24T04:00:00Z',
  };
  const ticket: SerialTicketData = {
    token: 7, serialNumber: '#SL-4089', status: 'booked', patientName: t('preview.sample.patient'), doctorName: doctor.name,
    clinicName: clinic.name, date: '2026-12-24', time: '09:30 AM',
  };
  const visit: QueueRowData = { token: 7, patientName: t('preview.sample.patient'), time: '09:30 AM', status: 'waiting' };
  const session = { place: clinic.name, startTime: '09:00 AM', endTime: '12:00 PM' };

  return (
    <main className="mx-auto min-h-screen max-w-5xl bg-surface p-4 text-base text-on-surface">
      <header className="flex flex-wrap items-center justify-between gap-3 pb-4">
        <div className="min-w-0">
          <h1 className="text-title font-extrabold">{t('preview.page.title')}</h1>
          <p>{t('preview.page.about')}</p>
          <a href="/" className="inline-flex min-h-12 items-center font-bold text-primary underline focus-visible:outline-2 focus-visible:outline-primary">
            {t('preview.page.back')}
          </a>
        </div>
        <LanguageSwitch />
      </header>

      <Section component="Button">
        <div className="flex flex-wrap items-end gap-3">
          <Button icon={<ArrowRight className="h-5 w-5" aria-hidden="true" />}>{t('common.action.confirm')}</Button>
          <Button variant="secondary">{t('common.action.back')}</Button>
          <Button variant="danger">{t('common.action.reject')}</Button>
          <Button variant="quiet">{t('common.action.clear')}</Button>
          <Button isBusy>{t('common.label.loading')}</Button>
          <Button disabled>{t('preview.state.disabled')}</Button>
        </div>
      </Section>

      <Section component="TextField">
        <Grid>
          <State name={t('preview.state.normal')}><TextField label={t('common.field.fullName')} value={name} onChange={setName} autoComplete="off" /></State>
          <State name={t('ui.field.optional')}><TextField label={t('common.field.email')} hint={t('clinic.addDoctor.linkedinHint')} isOptional value="" onChange={nothing} /></State>
          <State name={t('preview.state.error')}><TextField label={t('common.field.pinCode')} value="0123" onChange={nothing} error={t('common.validation.pinInvalid')} /></State>
          <State name={t('preview.state.disabled')}><TextField label={t('common.field.area')} value={t('preview.sample.area')} onChange={nothing} disabled /></State>
        </Grid>
      </Section>

      <Section component="OtpInput">
        <Grid>
          <State name={t('preview.state.normal')}><OtpInput value={code} onChange={setCode} /></State>
          <State name={t('preview.state.error')}><OtpInput value="000000" onChange={nothing} error={t('auth.code.wrong')} /></State>
        </Grid>
      </Section>

      <Section component="SearchBox">
        <Grid>
          <State name={t('preview.state.normal')}><SearchBox label={t('patient.home.searchLabel')} placeholder={t('patient.home.searchPlaceholder')} value={query} onChange={setQuery} onSearch={nothing} /></State>
          <State name={t('preview.state.loading')}><SearchBox label={t('patient.home.searchLabel')} value="700019" onChange={nothing} onSearch={nothing} isBusy /></State>
          <State name={t('preview.state.error')}><SearchBox label={t('patient.home.searchLabel')} value="70001" onChange={nothing} onSearch={nothing} error={t('common.validation.pinInvalid')} /></State>
        </Grid>
      </Section>

      <Section component="SelectField">
        <SelectField
          label={t('patient.filter.available')}
          value={available}
          onChange={setAvailable}
          choices={[{ value: '', label: t('patient.filter.any') }, { value: 'today', label: t('common.label.today') }]}
        />
      </Section>

      <Section component="FilterSheet">
        <FilterSheet activeCount={onlyVerified ? 1 : 0} onApply={nothing} onReset={() => setOnlyVerified(false)}>
          <label className="flex min-h-12 items-center gap-3">
            <input type="checkbox" className="h-6 w-6" checked={onlyVerified} onChange={(e) => setOnlyVerified(e.target.checked)} />
            {t('preview.sample.filterVerified')}
          </label>
        </FilterSheet>
      </Section>

      <Section component="ClinicCard">
        <Grid>
          <State name={t('preview.state.normal')}><ClinicCard clinic={clinic} onOpen={nothing} /></State>
          <State name={t('preview.state.longName')}>
            <ClinicCard clinic={{ ...clinic, name: t('preview.sample.longClinic'), distanceKm: null, specialties: [], nextFreeAt: null }} onOpen={nothing} />
          </State>
          <State name={t('preview.state.loading')}><LoadingCards /></State>
        </Grid>
      </Section>

      <Section component="DoctorCard">
        <Grid>
          <State name={t('preview.state.normal')}><DoctorCard doctor={doctor} onOpen={nothing} /></State>
          <State name={t('preview.state.longName')}>
            <DoctorCard doctor={{ ...doctor, name: t('preview.sample.longDoctor'), category: null, ratingAverage: null, ratingCount: 0, nextFreeAt: null }} onOpen={nothing} />
          </State>
        </Grid>
      </Section>

      <Section component="Avatar"><Avatar name={doctor.name} /></Section>

      <Section component="VerifiedMark">
        <div className="flex flex-wrap gap-4">
          <VerifiedMark isVerified of="clinic" />
          <VerifiedMark isVerified of="doctor" />
          <VerifiedMark isVerified={false} of="doctor" />
        </div>
      </Section>

      <Section component="RatingSummary">
        <RatingSummary rating={4.6} count={1280} />
        <RatingSummary rating={3.9} count={96} hiddenCount={2} />
        <RatingSummary rating={0} count={0} />
      </Section>

      <Section component="DayStrip"><DayStrip days={DAYS} chosen={day} onChoose={setDay} /></Section>

      <Section component="SlotGrid">
        <State name={t('preview.state.chosen')}><SlotGrid slots={SLOTS} chosen={slot} onChoose={setSlot} /></State>
        <State name={t('preview.state.empty')}><SlotGrid slots={[]} chosen={null} onChoose={nothing} nextFreeDate="2026-12-28" /></State>
      </Section>

      <Section component="HoldTimer">
        <State name={t('preview.state.normal')}><HoldTimer endsAt={holdEndsAt} onChooseAgain={nothing} /></State>
        <State name={t('preview.state.ended')}><HoldTimer endsAt={0} onChooseAgain={nothing} /></State>
      </Section>

      <Section component="SerialTicket">
        <Grid>
          <State name={t('preview.state.normal')}><SerialTicket ticket={ticket} /></State>
          <State name={t('preview.state.longName')}>
            <SerialTicket ticket={{ ...ticket, status: 'cancelled', patientName: t('preview.sample.longPatient'), doctorName: t('preview.sample.longDoctor'), clinicName: t('preview.sample.longClinic') }} />
          </State>
        </Grid>
      </Section>

      <Section component="StatusBadge">
        <div className="flex flex-wrap gap-2">{ALL_STATUSES.map((status) => <StatusBadge key={status} status={status} />)}</div>
      </Section>

      <Section component="QueueRow">
        <QueueRow visit={visit} onAction={nothing} />
        <QueueRow visit={{ ...visit, token: 6, status: 'in_progress', patientName: t('preview.sample.longPatient') }} onAction={nothing} />
        <QueueRow visit={{ ...visit, token: 5, status: 'done' }} onAction={nothing} />
        <QueueRow visit={{ ...visit, token: 4, status: 'no_show' }} onAction={nothing} />
        <State name={t('preview.state.loading')}><QueueRow visit={{ ...visit, token: 8 }} onAction={nothing} busyAction="in" /></State>
      </Section>

      <Section component="ConfirmDialog">
        <div className="flex flex-wrap gap-3">
          <Button variant="secondary" onClick={() => setOpenDialog('danger')}>{t('preview.state.open')}</Button>
          <Button variant="secondary" onClick={() => setOpenDialog('normal')}>{t('preview.state.error')}</Button>
        </div>
        {openDialog && (
          <ConfirmDialog
            isDanger={openDialog === 'danger'}
            title={t('patient.bookings.cancelTitle')}
            text={t('patient.bookings.cancelText', { serial: ticket.serialNumber })}
            confirmLabel={t('patient.bookings.cancelYes')}
            cancelLabel={t('patient.bookings.cancelNo')}
            error={openDialog === 'normal' ? t('common.error.generic') : null}
            onConfirm={() => setOpenDialog(null)}
            onCancel={() => setOpenDialog(null)}
          />
        )}
      </Section>

      <Section component="Toast">
        <Toast text={t('patient.bookings.reviewSent')} closesAfter={3_600_000} onClose={nothing} />
        <Toast tone="bad" text={t('common.error.generic')} onClose={nothing} />
        <Toast tone="info" text={t('app.shell.updateReady')} action={{ label: t('app.shell.updateNow'), onPress: nothing }} onClose={nothing} />
      </Section>

      <Section component="EmptyState">
        <Grid>
          <State name={t('preview.state.empty')}>
            <EmptyState title={t('patient.home.noClinics')} text={t('patient.home.noClinicsHelp')} action={{ label: t('patient.home.clearSearch'), onPress: nothing }} />
          </State>
          <State name={t('preview.state.error')}><ErrorState onRetry={nothing} /></State>
          <State name={t('preview.state.offline')}><OfflineState /></State>
          <State name={t('preview.state.loading')}><LoadingCards count={2} /></State>
        </Grid>
      </Section>

      <Section component="WeekCalendar">
        <WeekCalendar
          weekStart={week}
          onWeekChange={setWeek}
          onOpen={nothing}
          sessions={[
            { id: 'a', date: MONDAY, bookedCount: 6, ...session },
            { id: 'b', date: '2026-12-23', bookedCount: 0, ...session, startTime: '05:00 PM', endTime: '08:00 PM', place: t('preview.sample.longClinic') },
          ]}
        />
      </Section>
    </main>
  );
};
