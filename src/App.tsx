import React, { useState } from 'react';
import { PortalRole, LanguageCode, Clinic, Doctor, Slot, Booking } from './types';
import { NativeAppShell } from './components/pwa/NativeAppShell';
import { PatientHome } from './components/patient/PatientHome';
import { ClinicDetailView } from './components/patient/ClinicDetailView';
import { DoctorDetailView } from './components/patient/DoctorDetailView';
import { BookingFlowModal } from './components/patient/BookingFlowModal';
import { MyBookingsView } from './components/patient/MyBookingsView';
import { DoctorPortal } from './components/doctor/DoctorPortal';
import { ClinicPortal } from './components/clinic/ClinicPortal';
import { AdminPortal } from './components/admin/AdminPortal';
import { PrivacyConsentCenter } from './components/privacy/PrivacyConsentCenter';
import { OfflineDiagnosticsModal } from './components/pwa/OfflineDiagnosticsModal';
import { nativeFeedback } from './services/nativeFeedback';

export default function App() {
  const [currentRole, setCurrentRole] = useState<PortalRole>('patient');
  const [currentLanguage, setCurrentLanguage] = useState<LanguageCode>('en');

  // Patient Sub-view State
  const [patientView, setPatientView] = useState<'home' | 'clinic_detail' | 'doctor_detail' | 'my_bookings' | 'privacy'>('home');
  const [selectedClinic, setSelectedClinic] = useState<Clinic | null>(null);
  const [selectedDoctor, setSelectedDoctor] = useState<Doctor | null>(null);
  const [selectedSlot, setSelectedSlot] = useState<Slot | null>(null);

  // Modals
  const [showBookingModal, setShowBookingModal] = useState<boolean>(false);
  const [showDiagnosticsModal, setShowDiagnosticsModal] = useState<boolean>(false);
  const [showPrivacyModal, setShowPrivacyModal] = useState<boolean>(false);

  // --- NAVIGATION HANDLERS ---
  const handleSelectClinic = (clinic: Clinic) => {
    setSelectedClinic(clinic);
    setPatientView('clinic_detail');
  };

  const handleSelectDoctor = (doctor: Doctor, clinic: Clinic) => {
    setSelectedDoctor(doctor);
    setSelectedClinic(clinic);
    setPatientView('doctor_detail');
  };

  const handleBookSlot = (slot: Slot) => {
    setSelectedSlot(slot);
    setShowBookingModal(true);
  };

  const handleBookingSuccess = (booking: Booking) => {
    setPatientView('my_bookings');
  };

  const handleRoleChange = (role: PortalRole) => {
    setCurrentRole(role);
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
      onOpenDiagnostics={() => setShowDiagnosticsModal(true)}
      onOpenPrivacy={() => {
        if (currentRole === 'patient') {
          setPatientView('privacy');
        } else {
          setShowPrivacyModal(true);
        }
      }}
    >
      {/* 1. PATIENT DISCOVERY & BOOKING PORTAL */}
      {currentRole === 'patient' && (
        <>
          {patientView === 'home' && (
            <PatientHome
              currentLanguage={currentLanguage}
              onSelectClinic={handleSelectClinic}
              onSelectDoctor={handleSelectDoctor}
              onOpenMyBookings={() => setPatientView('my_bookings')}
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

          {patientView === 'my_bookings' && (
            <MyBookingsView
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
        </>
      )}

      {/* 2. DOCTOR CHAMBER PORTAL */}
      {currentRole === 'doctor' && (
        <DoctorPortal currentLanguage={currentLanguage} />
      )}

      {/* 3. CLINIC FRONT-DESK PORTAL */}
      {currentRole === 'clinic' && (
        <ClinicPortal currentLanguage={currentLanguage} />
      )}

      {/* 4. ROOT ADMIN GOVERNANCE PORTAL */}
      {currentRole === 'admin' && (
        <AdminPortal currentLanguage={currentLanguage} />
      )}

      {/* MODAL 1: Atomic Booking Hold & Checkout */}
      {showBookingModal && selectedSlot && selectedDoctor && selectedClinic && (
        <BookingFlowModal
          slot={selectedSlot}
          doctor={selectedDoctor}
          clinic={selectedClinic}
          currentLanguage={currentLanguage}
          onClose={() => {
            setShowBookingModal(false);
            setSelectedSlot(null);
          }}
          onBookingSuccess={handleBookingSuccess}
        />
      )}

      {/* MODAL 2: PWA Offline Diagnostics & Storage Inspector */}
      {showDiagnosticsModal && (
        <OfflineDiagnosticsModal
          onClose={() => setShowDiagnosticsModal(false)}
        />
      )}

      {/* MODAL 3: DPDP Privacy Center for other roles */}
      {showPrivacyModal && (
        <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex items-center justify-center p-3 sm:p-4 overflow-y-auto">
          <div className="bg-slate-900 border border-slate-800 rounded-3xl w-full max-w-lg p-5 text-slate-100 shadow-2xl relative my-auto">
            <PrivacyConsentCenter
              currentLanguage={currentLanguage}
              onBack={() => setShowPrivacyModal(false)}
            />
          </div>
        </div>
      )}
    </NativeAppShell>
  );
}
