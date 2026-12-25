import React from 'react';
import { useNavigate, useOutletContext, useParams, useSearchParams } from 'react-router';
import { SetPasswordPage } from '../components/auth/SetPasswordPage';
import { BookingFlowModal } from '../components/patient/BookingFlowModal';
import { ClinicDetailView } from '../components/patient/ClinicDetailView';
import { CustomerAccountView } from '../components/patient/CustomerAccountView';
import { DoctorDetailView } from '../components/patient/DoctorDetailView';
import { MyBookingsView } from '../components/patient/MyBookingsView';
import { PatientHome } from '../components/patient/PatientHome';
import { PrivacyConsentCenter } from '../components/privacy/PrivacyConsentCenter';
import { useClinic, useSlots } from '../features/search/hooks';
import { EmptyState, ErrorState, LoadingCards } from '../shared/components/ScreenState';
import { useI18n } from '../shared/i18n/useI18n';
import { Loaded } from '../shared/query/Loaded';
import { useSession } from '../shared/session/session';
import type { FrameContext } from './AppFrame';
import { paths } from './paths';

// Each page connects an address to a screen. The screens know nothing about addresses.

export const HomePage: React.FC = () => {
  const navigate = useNavigate();
  return (
    <PatientHome
      onSelectClinic={(clinic) => void navigate(paths.clinic(clinic.id))}
      onSelectDoctor={(doctor, clinic) => void navigate(paths.doctor(clinic.id, doctor.id))}
      onOpenMyBookings={() => void navigate(paths.bookings)}
      onOpenAccount={() => void navigate(paths.account)}
    />
  );
};

export const ClinicPage: React.FC = () => {
  const { clinicId = '' } = useParams();
  const navigate = useNavigate();
  return (
    <Loaded query={useClinic(clinicId)}>
      {({ clinic, doctors }) => (
        <ClinicDetailView
          clinic={clinic}
          doctors={doctors}
          onBack={() => void navigate(paths.home)}
          onSelectDoctor={(doctor) => void navigate(paths.doctor(clinic.id, doctor.id))}
        />
      )}
    </Loaded>
  );
};

export const DoctorPage: React.FC = () => {
  const { clinicId = '', doctorId = '' } = useParams();
  const navigate = useNavigate();
  return (
    <Loaded query={useClinic(clinicId)}>
      {({ clinic, doctors }) => {
        const doctor = doctors.find((d) => d.id === doctorId);
        if (!doctor) return <NotFoundPage />;
        return (
          <DoctorDetailView
            doctor={doctor}
            clinic={clinic}
            onBack={() => void navigate(paths.clinic(clinicId))}
            onBookSlot={(slot) => void navigate(paths.book(clinicId, doctorId, slot.id, slot.date))}
          />
        );
      }}
    </Loaded>
  );
};

export const BookingPage: React.FC = () => {
  const { clinicId = '', doctorId = '', slotId = '' } = useParams();
  const [search] = useSearchParams();
  const navigate = useNavigate();
  const clinicQuery = useClinic(clinicId);
  const slotsQuery = useSlots({ clinicId, doctorId, date: search.get('date') ?? '' });
  return (
    <Loaded query={clinicQuery}>
      {({ clinic, doctors }) => (
        <Loaded query={slotsQuery}>
          {(slots) => {
            const doctor = doctors.find((d) => d.id === doctorId);
            const slot = slots.find((s) => s.id === slotId);
            if (!doctor || !slot) return <NotFoundPage />;
            return (
              <BookingFlowModal
                slot={slot}
                doctor={doctor}
                clinic={clinic}
                onClose={() => void navigate(paths.doctor(clinicId, doctorId), { replace: true })}
                onBookingSuccess={() => void navigate(paths.bookings, { replace: true })}
              />
            );
          }}
        </Loaded>
      )}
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
