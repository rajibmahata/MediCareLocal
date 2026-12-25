import React from 'react';
import { useLocation, useNavigate, useOutletContext, useParams, useSearchParams } from 'react-router';
import { SetPasswordPage } from '../components/auth/SetPasswordPage';
import { ActiveBookingBanner } from '../components/patient/ActiveBookingBanner';
import { BookingFlowModal } from '../components/patient/BookingFlowModal';
import { CustomerAccountView } from '../components/patient/CustomerAccountView';
import { MyBookingsView } from '../components/patient/MyBookingsView';
import { PrivacyConsentCenter } from '../components/privacy/PrivacyConsentCenter';
import { ClinicScreen } from '../features/search/ClinicScreen';
import { DoctorScreen } from '../features/search/DoctorScreen';
import { HomeScreen } from '../features/search/HomeScreen';
import { useChosenSlot, useClinic, useDoctor } from '../features/search/hooks';
import { ResultsScreen } from '../features/search/ResultsScreen';
import { readSearch, writeSearch, type Search } from '../features/search/searchAddress';
import { EmptyState, ErrorState, LoadingCards } from '../shared/components/ScreenState';
import { indiaDay, isDay } from '../shared/day';
import { useI18n } from '../shared/i18n/useI18n';
import { Loaded } from '../shared/query/Loaded';
import { useSession } from '../shared/session/session';
import type { FrameContext } from './AppFrame';
import { paths } from './paths';

// Each page connects an address to a screen. The screens know nothing about addresses.

/** Goes to the page before this one, or to another one when the person came here from outside. */
function useBack(otherwise: string): () => void {
  const navigate = useNavigate();
  return () => {
    // The router counts the pages of the app in this tab. The first one has nothing of the app before it.
    const { idx } = (window.history.state ?? {}) as { idx?: number };
    void (idx ? navigate(-1) : navigate(otherwise, { replace: true }));
  };
}

const searchPath = (search: Search) => `${paths.search}?${writeSearch(search)}`;

export const HomePage: React.FC = () => {
  const navigate = useNavigate();
  return (
    <>
      <ActiveBookingBanner onOpen={() => void navigate(paths.bookings)} />
      <HomeScreen
        onSearch={(search) => void navigate(searchPath(search))}
        onOpenMyBookings={() => void navigate(paths.bookings)}
        onOpenAccount={() => void navigate(paths.account)}
      />
    </>
  );
};

export const SearchPage: React.FC = () => {
  const [address] = useSearchParams();
  const { pathname, search: query } = useLocation();
  const navigate = useNavigate();
  // The same search again is not a new page, or the back button would seem to do nothing.
  const open = (path: string) => void navigate(path, { replace: path === pathname + query });
  return (
    <ResultsScreen
      search={readSearch(address)}
      onSearch={(search) => open(searchPath(search))}
      onOpenClinic={(slug) => void navigate(paths.clinic(slug))}
    />
  );
};

export const ClinicPage: React.FC = () => {
  const { clinicSlug = '' } = useParams();
  const navigate = useNavigate();
  const back = useBack(paths.home);
  return (
    <Loaded query={useClinic(clinicSlug)}>
      {(clinic) => <ClinicScreen clinic={clinic} onBack={back} onOpenDoctor={(slug) => void navigate(paths.doctor(clinicSlug, slug))} />}
    </Loaded>
  );
};

export const DoctorPage: React.FC = () => {
  const { clinicSlug = '', doctorSlug = '' } = useParams();
  const navigate = useNavigate();
  const back = useBack(paths.clinic(clinicSlug));
  return (
    <Loaded query={useDoctor(doctorSlug)}>
      {(doctor) => {
        const clinic = doctor.clinics?.find((one) => one.slug === clinicSlug);
        if (!clinic) return <NotFoundPage />;
        return (
          <DoctorScreen
            doctor={doctor}
            clinic={clinic}
            onBack={back}
            onOpenClinic={() => void navigate(paths.clinic(clinicSlug))}
            onChangeClinic={(slug) => void navigate(paths.doctor(slug, doctorSlug), { replace: true })}
            onBookSlot={(slot) => void navigate(paths.book(clinicSlug, doctorSlug, slot.id, indiaDay(slot.startAt)))}
          />
        );
      }}
    </Loaded>
  );
};

