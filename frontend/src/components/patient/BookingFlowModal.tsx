import React, { useState, useEffect } from 'react';
import { AlertCircle, ArrowLeft, ArrowRight, Building2, Calendar, CheckCircle2, Clock, RotateCw, Ticket, User } from 'lucide-react';
import confetti from 'canvas-confetti';
import { Slot, Doctor, Clinic, Booking, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { authService } from '../../services/authService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import { Avatar } from '../shared/Avatar';
import { PhoneCodeStep } from '../shared/PhoneCodeStep';

interface BookingFlowModalProps {
  slot: Slot;
  doctor: Doctor;
  clinic: Clinic;
  currentLanguage: LanguageCode;
  onClose: () => void;
  onBookingSuccess: (booking: Booking) => void;
}

const fieldClass =
  'min-h-12 w-full rounded-xl border border-slate-400 bg-white px-3 text-base text-slate-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';

export const BookingFlowModal: React.FC<BookingFlowModalProps> = ({
  slot,
  doctor,
  clinic,
  currentLanguage,
  onClose,
  onBookingSuccess,
}) => {
  const t = TRANSLATIONS[currentLanguage];
  const [holdToken, setHoldToken] = useState<string | null>(null);
  const [holdSecondsLeft, setHoldSecondsLeft] = useState<number>(299); // ~4:59 hold
  const [holdError, setHoldError] = useState<string | null>(null);
  const [isHolding, setIsHolding] = useState<boolean>(true);

  // Only a signed-in patient's own details are filled in. Everyone else starts with empty fields.
  const currentUser = authService.getCurrentUser();
  const patient = currentUser?.role === 'patient' ? currentUser : null;
  const [patientName, setPatientName] = useState<string>(patient?.name ?? '');
  const [patientPhone, setPatientPhone] = useState<string>(patient?.phone ?? '');
  const [patientEmail, setPatientEmail] = useState<string>(patient?.email ?? '');
  const [dpdpConsentAgreed, setDpdpConsentAgreed] = useState<boolean>(false);
  const [formErrors, setFormErrors] = useState<Record<string, string>>({});

  // The checked code. It counts only for the phone number it was sent to.
  const [confirmedCode, setConfirmedCode] = useState<string | null>(null);
  const isPhoneConfirmed = confirmedCode !== null || (patient !== null && patient.phone === patientPhone);

  // Confirmed State
  const [confirmedBooking, setConfirmedBooking] = useState<Booking | null>(null);
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);

  const platformFee = 49;
  const consultFee = slot.price || doctor.consultationFee || 800;
  const totalAmount = consultFee + platformFee;

  useEffect(() => {
    initiateAtomicHold();
  }, [slot.id]);

  useEffect(() => {
    if (!holdToken || holdSecondsLeft <= 0) return;
    const timer = setInterval(() => {
      setHoldSecondsLeft((prev) => {
        if (prev <= 1) {
          clearInterval(timer);
          setHoldError('Slot hold expired. Please re-select a time slot.');
          nativeFeedback.warning();
          return 0;
        }
        return prev - 1;
      });
    }, 1000);

    return () => clearInterval(timer);
  }, [holdToken, holdSecondsLeft]);

  const initiateAtomicHold = async () => {
    setIsHolding(true);
    setHoldError(null);
    const res = await dbService.holdSlot(slot.id, 300);
    setIsHolding(false);
    if (res.success && res.holdToken) {
      setHoldToken(res.holdToken);
      setHoldSecondsLeft(299);
    } else {
      setHoldError(res.error || 'Unable to hold slot. It may have just been booked.');
    }
  };

  const handleConfirm = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!navigator.onLine) {
      setHoldError(t.offlineNoBooking);
      return;
    }
    const errors: Record<string, string> = {};

    const nameVal = validation.name(patientName);
    if (!nameVal.isValid) errors.name = nameVal.error || 'Please enter patient name';

    const phoneVal = validation.phone(patientPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error || 'Please enter a valid 10-digit mobile';
    else if (!isPhoneConfirmed) errors.phone = t.confirmPhoneFirst;

    if (patientEmail && !validation.email(patientEmail).isValid) {
      errors.email = 'Please enter a valid email';
    }

    if (!dpdpConsentAgreed) {
      errors.consent = t.agreeFirst;
    }

    if (Object.keys(errors).length > 0) {
      setFormErrors(errors);
      nativeFeedback.warning();
      return;
    }

    if (!holdToken) {
      setHoldError('Active slot reservation required. Please retry.');
      return;
    }

    setIsSubmitting(true);
    nativeFeedback.tap();

    const result = await dbService.confirmBooking({
      slotId: slot.id,
      holdToken,
      patientName: patientName.trim(),
      patientPhone: patientPhone.trim(),
      patientEmail: patientEmail.trim(),
    });

    setIsSubmitting(false);

    if (result.success && result.booking) {
      setConfirmedBooking(result.booking);
      // The phone number was just checked, so the person can see this booking without a second code.
      if (!patient && confirmedCode && !authService.loginCustomer(patientPhone, confirmedCode).success) {
        authService.registerCustomer({ name: patientName, phone: patientPhone, email: patientEmail });
      }
      nativeFeedback.success();
      try {
        confetti({
          particleCount: 90,
          spread: 70,
          origin: { y: 0.55 },
        });
      } catch (e) {}
    } else {
      setHoldError(result.error || 'Booking confirmation failed.');
      nativeFeedback.error();
    }
  };

  const formatMinutesSeconds = (sec: number) => {
    const m = Math.floor(sec / 60);
    const s = sec % 60;
    return `0${m}:${s < 10 ? '0' : ''}${s}`;
  };

  return (
    <div className="w-full max-w-2xl mx-auto space-y-4 pb-12 animate-in fade-in-50 duration-200">
      {/* Top App Bar with Back Navigation */}
      <div className="flex items-center justify-between bg-white border border-[#c3c6d6]/60 rounded-2xl px-4 py-3 shadow-xs">
        <button
          onClick={() => {
            onClose();
            nativeFeedback.tap();
          }}
          className="flex items-center space-x-2 text-slate-700 hover:text-[#003d9b] font-bold text-xs transition-colors cursor-pointer"
        >
          <ArrowLeft className="w-4 h-4 text-[#003d9b]" />
          <span>Back</span>
        </button>

        <h2 className="text-sm font-extrabold text-[#0b1c30]">
          {confirmedBooking ? 'Booking Status' : 'Review Booking'}
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
          Instant OPD
        </span>
      </div>

      {confirmedBooking ? (
        /* Confirmed Screen */
        <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-6 text-center space-y-5 shadow-xs">
          <div className="w-20 h-20 rounded-full bg-emerald-50 text-emerald-600 border-2 border-emerald-200 flex items-center justify-center mx-auto shadow-lg shadow-emerald-500/10">
            <CheckCircle2 className="w-11 h-11" />
          </div>

          <div>
            <h3 className="text-2xl font-extrabold text-[#0b1c30] tracking-tight">Booking Confirmed!</h3>
            <p className="text-xs text-slate-500 font-medium mt-1">
              Your appointment has been successfully scheduled.
            </p>
          </div>

          {/* Serial Number Pass Card */}
          <div className="bg-[#eff4ff] border-2 border-[#003d9b]/30 rounded-2xl p-6 text-center space-y-2 shadow-xs">
            <span className="text-xs font-bold uppercase tracking-wider text-[#003d9b]">Your Serial Number</span>
            <p className="text-4xl font-extrabold text-[#003d9b] font-mono tracking-tight">
              {confirmedBooking.serialNumber}
            </p>
            <p className="text-xs text-slate-500 font-medium">Please show this serial number at the clinic reception.</p>
          </div>

          {/* Appointment Summary Box */}
          <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 text-left space-y-2.5 text-xs text-slate-700">
            <div className="flex items-center justify-between border-b border-slate-200 pb-2">
              <span className="font-bold text-sm text-[#0b1c30]">{doctor.name}</span>
              <span className="text-emerald-700 font-extrabold bg-emerald-50 px-2 py-0.5 rounded-md border border-emerald-200">
                Token #{confirmedBooking.queueToken}
              </span>
            </div>
            <div className="flex items-center space-x-2 text-slate-600">
              <Building2 className="w-4 h-4 text-[#003d9b] shrink-0" />
              <span className="truncate">{clinic.name} &bull; {clinic.area}</span>
            </div>
            <div className="flex items-center space-x-2 text-slate-600">
              <Calendar className="w-4 h-4 text-[#003d9b] shrink-0" />
              <span>{slot.date ? `${slot.date}` : 'Today'} &bull; {slot.startTime}</span>
            </div>
            <div className="flex items-center space-x-2 text-slate-600">
              <User className="w-4 h-4 text-[#003d9b] shrink-0" />
              <span>Patient: <strong>{confirmedBooking.patientName}</strong> ({confirmedBooking.patientPhone})</span>
            </div>
          </div>

          {/* Action Buttons */}
          <div className="space-y-2.5 pt-2">
            <button
              onClick={() => {
                onBookingSuccess(confirmedBooking);
              }}
              className="w-full bg-[#003d9b] hover:bg-[#002d73] text-white font-bold py-3.5 rounded-2xl text-xs flex items-center justify-center space-x-2 shadow-lg shadow-[#003d9b]/25 active:scale-95 transition-all cursor-pointer"
            >
              <Ticket className="w-4 h-4" />
              <span>View Appointment Details &amp; Live Queue</span>
            </button>
            <button
              onClick={onClose}
              className="w-full bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold py-2.5 rounded-2xl text-xs transition-colors cursor-pointer"
            >
              Back to Home
            </button>
          </div>
        </div>
      ) : (
        /* Review Booking Details Screen */
        <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 space-y-4 shadow-xs">
          {/* Slot Held Timer Banner */}
          <div className="bg-[#7C3AED]/10 border border-[#7C3AED]/30 rounded-2xl px-4 py-3 flex items-center justify-between text-xs text-[#7C3AED] font-semibold">
            <div className="flex items-center space-x-2">
              <Clock className="w-4 h-4 animate-pulse" />
              <span>
                {isHolding ? 'Holding slot exclusively for you...' : `Slot held for ${formatMinutesSeconds(holdSecondsLeft)}`}
              </span>
            </div>
            <span className="bg-[#7C3AED] text-white text-[10px] font-extrabold px-2.5 py-0.5 rounded-full">
              HELD
            </span>
          </div>

          {holdError && (
            <div className="bg-rose-50 border border-rose-200 p-3.5 rounded-2xl text-xs text-rose-800 flex items-start space-x-2">
              <AlertCircle className="w-4 h-4 text-rose-600 shrink-0 mt-0.5" />
              <div className="flex-1">
                <span className="font-bold">Hold Notice: </span>
                <span>{holdError}</span>
                <button
                  type="button"
                  onClick={initiateAtomicHold}
                  className="block mt-1 text-xs text-[#003d9b] underline font-bold"
                >
                  Retry Slot Hold
                </button>
              </div>
            </div>
          )}

          {/* Doctor & Clinic Summary Card */}
          <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 flex items-center space-x-4">
            <Avatar name={doctor.name} className="w-16 h-16 rounded-2xl text-lg" />
            <div className="flex-1 min-w-0">
              <div className="flex items-center space-x-1.5">
                <span className="text-[10px] font-extrabold uppercase tracking-wider text-emerald-700 bg-emerald-50 px-2 py-0.5 rounded-md border border-emerald-200">
                  Verified Chamber
                </span>
              </div>
              <h4 className="text-sm font-extrabold text-[#0b1c30] mt-1 truncate">{doctor.name}</h4>
              <p className="text-xs text-slate-500 truncate">{doctor.specialization}</p>
              <p className="text-xs text-[#003d9b] font-semibold truncate mt-0.5">{clinic.name} &bull; {clinic.area}</p>
            </div>
          </div>

          {/* Appointment Schedule Time Card */}
          <div className="bg-[#eff4ff] border border-[#d3e4fe] rounded-2xl p-3.5 flex items-center justify-between text-xs">
            <div className="flex items-center space-x-3">
              <div className="w-11 h-11 rounded-xl bg-[#003d9b] text-white flex items-center justify-center shrink-0 shadow-xs">
                <Calendar className="w-5 h-5" aria-hidden="true" />
              </div>
              <div>
                <span className="font-bold text-[#0b1c30] block text-xs sm:text-sm">
                  {slot.date ? `${slot.date}` : 'Today'}, {slot.startTime}
                </span>
                <span className="text-[11px] text-slate-500">In-Chamber OPD Consultation</span>
              </div>
            </div>
          </div>

          {/* Patient Details Form */}
          <form onSubmit={handleConfirm} noValidate className="space-y-3.5 text-xs">
            <div>
              <label htmlFor="booking-name" className="block text-sm text-slate-800 font-bold mb-1">{t.fullName}</label>
              <input
                id="booking-name"
                type="text"
                autoComplete="name"
                value={patientName}
                onChange={(e) => {
                  setPatientName(e.target.value);
                  if (formErrors.name) setFormErrors({ ...formErrors, name: '' });
                }}
                aria-invalid={formErrors.name ? true : undefined}
                aria-describedby={formErrors.name ? 'booking-name-error' : undefined}
                className={fieldClass}
              />
              {formErrors.name && <p id="booking-name-error" role="alert" className="text-sm text-rose-700 font-semibold mt-1">{formErrors.name}</p>}
            </div>

            <PhoneCodeStep
              t={t}
              phone={patientPhone}
              onPhoneChange={(phone) => {
                setPatientPhone(phone);
                setConfirmedCode(null);
                if (formErrors.phone) setFormErrors({ ...formErrors, phone: '' });
              }}
              isConfirmed={isPhoneConfirmed}
              onConfirmed={(code) => {
                setConfirmedCode(code);
                setFormErrors({ ...formErrors, phone: '' });
              }}
              error={formErrors.phone || undefined}
            />

            <div>
              <label htmlFor="booking-email" className="block text-sm text-slate-800 font-bold mb-1">{t.emailOptional}</label>
              <input
                id="booking-email"
                type="email"
                autoComplete="email"
                value={patientEmail}
                onChange={(e) => {
                  setPatientEmail(e.target.value);
                  if (formErrors.email) setFormErrors({ ...formErrors, email: '' });
                }}
                aria-invalid={formErrors.email ? true : undefined}
                aria-describedby={formErrors.email ? 'booking-email-error' : undefined}
                className={fieldClass}
              />
              {formErrors.email && <p id="booking-email-error" role="alert" className="text-sm text-rose-700 font-semibold mt-1">{formErrors.email}</p>}
            </div>

            {/* Price Breakdown */}
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 space-y-2 text-xs">
              <div className="flex justify-between text-slate-600">
                <span>Consultation Fee</span>
                <span className="font-semibold text-slate-800">₹{consultFee}</span>
              </div>
              <div className="flex justify-between text-slate-600">
                <span>Digital Platform Token Fee</span>
                <span className="font-semibold text-slate-800">₹{platformFee}</span>
              </div>
              <div className="flex justify-between border-t border-slate-200 pt-2 font-extrabold text-sm text-[#0b1c30]">
                <span>Total to Pay at Clinic</span>
                <span className="text-[#003d9b]">₹{totalAmount}</span>
              </div>
            </div>

            {/* DPDP Act Consent Checkbox */}
            <div className="bg-slate-50 border border-slate-200 p-3.5 rounded-2xl space-y-1">
              <label className="flex min-h-12 items-center space-x-2.5 cursor-pointer">
                <input
                  type="checkbox"
                  checked={dpdpConsentAgreed}
                  onChange={(e) => setDpdpConsentAgreed(e.target.checked)}
                  className="h-6 w-6 shrink-0 rounded border-slate-400 text-[#003d9b] focus:ring-[#003d9b]"
                />
                <span className="text-sm text-slate-700 leading-snug">
                  I agree to the <strong>DPDP Act 2023</strong> data policy for OPD token generation &amp; queue tracking.
                </span>
              </label>
              {formErrors.consent && <p role="alert" className="text-sm text-rose-700 font-semibold">{formErrors.consent}</p>}
            </div>

            {/* Confirm Action Button */}
            <button
              type="submit"
              disabled={isSubmitting || !holdToken || holdSecondsLeft <= 0}
              className="w-full bg-[#003d9b] hover:bg-[#002d73] disabled:opacity-50 text-white font-bold py-3.5 rounded-2xl text-xs flex items-center justify-center space-x-2 shadow-lg shadow-[#003d9b]/25 active:scale-95 transition-all cursor-pointer"
            >
              {isSubmitting ? (
                <RotateCw className="w-4 h-4 animate-spin" />
              ) : (
                <>
                  <span>Confirm Booking</span>
                  <ArrowRight className="w-4 h-4" />
                </>
              )}
            </button>
          </form>
        </div>
      )}
    </div>
  );
};
