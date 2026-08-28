import React, { useState, useEffect } from 'react';
import { 
  X, 
  Clock, 
  ShieldCheck, 
  CheckCircle2, 
  AlertCircle, 
  Ticket, 
  Calendar, 
  Building2, 
  User, 
  Phone, 
  Mail, 
  QrCode, 
  FileText,
  Lock,
  RotateCw
} from 'lucide-react';
import confetti from 'canvas-confetti';
import { Slot, Doctor, Clinic, Booking, LanguageCode } from '../../types';
import { TRANSLATIONS } from '../../services/i18n';
import { dbService } from '../../services/db';
import { nativeFeedback } from '../../services/nativeFeedback';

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
  const [holdSecondsLeft, setHoldSecondsLeft] = useState<number>(300); // 5 minutes atomic hold
  const [holdError, setHoldError] = useState<string | null>(null);
  const [isHolding, setIsHolding] = useState<boolean>(true);

  // Form State
  const [patientName, setPatientName] = useState<string>('');
  const [patientPhone, setPatientPhone] = useState<string>('');
  const [patientEmail, setPatientEmail] = useState<string>('');
  const [notes, setNotes] = useState<string>('');
  const [dpdpConsentAgreed, setDpdpConsentAgreed] = useState<boolean>(true);

  // Confirmed State
  const [confirmedBooking, setConfirmedBooking] = useState<Booking | null>(null);
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);

  useEffect(() => {
    initiateAtomicHold();
  }, [slot.id]);

  useEffect(() => {
    if (!holdToken || holdSecondsLeft <= 0) return;
    const timer = setInterval(() => {
      setHoldSecondsLeft((prev) => {
        if (prev <= 1) {
          clearInterval(timer);
          setHoldError('Slot hold expired. Please select a new slot.');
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
      setHoldSecondsLeft(300);
    } else {
      setHoldError(res.error || 'Unable to hold slot. It may have just been booked.');
    }
  };

  const handleConfirm = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!patientName.trim() || !patientPhone.trim()) {
      nativeFeedback.warning();
      alert('Please provide patient name and valid contact number.');
      return;
    }

    if (!dpdpConsentAgreed) {
      nativeFeedback.warning();
      alert('Please accept DPDP Consent terms to book your token.');
      return;
    }

    setIsSubmitting(true);
    nativeFeedback.tap();

    const res = await dbService.confirmBooking({
      slotId: slot.id,
      holdToken: holdToken || undefined,
      patientName: patientName.trim(),
      patientPhone: patientPhone.trim(),
      patientEmail: patientEmail.trim(),
      notes: notes.trim() || undefined,
      isOffline: !navigator.onLine,
    });

    setIsSubmitting(false);

    if (res.success && res.booking) {
      setConfirmedBooking(res.booking);
      nativeFeedback.success();
      try {
        confetti({
          particleCount: 80,
          spread: 60,
          origin: { y: 0.6 },
        });
      } catch (e) {}
    } else {
      nativeFeedback.error();
      setHoldError(res.error || 'Booking failed.');
    }
  };

  const formatMinutesSeconds = (sec: number) => {
    const m = Math.floor(sec / 60);
    const s = sec % 60;
    return `${m}:${s < 10 ? '0' : ''}${s}`;
  };

  return (
    <div className="fixed inset-0 bg-black/80 backdrop-blur-sm z-50 flex items-center justify-center p-3 sm:p-4 overflow-y-auto">
      <div className="bg-slate-900 border border-slate-800 rounded-3xl w-full max-w-md p-5 text-slate-100 shadow-2xl relative my-auto">
        {/* Close Button */}
        <button
          onClick={onClose}
          className="absolute top-4 right-4 p-1.5 rounded-full text-slate-400 hover:text-white bg-slate-800 transition-colors"
        >
          <X className="w-4 h-4" />
        </button>

        {confirmedBooking ? (
          /* Success Digital Token Pass */
          <div className="space-y-4 text-center animate-in zoom-in-95 duration-200">
            <div className="w-14 h-14 rounded-2xl bg-emerald-950 text-emerald-300 border border-emerald-600 flex items-center justify-center mx-auto shadow-lg shadow-emerald-900/40">
              <CheckCircle2 className="w-8 h-8 text-emerald-400" />
            </div>

            <div>
              <h3 className="text-base font-extrabold text-white">{t.bookingConfirmed}</h3>
              <p className="text-xs text-teal-400 font-semibold">
                {confirmedBooking.isOfflineCreated ? 'Token Issued Offline (Stored in Local Cache)' : 'Live Token Issued'}
              </p>
            </div>

            {/* Ticket Card */}
            <div className="bg-slate-950 border-2 border-dashed border-teal-600/70 rounded-2xl p-4 text-left space-y-3 relative overflow-hidden shadow-inner">
              <div className="flex items-center justify-between border-b border-slate-800 pb-2.5">
                <div>
                  <span className="text-[10px] text-slate-400 font-mono uppercase tracking-wider">APPOINTMENT SERIAL</span>
                  <p className="text-base font-extrabold text-teal-300 font-mono">{confirmedBooking.serialNumber}</p>
                </div>
                <div className="text-right">
                  <span className="text-[10px] text-slate-400 font-mono uppercase tracking-wider">OPD TOKEN #</span>
                  <p className="text-base font-extrabold text-amber-400 font-mono">#{confirmedBooking.queueToken}</p>
                </div>
              </div>

              <div className="space-y-1.5 text-xs text-slate-300">
                <div className="flex items-center space-x-1.5">
                  <User className="w-3.5 h-3.5 text-teal-400 shrink-0" />
                  <span><strong>Patient:</strong> {confirmedBooking.patientName}</span>
                </div>
                <div className="flex items-center space-x-1.5">
                  <Clock className="w-3.5 h-3.5 text-amber-400 shrink-0" />
                  <span><strong>Time:</strong> {confirmedBooking.slotTime} ({confirmedBooking.slotDate})</span>
                </div>
                <div className="flex items-center space-x-1.5">
                  <Building2 className="w-3.5 h-3.5 text-teal-400 shrink-0" />
                  <span className="truncate"><strong>Clinic:</strong> {confirmedBooking.clinicName}</span>
                </div>
                <div className="flex items-center space-x-1.5">
                  <ShieldCheck className="w-3.5 h-3.5 text-teal-400 shrink-0" />
                  <span><strong>Consultant:</strong> {confirmedBooking.doctorName}</span>
                </div>
              </div>

              <div className="bg-slate-900 p-2 rounded-xl text-[10px] text-slate-400 flex items-center justify-between">
                <span>Payment: <strong>₹{slot.price} (Pay at Clinic)</strong></span>
                <span className="text-emerald-400 font-bold">No Advance Fee</span>
              </div>
            </div>

            <button
              onClick={() => {
                onBookingSuccess(confirmedBooking);
                onClose();
              }}
              className="w-full bg-teal-600 hover:bg-teal-500 text-white font-bold py-3 rounded-xl text-xs flex items-center justify-center space-x-1.5 shadow-lg shadow-teal-900/40"
            >
              <Ticket className="w-4 h-4" />
              <span>View in My Tokens &amp; Live Queue</span>
            </button>
          </div>
        ) : (
          /* Booking Checkout Form */
          <div className="space-y-3.5">
            <div>
              <span className="text-[10px] font-bold uppercase tracking-wider text-teal-400 bg-teal-950 px-2 py-0.5 rounded border border-teal-800">
                Atomic Slot Reservation
              </span>
              <h3 className="text-base font-extrabold text-white mt-1">{t.bookAppointment}</h3>
              <p className="text-xs text-slate-400">
                {doctor.name} &bull; {clinic.name}
              </p>
            </div>

            {/* Atomic 5-Minute Hold Timer Banner */}
            {isHolding ? (
              <div className="bg-slate-950 p-3 rounded-xl border border-slate-800 flex items-center space-x-2 text-xs text-slate-300">
                <RotateCw className="w-4 h-4 text-teal-400 animate-spin" />
                <span>Holding slot exclusively for you...</span>
              </div>
            ) : holdError ? (
              <div className="bg-rose-950/80 border border-rose-800 p-3 rounded-xl text-xs text-rose-200 flex items-start space-x-2">
                <AlertCircle className="w-4 h-4 text-rose-400 shrink-0 mt-0.5" />
                <div className="flex-1">
                  <span className="font-bold">Hold Error: </span>
                  <span>{holdError}</span>
                  <button
                    onClick={initiateAtomicHold}
                    className="block mt-1.5 text-xs text-teal-300 underline font-bold"
                  >
                    Retry Slot Hold
                  </button>
                </div>
              </div>
            ) : (
              <div className="bg-teal-950/80 border border-teal-700 p-2.5 rounded-xl flex items-center justify-between text-xs text-teal-200">
                <div className="flex items-center space-x-2">
                  <Clock className="w-4 h-4 text-teal-400" />
                  <span>Slot held exclusively for:</span>
                </div>
                <span className="font-mono font-extrabold text-amber-300 text-sm bg-slate-950 px-2 py-0.5 rounded">
                  {formatMinutesSeconds(holdSecondsLeft)}
                </span>
              </div>
            )}

            {/* Patient Details Form */}
            <form onSubmit={handleConfirm} className="space-y-3 text-xs">
              <div>
                <label className="block text-slate-300 font-semibold mb-1">
                  {t.patientName} *
                </label>
                <input
                  type="text"
                  required
                  value={patientName}
                  onChange={(e) => setPatientName(e.target.value)}
                  placeholder="e.g. Ramesh Chandra"
                  className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl px-3 py-2 text-slate-100 placeholder:text-slate-500 focus:outline-none"
                />
              </div>

              <div className="grid grid-cols-2 gap-2">
                <div>
                  <label className="block text-slate-300 font-semibold mb-1">
                    {t.mobileNumber} *
                  </label>
                  <input
                    type="tel"
                    required
                    value={patientPhone}
                    onChange={(e) => setPatientPhone(e.target.value)}
                    placeholder="98450 12345"
                    className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl px-3 py-2 text-slate-100 placeholder:text-slate-500 focus:outline-none"
                  />
                </div>

                <div>
                  <label className="block text-slate-300 font-semibold mb-1">
                    Email Address
                  </label>
                  <input
                    type="email"
                    value={patientEmail}
                    onChange={(e) => setPatientEmail(e.target.value)}
                    placeholder="patient@example.com"
                    className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl px-3 py-2 text-slate-100 placeholder:text-slate-500 focus:outline-none"
                  />
                </div>
              </div>

              <div>
                <label className="block text-slate-300 font-semibold mb-1">
                  Reason for Visit / Symptoms (Optional)
                </label>
                <input
                  type="text"
                  value={notes}
                  onChange={(e) => setNotes(e.target.value)}
                  placeholder="e.g. Fever since 2 days, BP checkup"
                  className="w-full bg-slate-950 border border-slate-700 focus:border-teal-500 rounded-xl px-3 py-2 text-slate-100 placeholder:text-slate-500 focus:outline-none"
                />
              </div>

              {/* DPDP Act Consent Checkbox */}
              <div className="bg-slate-950/90 border border-slate-800 p-2.5 rounded-xl space-y-1.5">
                <label className="flex items-start space-x-2 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={dpdpConsentAgreed}
                    onChange={(e) => setDpdpConsentAgreed(e.target.checked)}
                    className="mt-0.5 rounded border-slate-700 text-teal-600 focus:ring-teal-500"
                  />
                  <span className="text-[11px] text-slate-300 leading-tight">
                    I grant consent under <strong>DPDP Act 2023</strong> for scheduling this appointment &amp; receiving SMS/WhatsApp queue updates. No medical records are stored.
                  </span>
                </label>
              </div>

              {/* Confirm Button */}
              <button
                type="submit"
                disabled={isSubmitting || !holdToken || holdSecondsLeft <= 0}
                className="w-full bg-teal-600 hover:bg-teal-500 disabled:opacity-50 text-white font-bold py-3 rounded-xl text-xs flex items-center justify-center space-x-1.5 shadow-lg shadow-teal-900/40 active:scale-95 transition-transform"
              >
                {isSubmitting ? (
                  <RotateCw className="w-4 h-4 animate-spin" />
                ) : (
                  <CheckCircle2 className="w-4 h-4" />
                )}
                <span>{isSubmitting ? 'Confirming...' : t.confirmBooking}</span>
              </button>
            </form>
          </div>
        )}
      </div>
    </div>
  );
};
