import React, { useEffect, useRef, useState } from 'react';
import type { LanguageCode, Clinic, Doctor, Slot } from './types';
import { NativeAppShell, type PatientTab } from './components/pwa/NativeAppShell';
import { PatientHome } from './components/patient/PatientHome';
import { ClinicDetailView } from './components/patient/ClinicDetailView';
import { DoctorDetailView } from './components/patient/DoctorDetailView';
import { BookingFlowModal } from './components/patient/BookingFlowModal';
import { MyBookingsView } from './components/patient/MyBookingsView';
import { CustomerAccountView } from './components/patient/CustomerAccountView';
import { DoctorPortal } from './components/doctor/DoctorPortal';
import { ClinicPortal } from './components/clinic/ClinicPortal';
import { AdminPortal } from './components/admin/AdminPortal';
import { PrivacyConsentCenter } from './components/privacy/PrivacyConsentCenter';
import { authService, type UserProfile } from './services/authService';
import { nativeFeedback } from './services/nativeFeedback';

type PatientView = PatientTab | 'clinic_detail' | 'doctor_detail' | 'review_booking';

export default function App() {
  const [user, setUser] = useState<UserProfile | null>(authService.getCurrentUser());
  const [currentLanguage, setCurrentLanguage] = useState<LanguageCode>('en');

  // Patient Sub-view State (All integrated in-flow views, no popups)
  const [patientView, setPatientView] = useState<PatientView>('home');
  const [selectedClinic, setSelectedClinic] = useState<Clinic | null>(null);
  const [selectedDoctor, setSelectedDoctor] = useState<Doctor | null>(null);
  const [selectedSlot, setSelectedSlot] = useState<Slot | null>(null);

  // Global overlay-free screens
  const [isPrivacyOpen, setIsPrivacyOpen] = useState<boolean>(false);
  const [isSignInOpen, setIsSignInOpen] = useState<boolean>(false);
  const userId = useRef<string | null>(user?.id ?? null);

  useEffect(
    () =>
      authService.subscribe((next) => {
        // The next person on this device must not land on the previous person's screen.
        // A visitor who signs in while booking stays where they are.
        const personLeft = userId.current !== null && userId.current !== (next?.id ?? null);
        userId.current = next?.id ?? null;
        setUser(next);
        if (personLeft) {
          setPatientView('home');
          setSelectedSlot(null);
          setIsPrivacyOpen(false);
        }
      }),
    [],
  );

  // --- NAVIGATION HANDLERS ---
  const handleSelectClinic = (clinic: Clinic) => {
    setSelectedClinic(clinic);
    setPatientView('clinic_detail');
    setIsPrivacyOpen(false);
  };

  const handleSelectDoctor = (doctor: Doctor, clinic: Clinic) => {
    setSelectedDoctor(doctor);
    setSelectedClinic(clinic);
    setPatientView('doctor_detail');
    setIsPrivacyOpen(false);
  };

  const handleBookSlot = (slot: Slot) => {
    setSelectedSlot(slot);
    setPatientView('review_booking');
    setIsPrivacyOpen(false);
  };

  const handleBookingSuccess = () => {
    setSelectedSlot(null);
    setPatientView('my_bookings');
  };

  const handlePatientTab = (tab: PatientTab) => {
    setIsPrivacyOpen(false);
    setSelectedSlot(null);
    setPatientView(tab);
  };

  const isPatient = !user || user.role === 'patient';
  const patientTab: PatientTab | null =
    isPrivacyOpen || patientView === 'clinic_detail' || patientView === 'doctor_detail' || patientView === 'review_booking'
      ? null
      : patientView;

  return (
    <NativeAppShell
      user={user}
      patientTab={patientTab}
      onPatientTab={handlePatientTab}
      isBooking={isPatient && !isPrivacyOpen && patientView === 'review_booking'}
      currentLanguage={currentLanguage}
      onLanguageChange={setCurrentLanguage}
      onOpenPrivacy={() => {
        setIsPrivacyOpen(true);
        nativeFeedback.tap();
      }}
      isSignInOpen={isSignInOpen}
      onSignInOpenChange={setIsSignInOpen}
    >
      {isPrivacyOpen ? (
        <PrivacyConsentCenter
          key={user?.id ?? 'visitor'}
          currentLanguage={currentLanguage}
          user={user}
          onSignIn={() => setIsSignInOpen(true)}
          onBack={() => setIsPrivacyOpen(false)}
        />
      ) : (
        <>
          {/* PATIENT PORTAL IN-FLOW NAVIGATION */}
          {isPatient && (
            <>
              {patientView === 'home' && (
                <PatientHome
                  key={user?.id ?? 'visitor'}
                  user={user}
                  currentLanguage={currentLanguage}
                  onSelectClinic={handleSelectClinic}
                  onSelectDoctor={handleSelectDoctor}
                  onOpenMyBookings={() => setPatientView('my_bookings')}
                  onOpenAccount={() => setPatientView('account')}
                />
              )}

              {patientView === 'clinic_detail' && selectedClinic && (
                <ClinicDetailView
                  clinic={selectedClinic}
                  currentLanguage={currentLanguage}
                  onBack={() => setPatientView('home')}
                  onSelectDoctor={handleSelectDoctor}
                />
              )}

              {patientView === 'doctor_detail' && selectedDoctor && selectedClinic && (
                <DoctorDetailView
                  doctor={selectedDoctor}
                  clinic={selectedClinic}
                  currentLanguage={currentLanguage}
                  onBack={() => setPatientView('clinic_detail')}
                  onBookSlot={handleBookSlot}
                />
              )}

              {patientView === 'review_booking' && selectedSlot && selectedDoctor && selectedClinic && (
                <BookingFlowModal
                  slot={selectedSlot}
                  doctor={selectedDoctor}
                  clinic={selectedClinic}
                  currentLanguage={currentLanguage}
                  onClose={() => {
                    setPatientView('doctor_detail');
                    setSelectedSlot(null);
                  }}
                  onBookingSuccess={handleBookingSuccess}
                />
              )}

              {patientView === 'my_bookings' && (
                <MyBookingsView
                  key={user?.id ?? 'visitor'}
                  user={user}
                  onSignIn={() => setIsSignInOpen(true)}
                  currentLanguage={currentLanguage}
                  onBack={() => setPatientView('home')}
                />
              )}

              {patientView === 'account' && (
                <CustomerAccountView
                  key={user?.id ?? 'visitor'}
                  user={user}
                  onSignIn={() => setIsSignInOpen(true)}
                  currentLanguage={currentLanguage}
                />
              )}
            </>
          )}

          {/* DOCTOR CHAMBER PORTAL */}
          {user?.role === 'doctor' && (
            <DoctorPortal key={user.id} doctorId={user.id} />
          )}

          {/* CLINIC FRONT-DESK PORTAL */}
          {user?.role === 'clinic' && (
            <ClinicPortal key={user.id} clinicId={user.id} currentLanguage={currentLanguage} />
          )}

          {/* ROOT ADMIN GOVERNANCE PORTAL */}
          {user?.role === 'admin' && (
            <AdminPortal key={user.id} adminId={user.id} currentLanguage={currentLanguage} />
          )}
        </>
      )}
    </NativeAppShell>
  );
}
