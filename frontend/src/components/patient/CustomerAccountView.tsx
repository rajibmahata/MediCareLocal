import React, { useState } from 'react';
import { Download, LogOut, UserRound } from 'lucide-react';
import type { LanguageCode } from '../../types';
import { APP_SLUG } from '../../config';
import { authService, type UserProfile } from '../../services/authService';
import { dbService } from '../../services/db';
import { TRANSLATIONS } from '../../services/i18n';
import { validation } from '../../utils/validation';
import { Avatar } from '../shared/Avatar';
import { downloadJson } from '../shared/downloadJson';

interface CustomerAccountViewProps {
  user: UserProfile | null;
  currentLanguage: LanguageCode;
  onSignIn: () => void;
}

const focusRing = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';
const fieldClass = `min-h-12 w-full rounded-xl border border-slate-400 bg-white px-3 text-base text-slate-900 ${focusRing}`;
const primaryButton = `min-h-12 w-full rounded-xl bg-[#003d9b] px-4 font-bold text-white hover:bg-[#002f78] ${focusRing}`;
const plainButton = `flex min-h-12 w-full items-center justify-center gap-2 rounded-xl border border-slate-400 bg-white px-4 font-bold text-slate-800 hover:bg-slate-100 ${focusRing}`;

/** Name, phone number and email. Nothing else about a patient is kept. */
export const CustomerAccountView: React.FC<CustomerAccountViewProps> = ({ user, currentLanguage, onSignIn }) => {
  const t = TRANSLATIONS[currentLanguage];
  const [isEditing, setIsEditing] = useState(false);
  const [name, setName] = useState(user?.name ?? '');
  const [email, setEmail] = useState(user?.email ?? '');
  const [errors, setErrors] = useState<{ name?: string; email?: string }>({});

  if (!user) {
    return (
      <div className="space-y-4 rounded-3xl border border-slate-200 bg-white p-6 text-center">
        <UserRound className="mx-auto h-12 w-12 text-slate-400" aria-hidden="true" />
        <h2 className="text-lg font-bold">{t.myAccount}</h2>
        <p>{t.signInForAccount}</p>
        <button type="button" onClick={onSignIn} className={primaryButton}>{t.signIn}</button>
      </div>
    );
  }

  const handleSave = (e: React.FormEvent) => {
    e.preventDefault();
    const nameCheck = validation.name(name);
    const emailCheck = validation.email(email);
    setErrors({ name: nameCheck.error, email: emailCheck.error });
    if (!nameCheck.isValid || !emailCheck.isValid) return;
    authService.updateCurrentUser({ name: name.trim(), email: email.trim() });
    setIsEditing(false);
  };

  const handleCancel = () => {
    setName(user.name);
    setEmail(user.email);
    setErrors({});
    setIsEditing(false);
  };

  return (
    <section className="space-y-4 rounded-3xl border border-slate-200 bg-white p-5 text-sm">
      <div className="flex items-center gap-3">
        <Avatar name={user.name} />
        <h2 className="text-lg font-bold">{t.myAccount}</h2>
      </div>

      {isEditing ? (
        <form onSubmit={handleSave} noValidate className="space-y-3">
          <div>
            <label htmlFor="account-name" className="mb-1 block font-bold">{t.fullName}</label>
            <input
              id="account-name"
              type="text"
              autoComplete="name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              aria-invalid={errors.name ? true : undefined}
              aria-describedby={errors.name ? 'account-name-error' : undefined}
              className={fieldClass}
            />
            {errors.name && <p id="account-name-error" role="alert" className="mt-1 font-semibold text-rose-700">{errors.name}</p>}
          </div>
          <div>
            <label htmlFor="account-email" className="mb-1 block font-bold">{t.emailOptional}</label>
            <input
              id="account-email"
              type="email"
              autoComplete="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              aria-invalid={errors.email ? true : undefined}
              aria-describedby={errors.email ? 'account-email-error' : undefined}
              className={fieldClass}
            />
            {errors.email && <p id="account-email-error" role="alert" className="mt-1 font-semibold text-rose-700">{errors.email}</p>}
          </div>
          <button type="submit" className={primaryButton}>{t.save}</button>
          <button type="button" onClick={handleCancel} className={plainButton}>{t.cancel}</button>
        </form>
      ) : (
        <>
          <dl className="space-y-3">
            <div>
              <dt className="text-slate-600">{t.fullName}</dt>
              <dd className="font-bold">{user.name}</dd>
            </div>
            <div>
              <dt className="text-slate-600">{t.mobileNumber}</dt>
              <dd className="font-bold">{user.phone}</dd>
            </div>
            <div>
              <dt className="text-slate-600">{t.emailLabel}</dt>
              <dd className="break-words font-bold">{user.email || '-'}</dd>
            </div>
          </dl>
          <button type="button" onClick={() => setIsEditing(true)} className={plainButton}>{t.edit}</button>
          <button
            type="button"
            onClick={async () => downloadJson(`${APP_SLUG}-my-data.json`, await dbService.exportAllUserData(user.phone))}
            className={plainButton}
          >
            <Download className="h-5 w-5" aria-hidden="true" />
            {t.downloadData}
          </button>
          <button type="button" onClick={() => authService.logout()} className={plainButton}>
            <LogOut className="h-5 w-5" aria-hidden="true" />
            {t.signOut}
          </button>
        </>
      )}

      <p className="text-slate-600">{t.privacyPromise}</p>
    </section>
  );
};
