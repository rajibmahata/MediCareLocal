import React, { useState } from 'react';
import { encode } from 'uqr';
import {
  useConfirmSecondFactor,
  useRequestPasswordReset,
  useStaffSignIn,
  useStartSecondFactor,
} from '../../features/login/hooks';
import { hasCode } from '../../shared/api/errors';
import { Button } from '../../shared/components/Button';
import { CODE_LENGTH, OtpInput } from '../../shared/components/OtpInput';
import { TextField } from '../../shared/components/TextField';
import { useI18n } from '../../shared/i18n/useI18n';
import { errorText } from '../../shared/query/errorText';
import { validation } from '../../utils/validation';

type Step = 'password' | 'code' | 'setup' | 'forgot';

/** Login of doctors, clinic staff and admins: email and password, then a code when the role needs one. */
export const StaffSignIn: React.FC = () => {
  const { t } = useI18n();
  const [step, setStep] = useState<Step>('password');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [emailError, setEmailError] = useState<string | undefined>();
  const signIn = useStaffSignIn();
  const startSetup = useStartSecondFactor();
  const confirmSetup = useConfirmSecondFactor();
  const requestReset = useRequestPasswordReset();

  const goTo = (next: Step) => {
    setStep(next);
    setCode('');
    [signIn, startSetup, confirmSetup, requestReset].forEach((request) => request.reset());
  };

  const isEmailGood = () => {
    const result = validation.email(email, true);
    setEmailError(result.error);
    return result.isValid;
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!isEmailGood()) return;
    const details = { email: email.trim(), password };
    if (step === 'forgot') requestReset.mutate(details.email);
    else if (step === 'setup') confirmSetup.mutate({ ...details, code });
    else {
      signIn.mutate(step === 'code' ? { ...details, code } : details, {
        onError: (error) => {
          if (hasCode(error, 'TOTP_REQUIRED')) goTo('code');
          if (hasCode(error, 'TOTP_SETUP_REQUIRED')) {
            goTo('setup');
            startSetup.mutate(details);
          }
        },
      });
    }
  };

  const error = signIn.error ?? startSetup.error ?? confirmSetup.error ?? requestReset.error;
  const needsCode = step === 'code' || step === 'setup';

  if (requestReset.isSuccess) {
    return (
      <div className="space-y-3 text-base">
        <p role="status">{t('auth.password.sent')}</p>
        <Button variant="secondary" onClick={() => goTo('password')}>{t('auth.password.backToSignIn')}</Button>
      </div>
    );
  }

  return (
    <form onSubmit={handleSubmit} noValidate className="space-y-3 text-base">
      {!needsCode && (
        <TextField label={t('common.field.email')} type="email" autoComplete="username" value={email} onChange={setEmail} error={emailError} />
      )}
      {step === 'password' && (
        <TextField label={t('auth.staff.password')} type="password" autoComplete="current-password" value={password} onChange={setPassword} />
      )}
      {step === 'code' && <p>{t('auth.staff.codeHelp')}</p>}
      {step === 'setup' && (
        <>
          <h3 className="text-lg font-bold">{t('auth.staff.setupTitle')}</h3>
          <p>{t('auth.staff.setupHelp')}</p>
          {startSetup.data && <SecondFactorKey address={startSetup.data} />}
        </>
      )}
      {needsCode && <OtpInput value={code} onChange={setCode} />}

      {error && <p role="alert" className="font-semibold text-status-error-text">{errorText(t, error)}</p>}

      <Button
        type="submit"
        className="w-full"
        isBusy={signIn.isPending || confirmSetup.isPending || requestReset.isPending}
        disabled={step === 'password' ? !email || !password : needsCode && code.length !== CODE_LENGTH}
      >
        {step === 'forgot' ? t('auth.password.send') : t('auth.signIn.button')}
      </Button>
      <Button variant="quiet" className="w-full" onClick={() => goTo(step === 'password' ? 'forgot' : 'password')}>
        {step === 'password' ? t('auth.password.forgot') : t('auth.password.backToSignIn')}
      </Button>
    </form>
  );
};

/** The key for the authenticator app, as a picture and as text. It is drawn here and sent to nobody. */
const SecondFactorKey: React.FC<{ address: string }> = ({ address }) => {
  const { t } = useI18n();
  const { data, size } = encode(address);
  const dots = data.flatMap((row, y) => row.flatMap((isDark, x) => (isDark ? [`M${x} ${y}h1v1h-1z`] : [])));
  return (
    <>
      <svg role="img" aria-label={t('auth.staff.qrLabel')} viewBox={`0 0 ${size} ${size}`} shapeRendering="crispEdges" className="mx-auto h-56 w-56 bg-clinical-white p-2">
        <path d={dots.join('')} fill="currentColor" />
      </svg>
      <p>
        {t('auth.staff.setupKey')} <strong className="font-mono break-all">{new URL(address).searchParams.get('secret')}</strong>
      </p>
    </>
  );
};
