import React, { useState } from 'react';
import { authService, type UserProfile } from '../../services/authService';
import { validation } from '../../utils/validation';
import { PhoneCodeStep } from '../shared/PhoneCodeStep';
import { useI18n } from '../../shared/i18n/useI18n';

interface CustomerAuthViewProps {
  onSuccess: (user: UserProfile) => void;
}

const fieldClass =
  'min-h-12 w-full rounded-xl border border-slate-400 bg-white px-3 text-base text-slate-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';

/** One way in for patients: phone number, code, and a name the first time. */
export const CustomerAuthView: React.FC<CustomerAuthViewProps> = ({ onSuccess }) => {
  const { t } = useI18n();
  const [phone, setPhone] = useState('');
  const [confirmedCode, setConfirmedCode] = useState<string | null>(null);
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [errors, setErrors] = useState<{ name?: string; email?: string }>({});

  const handleConfirmed = (code: string) => {
    const result = authService.loginCustomer(phone, code);
    if (result.success) onSuccess(result.user);
    else setConfirmedCode(code);
  };

  const handleRegister = (e: React.FormEvent) => {
    e.preventDefault();
    const nameCheck = validation.name(name);
    const emailCheck = validation.email(email);
    setErrors({ name: nameCheck.error, email: emailCheck.error });
    if (!nameCheck.isValid || !emailCheck.isValid) return;
    onSuccess(authService.registerCustomer({ name, phone, email }));
  };

  return (
    <div className="space-y-4 text-sm">
      <PhoneCodeStep
        phone={phone}
        onPhoneChange={(value) => {
          setPhone(value);
          setConfirmedCode(null);
        }}
        isConfirmed={confirmedCode !== null}
        onConfirmed={handleConfirmed}
      />

      {confirmedCode && (
        <form onSubmit={handleRegister} noValidate className="space-y-3">
          <p>{t('auth.signIn.newHere')}</p>
          <div>
            <label htmlFor="register-name" className="mb-1 block font-bold">{t('common.field.fullName')}</label>
            <input
              id="register-name"
              type="text"
              autoComplete="name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              aria-invalid={errors.name ? true : undefined}
              aria-describedby={errors.name ? 'register-name-error' : undefined}
              className={fieldClass}
            />
            {errors.name && <p id="register-name-error" role="alert" className="mt-1 font-semibold text-rose-700">{errors.name}</p>}
          </div>
          <div>
            <label htmlFor="register-email" className="mb-1 block font-bold">{t('common.field.emailOptional')}</label>
            <input
              id="register-email"
              type="email"
              autoComplete="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              aria-invalid={errors.email ? true : undefined}
              aria-describedby={errors.email ? 'register-email-error' : undefined}
              className={fieldClass}
            />
            {errors.email && <p id="register-email-error" role="alert" className="mt-1 font-semibold text-rose-700">{errors.email}</p>}
          </div>
          <button
            type="submit"
            className="min-h-12 w-full rounded-xl bg-[#003d9b] font-bold text-white hover:bg-[#002f78] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]"
          >
            {t('auth.signIn.createAccount')}
          </button>
        </form>
      )}
    </div>
  );
};
