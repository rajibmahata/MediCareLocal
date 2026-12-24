import React, { useState } from 'react';
import { PortalRole, LanguageCode, Clinic, Doctor, Slot, Booking } from './types';
import { NativeAppShell } from './components/pwa/NativeAppShell';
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
import { OfflineDiagnosticsModal } from './components/pwa/OfflineDiagnosticsModal';
import { nativeFeedback } from './services/nativeFeedback';

export default function App() {
  const [currentRole, setCurrentRole] = useState<PortalRole>('patient');
  const [currentLanguage, setCurrentLanguage] = useState<LanguageCode>('en');

  // Patient Sub-view State (All integrated in-flow views, no popups)
  const [patientView, setPatientView] = useState<
    'home' | 'clinic_detail' | 'doctor_detail' | 'review_booking' | 'my_bookings' | 'account' | 'privacy' | 'diagnostics'
  >('home');
  const [selectedClinic, setSelectedClinic] = useState<Clinic | null>(null);
  const [selectedDoctor, setSelectedDoctor] = useState<Doctor | null>(null);
  const [selectedSlot, setSelectedSlot] = useState<Slot | null>(null);

  // Global overlay-free screens
  const [isDiagnosticsOpen, setIsDiagnosticsOpen] = useState<boolean>(false);
  const [isPrivacyOpen, setIsPrivacyOpen] = useState<boolean>(false);

  // --- NAVIGATION HANDLERS ---
  const handleSelectClinic = (clinic: Clinic) => {
    setSelectedClinic(clinic);
    setPatientView('clinic_detail');
    setIsDiagnosticsOpen(false);
    setIsPrivacyOpen(false);
  };

  const handleSelectDoctor = (doctor: Doctor, clinic: Clinic) => {
    setSelectedDoctor(doctor);
    setSelectedClinic(clinic);
    setPatientView('doctor_detail');
    setIsDiagnosticsOpen(false);
    setIsPrivacyOpen(false);
  };

  const handleBookSlot = (slot: Slot) => {
    setSelectedSlot(slot);
    setPatientView('review_booking');
    setIsDiagnosticsOpen(false);
    setIsPrivacyOpen(false);
  };

  const handleBookingSuccess = (booking: Booking) => {
    setSelectedSlot(null);
    setPatientView('my_bookings');
  };

  const handleRoleChange = (role: PortalRole) => {
    setCurrentRole(role);
    setIsDiagnosticsOpen(false);
    setIsPrivacyOpen(false);
    if (role === 'patient') {
      setPatientView('home');
    }
  };

  return (
    <NativeAppShell
      currentRole={currentRole}
      onRoleChange={handleRoleChange}
      currentLanguage={currentLanguage}
      onLanguageChange={setCurrentLanguage}
      onOpenDiagnostics={() => {
        setIsDiagnosticsOpen(true);
        setIsPrivacyOpen(false);
        nativeFeedback.tap();
      }}
      onOpenPrivacy={() => {
        setIsPrivacyOpen(true);
        setIsDiagnosticsOpen(false);
        nativeFeedback.tap();
      }}
    >
      {/* 1. Global Diagnostics Screen (Rendered In-Flow) */}
      {isDiagnosticsOpen ? (
        <OfflineDiagnosticsModal onClose={() => setIsDiagnosticsOpen(false)} />
      ) : isPrivacyOpen ? (
        /* 2. Global Privacy Screen (Rendered In-Flow) */
        <PrivacyConsentCenter
          currentLanguage={currentLanguage}
          onBack={() => setIsPrivacyOpen(false)}
        />
      ) : (
        <>
          {/* PATIENT PORTAL IN-FLOW NAVIGATION */}
          {currentRole === 'patient' && (
            <>
              {patientView === 'home' && (
                <PatientHome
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
                  currentLanguage={currentLanguage}
                  onBack={() => setPatientView('home')}
                />
              )}

              {patientView === 'account' && (
                <CustomerAccountView
                  currentLanguage={currentLanguage}
                  onBack={() => setPatientView('home')}
                />
              )}

              {patientView === 'privacy' && (
                <PrivacyConsentCenter
                  currentLanguage={currentLanguage}
                  onBack={() => setPatientView('home')}
                />
              )}

              {patientView === 'diagnostics' && (
                <OfflineDiagnosticsModal onClose={() => setPatientView('home')} />
              )}
            </>
          )}

          {/* DOCTOR CHAMBER PORTAL */}
          {currentRole === 'doctor' && (
            <DoctorPortal currentLanguage={currentLanguage} />
          )}

          {/* CLINIC FRONT-DESK PORTAL */}
          {currentRole === 'clinic' && (
            <ClinicPortal currentLanguage={currentLanguage} />
          )}

          {/* ROOT ADMIN GOVERNANCE PORTAL */}
          {currentRole === 'admin' && (
            <AdminPortal currentLanguage={currentLanguage} />
          )}
        </>
      )}
    </NativeAppShell>
  );
}
