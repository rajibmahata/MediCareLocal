import React, { useState } from 'react';
import { CheckCircle2 } from 'lucide-react';
import type { PhoneProof } from '../../features/login/data';
import { usePatientSignIn, useRequestCode } from '../../features/login/hooks';
import { hasCode } from '../../shared/api/errors';
import { Button } from '../../shared/components/Button';
import { CODE_LENGTH, OtpInput } from '../../shared/components/OtpInput';
import { TextField } from '../../shared/components/TextField';
import { useI18n } from '../../shared/i18n/useI18n';
import { errorText } from '../../shared/query/errorText';
import { validation } from '../../utils/validation';

interface PhoneCodeStepProps {
  phone: string;
  onPhoneChange: (phone: string) => void;
  /** True once this phone number is known to belong to the person. */
  isConfirmed: boolean;
  /** The person has an account and is signed in now. */
  onSignedIn?: () => void;
  /** The code is right and there is no account yet. Sign in again with this proof and a profile. */
  onNewPatient: (proof: PhoneProof) => void;
  error?: string;
}

/** Phone number, then a 6-digit code. Both start empty and nothing is ever filled in for the person. */
export const PhoneCodeStep: React.FC<PhoneCodeStepProps> = ({ phone, onPhoneChange, isConfirmed, onSignedIn, onNewPatient, error }) => {
  const { t } = useI18n();
  const requestCode = useRequestCode();
  const signIn = usePatientSignIn();
  const [code, setCode] = useState('');
  const [phoneError, setPhoneError] = useState<string | null>(null);
  const challengeId = requestCode.data?.challengeId;

  const clearCode = () => {
    setCode('');
    signIn.reset();
  };

  const handleSend = () => {
    const result = validation.phone(phone);
    setPhoneError(result.isValid ? null : result.error);
    clearCode();
    if (result.isValid) requestCode.mutate(phone);
    else requestCode.reset();
  };

  const handleCheck = async () => {
    if (!challengeId) return;
    const proof = { challengeId, code };
    try {
      await signIn.mutateAsync({ proof });
    } catch (problem) {
      // Any other problem is shown below, from signIn.error.
      if (hasCode(problem, 'PROFILE_REQUIRED')) onNewPatient(proof);
      return;
    }
    onSignedIn?.();
  };

  return (
    <div className="space-y-3">
      <TextField
        label={t('common.field.mobile')}
        type="tel"
        inputMode="tel"
        autoComplete="tel-national"
        value={phone}
        onChange={(value) => {
          clearCode();
          requestCode.reset();
          setPhoneError(null);
          onPhoneChange(value);
        }}
        error={phoneError ?? (requestCode.error ? errorText(t, requestCode.error) : error)}
      />
      {!isConfirmed && (
        <Button variant="secondary" onClick={handleSend} isBusy={requestCode.isPending}>
          {challengeId ? t('auth.code.resend') : t('auth.code.send')}
        </Button>
      )}

      {challengeId && !isConfirmed && (
        <>
          <OtpInput
            value={code}
            onChange={(value) => {
              setCode(value);
              signIn.reset();
            }}
            error={signIn.error && !hasCode(signIn.error, 'PROFILE_REQUIRED') ? errorText(t, signIn.error) : null}
          />
          <Button variant="secondary" onClick={() => void handleCheck()} isBusy={signIn.isPending} disabled={code.length !== CODE_LENGTH}>
            {t('auth.code.check')}
          </Button>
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
