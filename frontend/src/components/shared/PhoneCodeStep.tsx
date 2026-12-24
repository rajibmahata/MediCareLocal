import React, { useState } from 'react';
import { CheckCircle2 } from 'lucide-react';
import { isCodeCorrect } from '../../services/verification';
import { Button } from '../../shared/components/Button';
import { CODE_LENGTH, OtpInput } from '../../shared/components/OtpInput';
import { TextField } from '../../shared/components/TextField';
import { useI18n } from '../../shared/i18n/useI18n';
import { validation } from '../../utils/validation';

interface PhoneCodeStepProps {
  phone: string;
  onPhoneChange: (phone: string) => void;
  /** True once this phone number is known to belong to the person. */
  isConfirmed: boolean;
  onConfirmed: (code: string) => void;
  error?: string;
}

/** Phone number, then a 6-digit code. Both start empty and nothing is ever filled in for the person. */
export const PhoneCodeStep: React.FC<PhoneCodeStepProps> = ({ phone, onPhoneChange, isConfirmed, onConfirmed, error }) => {
  const { t } = useI18n();
  const [codeSent, setCodeSent] = useState(false);
  const [code, setCode] = useState('');
  const [phoneError, setPhoneError] = useState<string | null>(null);
  const [codeError, setCodeError] = useState(false);

  const handleSend = () => {
    const result = validation.phone(phone);
    setPhoneError(result.isValid ? null : result.error);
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
  if (!__DEMO__) return <p className="rounded-card border border-outline-variant bg-surface-gray p-3 text-sm">{t('auth.signIn.notReady')}</p>;

  return (
    <div className="space-y-3">
      <TextField
        label={t('common.field.mobile')}
        type="tel"
        inputMode="tel"
        autoComplete="tel-national"
        value={phone}
        onChange={(value) => {
          setCodeSent(false);
          setCode('');
          setPhoneError(null);
          onPhoneChange(value);
        }}
        error={phoneError ?? error}
      />
      {!isConfirmed && (
        <Button variant="secondary" onClick={handleSend}>{codeSent ? t('auth.code.resend') : t('auth.code.send')}</Button>
      )}

      {codeSent && !isConfirmed && (
        <>
          <OtpInput
            value={code}
            onChange={(value) => {
              setCode(value);
              setCodeError(false);
            }}
            error={codeError ? t('auth.code.wrong') : null}
          />
          <Button variant="secondary" onClick={handleCheck} disabled={code.length !== CODE_LENGTH}>{t('auth.code.check')}</Button>
        </>
      )}

      {isConfirmed && (
        <p role="status" className="flex items-center gap-2 text-sm font-bold text-status-verified-text">
          <CheckCircle2 className="h-5 w-5 shrink-0" aria-hidden="true" />
          {t('auth.code.confirmed')}
        </p>
      )}
    </div>
  );
};
