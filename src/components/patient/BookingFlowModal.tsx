import React, { useState, useEffect } from 'react';
import { 
  X, 
  Calendar, 
  Clock, 
  Building2, 
  ShieldCheck, 
  CheckCircle2, 
  AlertCircle, 
  Ticket, 
  User, 
  Phone, 
  Mail, 
  ArrowRight,
  ArrowLeft,
  Sparkles,
  RotateCw,
  Lock,
  Star
} from 'lucide-react';
import confetti from 'canvas-confetti';
import { Slot, Doctor, Clinic, Booking, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { notificationService } from '../../services/notificationService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';

interface BookingFlowModalProps {
  slot: Slot;
  doctor: Doctor;
  clinic: Clinic;
  currentLanguage: LanguageCode;
  onClose: () => void;
  onBookingSuccess: (booking: Booking) => void;
}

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

  const [patientName, setPatientName] = useState<string>('Rahul Sharma');
  const [patientPhone, setPatientPhone] = useState<string>('9876543210');
  const [patientEmail, setPatientEmail] = useState<string>('rahul.sharma@example.com');
  const [notes, setNotes] = useState<string>('');
  const [dpdpConsentAgreed, setDpdpConsentAgreed] = useState<boolean>(true);
  const [formErrors, setFormErrors] = useState<Record<string, string>>({});

  // OTP Verification Simulation State
  const [otpSent, setOtpSent] = useState<boolean>(false);
  const [otpCode, setOtpCode] = useState<string[]>(['4', '2', '8', '9']);
  const [otpVerified, setOtpVerified] = useState<boolean>(true);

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

  const handleSendOtp = () => {
    const phoneVal = validation.phone(patientPhone);
    if (!phoneVal.isValid) {
      setFormErrors({ ...formErrors, phone: phoneVal.error || 'Enter a valid 10-digit mobile number' });
      nativeFeedback.warning();
      return;
    }
    setOtpSent(true);
    nativeFeedback.success();
  };

  const handleOtpChange = (index: number, val: string) => {
    const newOtp = [...otpCode];
    newOtp[index] = val.slice(-1);
    setOtpCode(newOtp);
    if (newOtp.join('').length === 4) {
      setOtpVerified(true);
      nativeFeedback.success();
    }
  };

  const handleConfirm = async (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};

    const nameVal = validation.name(patientName);
    if (!nameVal.isValid) errors.name = nameVal.error || 'Please enter patient name';

    const phoneVal = validation.phone(patientPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error || 'Please enter a valid 10-digit mobile';

    if (patientEmail && !validation.email(patientEmail).isValid) {
      errors.email = 'Please enter a valid email';
    }

    if (!dpdpConsentAgreed) {
      errors.consent = 'DPDP Act consent is mandatory for OPD registration';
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
      notes: notes.trim(),
    });

    setIsSubmitting(false);

    if (result.success && result.booking) {
      setConfirmedBooking(result.booking);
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
              {confirmedBooking.serialNumber || '#42'}
            </p>
            <p className="text-xs text-slate-500 font-medium">Please show this serial number at the clinic reception.</p>
          </div>

          {/* Appointment Summary Box */}
          <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 text-left space-y-2.5 text-xs text-slate-700">
            <div className="flex items-center justify-between border-b border-slate-200 pb-2">
              <span className="font-bold text-sm text-[#0b1c30]">{doctor.name}</span>
              <span className="text-emerald-700 font-extrabold bg-emerald-50 px-2 py-0.5 rounded-md border border-emerald-200">
                Token #{confirmedBooking.queueToken || 12}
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
            <img
              src={doctor.avatarUrl || 'https://images.unsplash.com/photo-1622253692010-333f2da6031d?auto=format&fit=crop&w=120&q=80'}
              alt={doctor.name}
              referrerPolicy="no-referrer"
              className="w-16 h-16 rounded-2xl object-cover border border-slate-200 shrink-0"
            />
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
              <div className="w-11 h-11 rounded-xl bg-[#003d9b] text-white flex flex-col items-center justify-center font-bold shrink-0 shadow-xs">
                <span className="text-[9px] uppercase leading-none">OCT</span>
                <span className="text-sm leading-none mt-0.5">24</span>
              </div>
              <div>
                <span className="font-bold text-[#0b1c30] block text-xs sm:text-sm">
                  {slot.date ? `${slot.date}` : 'Today'}, {slot.startTime}
                </span>
                <span className="text-[11px] text-slate-500">In-Chamber OPD Consultation</span>
              </div>
            </div>
            <span className="bg-emerald-50 text-emerald-700 text-[10px] font-bold px-2.5 py-1 rounded-lg border border-emerald-200 shrink-0">
              Confirmed Slot
            </span>
          </div>

          {/* Patient Details Form */}
          <form onSubmit={handleConfirm} className="space-y-3.5 text-xs">
            <div>
              <label className="block text-slate-700 font-bold mb-1">
                Patient Full Name *
              </label>
              <input
                type="text"
                required
                value={patientName}
                onChange={(e) => {
                  setPatientName(e.target.value);
                  if (formErrors.name) setFormErrors({ ...formErrors, name: '' });
                }}
                placeholder="e.g. Rahul Sharma"
                className={`w-full bg-slate-50 border ${formErrors.name ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] focus:bg-white rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none transition-all shadow-xs`}
              />
              {formErrors.name && <p className="text-[10px] text-rose-600 font-semibold mt-1">{formErrors.name}</p>}
            </div>

            <div>
              <label className="block text-slate-700 font-bold mb-1">
                Mobile Number (for SMS &amp; Queue Alerts) *
              </label>
              <div className="flex space-x-2">
                <div className="bg-slate-100 border border-slate-200 rounded-xl px-3 py-2.5 font-bold text-slate-700 flex items-center shrink-0">
                  +91
                </div>
                <input
                  type="tel"
                  required
                  value={patientPhone}
                  onChange={(e) => {
                    setPatientPhone(e.target.value);
                    if (formErrors.phone) setFormErrors({ ...formErrors, phone: '' });
                  }}
                  placeholder="98765 43210"
                  className={`flex-1 bg-slate-50 border ${formErrors.phone ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] focus:bg-white rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none transition-all shadow-xs`}
                />
                <button
                  type="button"
                  onClick={handleSendOtp}
                  className="bg-[#eff4ff] hover:bg-[#dce9ff] text-[#003d9b] font-bold px-3.5 py-2.5 rounded-xl border border-[#d3e4fe] transition-colors shrink-0 text-xs cursor-pointer"
                >
                  {otpSent ? 'Resend' : 'Send OTP'}
                </button>
              </div>
              {formErrors.phone && <p className="text-[10px] text-rose-600 font-semibold mt-1">{formErrors.phone}</p>}
            </div>

            {/* 4-digit OTP box */}
            {otpSent && (
              <div className="bg-[#eff4ff]/60 border border-[#d3e4fe] p-3 rounded-2xl space-y-2">
                <div className="flex items-center justify-between text-[11px]">
                  <span className="font-bold text-[#003d9b]">Enter 4-Digit Verification Code</span>
                  <span className="text-emerald-600 font-bold">Auto-verified</span>
                </div>
                <div className="flex justify-center space-x-2.5">
                  {otpCode.map((digit, idx) => (
                    <input
                      key={idx}
                      type="text"
                      maxLength={1}
                      value={digit}
                      onChange={(e) => handleOtpChange(idx, e.target.value)}
                      className="w-10 h-10 text-center font-bold text-base bg-white border border-[#c3c6d6] focus:border-[#003d9b] rounded-xl focus:outline-none shadow-xs"
                    />
                  ))}
                </div>
              </div>
            )}

            <div>
              <label className="block text-slate-700 font-bold mb-1">
                Email Address (Optional)
              </label>
              <input
                type="email"
                value={patientEmail}
                onChange={(e) => {
                  setPatientEmail(e.target.value);
                  if (formErrors.email) setFormErrors({ ...formErrors, email: '' });
                }}
                placeholder="patient@example.com"
                className={`w-full bg-slate-50 border ${formErrors.email ? 'border-rose-400' : 'border-slate-200'} focus:border-[#003d9b] focus:bg-white rounded-xl px-3.5 py-2.5 text-slate-800 placeholder:text-slate-400 focus:outline-none transition-all shadow-xs`}
              />
              {formErrors.email && <p className="text-[10px] text-rose-600 font-semibold mt-1">{formErrors.email}</p>}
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
              <label className="flex items-start space-x-2.5 cursor-pointer">
                <input
                  type="checkbox"
                  checked={dpdpConsentAgreed}
                  onChange={(e) => setDpdpConsentAgreed(e.target.checked)}
                  className="mt-0.5 rounded border-slate-300 text-[#003d9b] focus:ring-[#003d9b]"
                />
                <span className="text-[11px] text-slate-600 leading-snug">
                  I agree to the <strong>DPDP Act 2023</strong> data policy for OPD token generation &amp; queue tracking.
                </span>
              </label>
              {formErrors.consent && <p className="text-[10px] text-rose-600 font-semibold">{formErrors.consent}</p>}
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
