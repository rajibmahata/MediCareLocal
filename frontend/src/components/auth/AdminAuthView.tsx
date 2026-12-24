import React, { useState } from 'react';
import { authService, type UserProfile } from '../../services/authService';
import { nativeFeedback } from '../../services/nativeFeedback';
import { useI18n } from '../../shared/i18n/useI18n';

interface AdminAuthViewProps {
  onSuccess: (user: UserProfile) => void;
}

const fieldClass =
  'min-h-12 w-full rounded-xl border border-slate-400 bg-white px-3 text-base text-slate-900 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';

export const AdminAuthView: React.FC<AdminAuthViewProps> = ({ onSuccess }) => {
  const { t } = useI18n();
  const [email, setEmail] = useState('');
  const [code, setCode] = useState('');
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const result = authService.loginAdmin(email, code);
    if (result.success) {
      onSuccess(result.user);
      return;
    }
    setError(result.reason === 'no_account' ? t('auth.signIn.noAccount') : t('auth.code.wrong'));
    nativeFeedback.error();
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-3 text-sm">
      <div>
        <label htmlFor="admin-email" className="mb-1 block font-bold">{t('auth.signIn.adminEmail')}</label>
        <input id="admin-email" type="text" required autoComplete="username" value={email} onChange={(e) => setEmail(e.target.value)} className={fieldClass} />
      </div>
      <div>
        <label htmlFor="admin-code" className="mb-1 block font-bold">{t('auth.code.label')}</label>
        <input
          id="admin-code"
          type="text"
          inputMode="numeric"
          autoComplete="one-time-code"
          required
          maxLength={6}
          value={code}
          onChange={(e) => setCode(e.target.value.replace(/\D/g, ''))}
          className={`${fieldClass} font-mono tracking-widest`}
        />
      </div>
      {error && <p role="alert" className="font-semibold text-rose-700">{error}</p>}
      <button
        type="submit"
        className="min-h-12 w-full rounded-xl bg-[#003d9b] font-bold text-white hover:bg-[#002f78] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]"
      >
        {t('auth.signIn.button')}
      </button>
    </form>
  );
};
