import React, { useState } from 'react';
import { AlertCircle, ArrowLeft, Building2, Calendar, CheckCircle2, Ticket, User } from 'lucide-react';
import confetti from 'canvas-confetti';
import type { Schemas } from '../../shared/api/client';
import { hasCode } from '../../shared/api/errors';
import { useProfile } from '../../features/account/hooks';
import { useConfirmBooking, useHold } from '../../features/booking/hooks';
import type { PhoneProof } from '../../features/login/data';
import { usePatientSignIn } from '../../features/login/hooks';
import { useNotice } from '../../shared/consent/notices';
import { errorText } from '../../shared/query/errorText';
import { useSession } from '../../shared/session/session';
import { nativeFeedback } from '../../services/nativeFeedback';
import { validation } from '../../utils/validation';
import { Avatar } from '../../shared/components/Avatar';
import { PhoneCodeStep } from '../shared/PhoneCodeStep';
import { Button } from '../../shared/components/Button';
import { HoldTimer } from '../../shared/components/HoldTimer';
import { TextField } from '../../shared/components/TextField';
import { EmptyState } from '../../shared/components/ScreenState';
import { localText } from '../../shared/i18n/localText';
import { useI18n } from '../../shared/i18n/useI18n';

interface BookingFlowModalProps {
  slot: Schemas['Slot'];
  doctor: Schemas['PublicDoctor'];
  clinic: Schemas['ClinicCard'];
  onClose: () => void;
  onBookingSuccess: () => void;
}

