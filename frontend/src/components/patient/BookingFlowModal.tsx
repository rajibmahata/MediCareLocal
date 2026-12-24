import React, { useState, useEffect } from 'react';
import { AlertCircle, ArrowLeft, Building2, Calendar, CheckCircle2, Ticket, User } from 'lucide-react';
import confetti from 'canvas-confetti';
import { Slot, Doctor, Clinic, Booking } from '../../types';
import { dbService } from '../../services/db';
import { authService } from '../../services/authService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import { Avatar } from '../../shared/components/Avatar';
import { PhoneCodeStep } from '../shared/PhoneCodeStep';
import { Button } from '../../shared/components/Button';
import { HoldTimer } from '../../shared/components/HoldTimer';
import { TextField } from '../../shared/components/TextField';
import { useI18n } from '../../shared/i18n/useI18n';

interface BookingFlowModalProps {
  slot: Slot;
  doctor: Doctor;
  clinic: Clinic;
  onClose: () => void;
  onBookingSuccess: (booking: Booking) => void;
}

export const BookingFlowModal: React.FC<BookingFlowModalProps> = ({
  slot,
  doctor,
  clinic,
  onClose,
  onBookingSuccess,
}) => {
  const { t, format } = useI18n();
  const [holdToken, setHoldToken] = useState<string | null>(null);
  const [holdEndsAt, setHoldEndsAt] = useState<number | null>(null);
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

  const initiateAtomicHold = async () => {
    setIsHolding(true);
    setHoldError(null);
    const res = await dbService.holdSlot(slot.id, 300);
    setIsHolding(false);
    if (res.success && res.holdToken && res.expiresAt) {
      setHoldToken(res.holdToken);
      setHoldEndsAt(res.expiresAt);
    } else {
      setHoldError(res.error || t('common.error.holdFailed'));
    }
  };

  const handleConfirm = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!navigator.onLine) {
      setHoldError(t('patient.booking.offline'));
      return;
    }
    const errors: Record<string, string> = {};

    const nameVal = validation.name(patientName);
    if (!nameVal.isValid) errors.name = nameVal.error;

    const phoneVal = validation.phone(patientPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error;
    else if (!isPhoneConfirmed) errors.phone = t('patient.booking.confirmPhoneFirst');

    if (patientEmail && !validation.email(patientEmail).isValid) {
      errors.email = t('common.validation.emailInvalid');
    }

    if (!dpdpConsentAgreed) {
      errors.consent = t('patient.booking.agreeFirst');
    }

    if (Object.keys(errors).length > 0) {
      setFormErrors(errors);
      nativeFeedback.warning();
      return;
    }

    if (!holdToken) {
      setHoldError(t('common.error.holdExpired'));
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
      } catch {}
    } else {
      setHoldError(result.error || t('patient.booking.failed'));
      nativeFeedback.error();
    }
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
          <span>{t('common.action.back')}</span>
        </button>

        <h2 className="text-sm font-extrabold text-[#0b1c30]">
          {confirmedBooking ? t('patient.booking.statusTitle') : t('patient.booking.reviewTitle')}
        </h2>

        <span className="text-[10px] font-bold uppercase tracking-wider text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full border border-emerald-200">
          {t('patient.booking.instant')}
        </span>
      </div>

      {confirmedBooking ? (
        /* Confirmed Screen */
        <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-6 text-center space-y-5 shadow-xs">
          <div className="w-20 h-20 rounded-full bg-emerald-50 text-emerald-700 border-2 border-emerald-200 flex items-center justify-center mx-auto shadow-lg shadow-emerald-500/10">
            <CheckCircle2 className="w-11 h-11" />
          </div>

          <div>
            <h3 className="text-2xl font-extrabold text-[#0b1c30] tracking-tight">{t('patient.booking.confirmed')}</h3>
            <p className="text-xs text-slate-600 font-medium mt-1">
              {t('patient.booking.confirmedAbout')}
            </p>
          </div>

          {/* Serial Number Pass Card */}
          <div className="bg-[#eff4ff] border-2 border-[#003d9b]/30 rounded-2xl p-6 text-center space-y-2 shadow-xs">
            <span className="text-xs font-bold uppercase tracking-wider text-[#003d9b]">{t('patient.booking.serial')}</span>
            <p className="text-4xl font-extrabold text-[#003d9b] font-mono tracking-tight">
              {confirmedBooking.serialNumber}
            </p>
            <p className="text-xs text-slate-600 font-medium">{t('patient.booking.showSerial')}</p>
          </div>

          {/* Appointment Summary Box */}
          <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 text-left space-y-2.5 text-xs text-slate-700">
            <div className="flex items-center justify-between border-b border-slate-200 pb-2">
              <span className="font-bold text-sm text-[#0b1c30]">{doctor.name}</span>
              <span className="text-emerald-700 font-extrabold bg-emerald-50 px-2 py-0.5 rounded-md border border-emerald-200">
                {t('common.label.token', { number: confirmedBooking.queueToken })}
              </span>
            </div>
            <div className="flex items-center space-x-2 text-slate-600">
              <Building2 className="w-4 h-4 text-[#003d9b] shrink-0" />
              <span className="truncate">{clinic.name} &bull; {clinic.area}</span>
            </div>
            <div className="flex items-center space-x-2 text-slate-600">
              <Calendar className="w-4 h-4 text-[#003d9b] shrink-0" />
              <span>{slot.date ? format.date(slot.date) : t('common.label.today')} &bull; {format.time(slot.startTime)}</span>
            </div>
            <div className="flex items-center space-x-2 text-slate-600">
              <User className="w-4 h-4 text-[#003d9b] shrink-0" />
              <span>{t('common.label.patient')} <strong>{confirmedBooking.patientName}</strong> ({confirmedBooking.patientPhone})</span>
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
              <span>{t('patient.booking.seeBookings')}</span>
            </button>
            <button
              onClick={onClose}
              className="w-full bg-slate-100 hover:bg-slate-200 text-slate-700 font-bold py-2.5 rounded-2xl text-xs transition-colors cursor-pointer"
            >
              {t('patient.booking.backToDoctor')}
            </button>
          </div>
        </div>
      ) : (
        /* Review Booking Details Screen */
        <div className="bg-white border border-[#c3c6d6]/60 rounded-3xl p-5 sm:p-6 space-y-4 shadow-xs">
          {/* Slot Held Timer Banner */}
          {isHolding && <p role="status" className="text-sm font-semibold text-status-held-text">{t('patient.booking.holding')}</p>}
          {holdEndsAt !== null && (
            <HoldTimer
              endsAt={holdEndsAt}
              onEnd={() => {
                setHoldToken(null);
                nativeFeedback.warning();
              }}
              onChooseAgain={onClose}
            />
          )}

          {holdError && (
            <div className="bg-rose-50 border border-rose-200 p-3.5 rounded-2xl text-xs text-rose-800 flex items-start space-x-2">
              <AlertCircle className="w-4 h-4 text-rose-700 shrink-0 mt-0.5" />
              <div className="flex-1">
                <span className="font-bold">{t('patient.booking.notice')} </span>
                <span>{holdError}</span>
                <button
                  type="button"
                  onClick={initiateAtomicHold}
                  className="block mt-1 text-xs text-[#003d9b] underline font-bold"
                >
                  {t('patient.booking.retry')}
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
                  {t('common.label.verifiedClinic')}
                </span>
              </div>
              <h4 className="text-sm font-extrabold text-[#0b1c30] mt-1 truncate">{doctor.name}</h4>
              <p className="text-xs text-slate-600 truncate">{doctor.specialization}</p>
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
                  {slot.date ? format.date(slot.date) : t('common.label.today')}, {format.time(slot.startTime)}
                </span>
                <span className="text-[11px] text-slate-600">{t('patient.booking.visitType')}</span>
              </div>
            </div>
          </div>

          {/* Patient Details Form */}
          <form onSubmit={handleConfirm} noValidate className="space-y-3.5 text-xs">
            <TextField
              label={t('common.field.fullName')}
              autoComplete="name"
              value={patientName}
              onChange={(name) => {
                setPatientName(name);
                if (formErrors.name) setFormErrors({ ...formErrors, name: '' });
              }}
              error={formErrors.name}
            />

            <PhoneCodeStep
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

            <TextField
              label={t('common.field.emailOptional')}
              type="email"
              autoComplete="email"
              value={patientEmail}
              onChange={(email) => {
                setPatientEmail(email);
                if (formErrors.email) setFormErrors({ ...formErrors, email: '' });
              }}
              error={formErrors.email}
            />

            {/* Price Breakdown */}
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 space-y-2 text-xs">
              <div className="flex justify-between text-slate-600">
                <span>{t('common.field.fee')}</span>
                <span className="font-semibold text-slate-800">{format.money(consultFee)}</span>
              </div>
              <div className="flex justify-between text-slate-600">
                <span>{t('patient.booking.platformFee')}</span>
                <span className="font-semibold text-slate-800">{format.money(platformFee)}</span>
              </div>
              <div className="flex justify-between border-t border-slate-200 pt-2 font-extrabold text-sm text-[#0b1c30]">
                <span>{t('patient.booking.total')}</span>
                <span className="text-[#003d9b]">{format.money(totalAmount)}</span>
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
                  {t('patient.booking.consent')}
                </span>
              </label>
              {formErrors.consent && <p role="alert" className="text-sm text-rose-700 font-semibold">{formErrors.consent}</p>}
            </div>

            {/* Confirm Action Button */}
            <Button type="submit" isBusy={isSubmitting} disabled={!holdToken} className="w-full">{t('patient.booking.confirm')}</Button>
          </form>
        </div>
      )}
    </div>
  );
};
