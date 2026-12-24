import React, { useId, useState } from 'react';
import { CheckCircle2 } from 'lucide-react';
import type { TranslationDict } from '../../services/i18n';
import { isCodeCorrect } from '../../services/verification';
import { validation } from '../../utils/validation';

interface PhoneCodeStepProps {
  t: TranslationDict;
  phone: string;
  onPhoneChange: (phone: string) => void;
  /** True once this phone number is known to belong to the person. */
  isConfirmed: boolean;
  onConfirmed: (code: string) => void;
  error?: string;
}

const fieldClass =
  'min-h-12 w-full min-w-0 rounded-xl border border-slate-400 bg-white px-3 text-base text-slate-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';
const buttonClass =
  'min-h-12 shrink-0 rounded-xl border border-[#003d9b] bg-white px-4 font-bold text-[#003d9b] hover:bg-[#eff4ff] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';

/** Phone number, then a 6-digit code. Both start empty and nothing is ever filled in for the person. */
export const PhoneCodeStep: React.FC<PhoneCodeStepProps> = ({ t, phone, onPhoneChange, isConfirmed, onConfirmed, error }) => {
  const id = useId();
  const [codeSent, setCodeSent] = useState(false);
  const [code, setCode] = useState('');
  const [phoneError, setPhoneError] = useState<string | null>(null);
  const [codeError, setCodeError] = useState(false);
  const shownPhoneError = phoneError ?? error;

  const handleSend = () => {
    const result = validation.phone(phone);
    setPhoneError(result.isValid ? null : result.error ?? null);
    setCode('');
    setCodeError(false);
    setCodeSent(result.isValid);
  };

  const handleCheck = () => {
    if (isCodeCorrect(code)) {
      setCodeError(false);
      onConfirmed(code);
    } else {
      setCodeError(true);
    }
  };

  // No real codes can be sent yet, so the normal build says so instead of pretending.
  if (!__DEMO__) return <p className="rounded-xl border border-slate-300 bg-slate-50 p-3 text-sm">{t.signInNotReady}</p>;

  return (
    <div className="space-y-3 text-sm text-slate-800">
      <div>
        <label htmlFor={`${id}-phone`} className="mb-1 block font-bold">{t.mobileNumber}</label>
        <div className="flex flex-wrap gap-2">
          <input
            id={`${id}-phone`}
            type="tel"
            inputMode="tel"
            autoComplete="tel-national"
            value={phone}
            onChange={(e) => {
              setCodeSent(false);
              setCode('');
              setPhoneError(null);
              onPhoneChange(e.target.value);
            }}
            aria-invalid={shownPhoneError ? true : undefined}
            aria-describedby={shownPhoneError ? `${id}-phone-error` : undefined}
            className={`${fieldClass} flex-1 basis-40`}
          />
          {!isConfirmed && (
            <button type="button" onClick={handleSend} className={buttonClass}>
              {codeSent ? t.resendCode : t.sendCode}
            </button>
          )}
        </div>
        {shownPhoneError && <p id={`${id}-phone-error`} role="alert" className="mt-1 font-semibold text-rose-700">{shownPhoneError}</p>}
      </div>

      {codeSent && !isConfirmed && (
        <div>
          <label htmlFor={`${id}-code`} className="mb-1 block font-bold">{t.codeLabel}</label>
          <div className="flex flex-wrap gap-2">
            <input
              id={`${id}-code`}
              type="text"
              inputMode="numeric"
              autoComplete="one-time-code"
              maxLength={6}
              value={code}
              onChange={(e) => {
                setCode(e.target.value.replace(/\D/g, ''));
                setCodeError(false);
              }}
              aria-invalid={codeError || undefined}
              aria-describedby={codeError ? `${id}-code-error` : undefined}
              className={`${fieldClass} flex-1 basis-32 font-mono tracking-widest`}
            />
            <button type="button" onClick={handleCheck} disabled={code.length !== 6} className={`${buttonClass} disabled:opacity-50`}>
              {t.checkCode}
            </button>
          </div>
          {codeError && <p id={`${id}-code-error`} role="alert" className="mt-1 font-semibold text-rose-700">{t.codeWrong}</p>}
        </div>
      )}

      {isConfirmed && (
        <p role="status" className="flex items-center gap-2 font-bold text-emerald-800">
          <CheckCircle2 className="h-5 w-5 shrink-0" aria-hidden="true" />
          {t.phoneConfirmed}
        </p>
      )}
    </div>
  );
};
