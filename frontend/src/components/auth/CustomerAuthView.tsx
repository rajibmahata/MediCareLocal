import React, { useState } from 'react';
import type { PhoneProof } from '../../features/login/data';
import { usePatientSignIn } from '../../features/login/hooks';
import { ApiError } from '../../shared/api/errors';
import { Button } from '../../shared/components/Button';
import { CheckField } from '../../shared/components/CheckField';
import { TextField } from '../../shared/components/TextField';
import { useNotice } from '../../shared/consent/notices';
import { useI18n } from '../../shared/i18n/useI18n';
import { errorText } from '../../shared/query/errorText';
import { Loaded } from '../../shared/query/Loaded';
import { validation } from '../../utils/validation';
import { PhoneCodeStep } from '../shared/PhoneCodeStep';

/** One way in for patients: phone number, code, and the first time a name, an email and the consent. */
export const CustomerAuthView: React.FC = () => {
  const [phone, setPhone] = useState('');
  const [proof, setProof] = useState<PhoneProof | null>(null);

  return (
    <div className="space-y-4 text-sm">
      <PhoneCodeStep
        phone={phone}
        onPhoneChange={(value) => {
          setPhone(value);
          setProof(null);
        }}
        isConfirmed={proof !== null}
        onNewPatient={setProof}
      />
      {proof && <NewPatientForm proof={proof} />}
    </div>
  );
};

type Errors = Partial<Record<'name' | 'email' | 'adult' | 'agree', string>>;

const NewPatientForm: React.FC<{ proof: PhoneProof }> = ({ proof }) => {
  const { t } = useI18n();
  const signIn = usePatientSignIn();
  const notice = useNotice('account_booking');
  const whatsappNotice = useNotice('whatsapp_messages').data;
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [isAdult, setIsAdult] = useState(false);
  const [agrees, setAgrees] = useState(false);
  const [wantsWhatsapp, setWantsWhatsapp] = useState(false);
  const [errors, setErrors] = useState<Errors>({});

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!notice.data) return;
    const found: Errors = {
      name: validation.name(name).error,
      email: validation.email(email, true).error,
      adult: isAdult ? undefined : t('auth.patient.adultMissing'),
      agree: agrees ? undefined : t('patient.booking.agreeFirst'),
    };
    setErrors(found);
    if (Object.values(found).some(Boolean)) return;
    const profile = {
      name: name.trim(),
      email: email.trim(),
      adultConfirmed: true,
      noticeVersion: notice.data.version,
      whatsappConsent: wantsWhatsapp,
      locale: notice.data.locale,
    } as const;
    signIn.mutate({ proof, profile });
  };

  const refused = signIn.error instanceof ApiError ? signIn.error.fields : {};

  return (
    <form onSubmit={handleSubmit} noValidate className="space-y-3">
      <p>{t('auth.signIn.newHere')}</p>
      <TextField
        label={t('common.field.fullName')}
        autoComplete="name"
        value={name}
        onChange={setName}
        error={errors.name ?? (refused['profile.name'] && t('common.error.checkFields'))}
      />
      <TextField
        label={t('common.field.email')}
        type="email"
        autoComplete="email"
        value={email}
        onChange={setEmail}
        error={errors.email ?? (refused['profile.email'] && t('common.validation.emailInvalid'))}
      />
      <CheckField label={t('auth.patient.adult')} checked={isAdult} onChange={setIsAdult} error={errors.adult} />
      <Loaded query={notice}>
        {(shown) =>
          shown && (
            <section className="space-y-2 rounded-card border border-outline-variant bg-surface-gray p-3">
              <h3 className="font-bold">{shown.title}</h3>
              {[shown.data, shown.use, shown.withdraw, shown.complain].filter(Boolean).map((part) => (
                <p key={part}>{part}</p>
              ))}
              <CheckField label={t('auth.patient.agree')} checked={agrees} onChange={setAgrees} error={errors.agree} />
            </section>
          )
        }
      </Loaded>
      <CheckField label={t('auth.patient.whatsapp')} checked={wantsWhatsapp} onChange={setWantsWhatsapp} />
      {whatsappNotice && <p>{[whatsappNotice.data, whatsappNotice.use, whatsappNotice.withdraw].join(' ')}</p>}
      {signIn.error && <p role="alert" className="font-semibold text-status-error-text">{errorText(t, signIn.error)}</p>}
      <Button type="submit" className="w-full" isBusy={signIn.isPending} disabled={!notice.data}>
        {t('auth.signIn.createAccount')}
      </Button>
    </form>
  );
};