/** The time of an address that is not in the list of free times, or not a time at all. */
const NotFreeTime: React.FC<{ onBack: () => void }> = ({ onBack }) => {
  const { t } = useI18n();
  return (
    <EmptyState
      title={t('patient.booking.notFree')}
      text={t('patient.booking.notFreeHelp')}
      action={{ label: t('patient.booking.backToDoctor'), onPress: onBack }}
    />
  );
};

export const BookingPage: React.FC = () => {
  const { clinicSlug = '', doctorSlug = '', slotId = '' } = useParams();
  const [search] = useSearchParams();
  const navigate = useNavigate();
  const back = useBack(paths.doctor(clinicSlug, doctorSlug));
  const doctorQuery = useDoctor(doctorSlug);
  const clinic = doctorQuery.data?.clinics?.find((one) => one.slug === clinicSlug);
  const date = search.get('date') ?? '';
  const slotQuery = useChosenSlot(clinic && isDay(date) ? { doctorSlug, clinicId: clinic.id, date } : null, slotId);
  return (
    <Loaded query={doctorQuery}>
      {(doctor) => {
        if (!clinic) return <NotFoundPage />;
        if (!isDay(date)) return <NotFreeTime onBack={back} />;
        return (
          <Loaded query={slotQuery}>
            {(slot) =>
              slot ? (
                <BookingFlowModal
                  slot={slot}
                  doctor={doctor}
                  clinic={clinic}
                  onClose={back}
                  onBookingSuccess={() => void navigate(paths.bookings, { replace: true })}
                />
              ) : (
                <NotFreeTime onBack={back} />
              )
            }
          </Loaded>
        );
      }}
    </Loaded>
  );
};

export const BookingsPage: React.FC = () => {
  const { status, user } = useSession();
  const { openSignIn } = useOutletContext<FrameContext>();
  const navigate = useNavigate();
  if (status === 'starting') return <LoadingCards />;
  return <MyBookingsView user={user} onSignIn={openSignIn} onBack={() => void navigate(paths.home)} />;
};

export const AccountPage: React.FC = () => {
  const { status, user } = useSession();
  const { openSignIn } = useOutletContext<FrameContext>();
  if (status === 'starting') return <LoadingCards />;
  return <CustomerAccountView user={user} onSignIn={openSignIn} />;
};

export const PrivacyPage: React.FC = () => {
  const { status, user } = useSession();
  const { openSignIn } = useOutletContext<FrameContext>();
  const navigate = useNavigate();
  if (status === 'starting') return <LoadingCards />;
  return <PrivacyConsentCenter user={user} onSignIn={openSignIn} onBack={() => void navigate(paths.home)} />;
};

export const PasswordPage: React.FC = () => {
  const { openSignIn } = useOutletContext<FrameContext>();
  const navigate = useNavigate();
  return (
    <SetPasswordPage
      onSignIn={() => {
        void navigate(paths.home, { replace: true });
        openSignIn();
      }}
    />
  );
};

export const NotFoundPage: React.FC = () => {
  const { t } = useI18n();
  const navigate = useNavigate();
  return (
    <EmptyState
      title={t('ui.notFound.title')}
      text={t('ui.notFound.help')}
      action={{ label: t('app.menu.findCare'), onPress: () => void navigate(paths.home) }}
    />
  );
};

/** A screen that broke. The header and the menu stay, so the person can go on. */
export const BrokenPage: React.FC = () => <ErrorState onRetry={() => window.location.reload()} />;