export const BookingFlowModal: React.FC<BookingFlowModalProps> = ({
  slot,
  doctor,
  clinic,
  onClose,
  onBookingSuccess,
}) => {
  const { t, format, language } = useI18n();
  const { user } = useSession();
  const { data: profile } = useProfile();
  const hold = useHold(slot.id);
  const signIn = usePatientSignIn();
  const confirmBooking = useConfirmBooking();
  const notice = useNotice('account_booking');
  const [hasHoldEnded, setHasHoldEnded] = useState(false);
  const holdToken = hold.data && !hasHoldEnded ? hold.data.holdToken : null;

  // Only a signed-in patient's own details are filled in. Everyone else starts with empty fields.
  const [typedName, setPatientName] = useState<string | null>(null);
  const [typedEmail, setPatientEmail] = useState<string | null>(null);
  const [visitorPhone, setVisitorPhone] = useState('');
  const patientName = typedName ?? profile?.name ?? '';
  const patientEmail = typedEmail ?? profile?.email ?? '';
  const patientPhone = profile?.phone ?? visitorPhone;
  const [dpdpConsentAgreed, setDpdpConsentAgreed] = useState<boolean>(false);
  const [formErrors, setFormErrors] = useState<Record<string, string>>({});
  const [isOffline, setIsOffline] = useState(false);

  // The checked code of a person without an account. It counts only for the phone number it was sent to.
  const [proof, setProof] = useState<PhoneProof | null>(null);

  const confirmedBooking = confirmBooking.data ?? null;
  const failure = hold.error ?? signIn.error ?? confirmBooking.error;
  const problem = isOffline ? t('patient.booking.offline') : failure && errorText(t, failure);

  const handleRetry = async () => {
    signIn.reset();
    confirmBooking.reset();
    setIsOffline(false);
    if (hold.data && !hasHoldEnded) return;
    const result = await hold.refetch();
    if (result.isSuccess) setHasHoldEnded(false);
  };

  const handleConfirm = async (e: React.FormEvent) => {
    e.preventDefault();
    setIsOffline(!navigator.onLine);
    if (!navigator.onLine) return;
    const errors: Record<string, string> = {};

    const nameVal = validation.name(patientName);
    if (!nameVal.isValid) errors.name = nameVal.error;

    const phoneVal = validation.phone(patientPhone);
    if (!phoneVal.isValid) errors.phone = phoneVal.error;
    else if (!profile && !proof) errors.phone = t('patient.booking.confirmPhoneFirst');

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

    if (!holdToken) return;
    nativeFeedback.tap();

    const name = patientName.trim();
    const email = patientEmail.trim();
    try {
      // The API books only for a signed-in patient, so the account comes first.
      if (!user && proof) {
        await signIn.mutateAsync({
          proof,
          profile: {
            name,
            email,
            adultConfirmed: true,
            noticeVersion: notice.data?.version ?? '',
            whatsappConsent: false,
            locale: notice.data?.locale,
          },
        });
      }
      await confirmBooking.mutateAsync({
        slotId: slot.id,
        holdToken,
        patientName: name,
        patientPhone: patientPhone.trim(),
        patientEmail: email,
      });
    } catch {
      // The screen shows signIn.error or confirmBooking.error.
      nativeFeedback.error();
      return;
    }
    nativeFeedback.success();
    void confetti({ particleCount: 90, spread: 70, origin: { y: 0.55 } });
  };

  // Until UI-03, only the demo can book. Nobody should type their details for nothing.
  if (hasCode(hold.error, 'NOT_CONNECTED')) {
    return (
      <EmptyState
        icon={Calendar}
        title={t('ui.notReady.title')}
        text={t('ui.notReady.help')}
        action={{ label: t('patient.booking.backToDoctor'), onPress: onClose }}
      />
    );
  }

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
              <span className="truncate">{clinic.name}</span>
            </div>
            <div className="flex items-center space-x-2 text-slate-600">
              <Calendar className="w-4 h-4 text-[#003d9b] shrink-0" />
              <span>{format.date(slot.startAt)} &bull; {format.timeOfDay(slot.startAt)}</span>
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
                onBookingSuccess();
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
          {hold.isFetching && <p role="status" className="text-sm font-semibold text-status-held-text">{t('patient.booking.holding')}</p>}
          {hold.data && (
            <HoldTimer
              endsAt={hold.data.expiresAt}
              onEnd={() => {
                setHasHoldEnded(true);
                nativeFeedback.warning();
              }}
              onChooseAgain={onClose}
            />
          )}

          {problem && (
            <div className="bg-rose-50 border border-rose-200 p-3.5 rounded-2xl text-xs text-rose-800 flex items-start space-x-2">
              <AlertCircle className="w-4 h-4 text-rose-700 shrink-0 mt-0.5" />
              <div className="flex-1">
                <span className="font-bold">{t('patient.booking.notice')} </span>
                <span>{problem}</span>
                <button
                  type="button"
                  onClick={handleRetry}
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
              <p className="text-xs text-slate-600 truncate">{doctor.category ? localText(doctor.category, language) : doctor.specialisation}</p>
              <p className="text-xs text-[#003d9b] font-semibold truncate mt-0.5">{clinic.name}</p>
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
                  {format.date(slot.startAt)}, {format.timeOfDay(slot.startAt)}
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

            {profile ? (
              <p className="text-sm">
                {t('common.field.mobile')}: <strong>{profile.phone}</strong>
              </p>
            ) : (
              <PhoneCodeStep
                phone={visitorPhone}
                onPhoneChange={(phone) => {
                  setVisitorPhone(phone);
                  setProof(null);
                  if (formErrors.phone) setFormErrors({ ...formErrors, phone: '' });
                }}
                isConfirmed={proof !== null || user !== null}
                onSignedIn={() => setFormErrors({ ...formErrors, phone: '' })}
                onNewPatient={(checked) => {
                  setProof(checked);
                  setFormErrors({ ...formErrors, phone: '' });
                }}
                error={formErrors.phone || undefined}
              />
            )}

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

            {/* For information only. The patient pays at the clinic. */}
            <div className="bg-slate-50 border border-slate-200 rounded-2xl p-4 space-y-2 text-xs">
              <div className="flex flex-wrap justify-between gap-x-4 text-sm text-slate-700">
                <span>{t('common.field.fee')}</span>
                <span className="font-semibold text-slate-800">
                  {doctor.consultationFee == null ? t('patient.doctor.askFee') : t('patient.doctor.payAtClinic', { fee: format.money(doctor.consultationFee) })}
                </span>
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
            <Button type="submit" isBusy={signIn.isPending || confirmBooking.isPending} disabled={!holdToken} className="w-full">{t('patient.booking.confirm')}</Button>
          </form>
        </div>
      )}
    </div>
  );
};
