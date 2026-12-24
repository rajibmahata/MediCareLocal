import React, { useState } from 'react';
import { Download, LogOut, UserRound } from 'lucide-react';
import { APP_SLUG } from '../../config';
import type { Profile } from '../../features/account/data';
import { useExportData, useProfile, useUpdateProfile } from '../../features/account/hooks';
import { signOut } from '../../features/login/hooks';
import { validation } from '../../utils/validation';
import { Avatar } from '../../shared/components/Avatar';
import { downloadJson } from '../shared/downloadJson';
import { useI18n } from '../../shared/i18n/useI18n';
import { Loaded } from '../../shared/query/Loaded';
import type { SessionUser } from '../../shared/session/types';

interface CustomerAccountViewProps {
  user: SessionUser | null;
  onSignIn: () => void;
}

const focusRing = 'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#003d9b]';
const fieldClass = `min-h-12 w-full rounded-xl border border-slate-400 bg-white px-3 text-base text-slate-900 ${focusRing}`;
const primaryButton = `min-h-12 w-full rounded-xl bg-[#003d9b] px-4 font-bold text-white hover:bg-[#002f78] ${focusRing}`;
const plainButton = `flex min-h-12 w-full items-center justify-center gap-2 rounded-xl border border-slate-400 bg-white px-4 font-bold text-slate-800 hover:bg-slate-100 ${focusRing}`;

/** Name, phone number and email. Nothing else about a patient is kept. */
export const CustomerAccountView: React.FC<CustomerAccountViewProps> = ({ user, onSignIn }) => {
  const { t } = useI18n();
  const profile = useProfile();

  if (!user) {
    return (
      <div className="space-y-4 rounded-3xl border border-slate-200 bg-white p-6 text-center">
        <UserRound className="mx-auto h-12 w-12 text-slate-600" aria-hidden="true" />
        <h2 className="text-lg font-bold">{t('app.menu.myAccount')}</h2>
        <p>{t('patient.account.signInFirst')}</p>
        <button type="button" onClick={onSignIn} className={primaryButton}>{t('auth.signIn.button')}</button>
      </div>
    );
  }

  return (
    <section className="space-y-4 rounded-3xl border border-slate-200 bg-white p-5 text-sm">
      <Loaded query={profile}>{(details) => <ProfileCard profile={details} />}</Loaded>
      <button type="button" onClick={() => void signOut()} className={plainButton}>
        <LogOut className="h-5 w-5" aria-hidden="true" />
        {t('auth.signIn.signOut')}
      </button>
      <p className="text-slate-600">{t('privacy.center.promise')}</p>
    </section>
  );
};

const ProfileCard: React.FC<{ profile: Profile }> = ({ profile }) => {
  const { t } = useI18n();
  const updateProfile = useUpdateProfile();
  const exportData = useExportData();
  const [isEditing, setIsEditing] = useState(false);
  const [name, setName] = useState(profile.name);
  const [email, setEmail] = useState(profile.email);
  const [errors, setErrors] = useState<{ name?: string; email?: string }>({});

  const handleSave = (e: React.FormEvent) => {
    e.preventDefault();
    const nameCheck = validation.name(name);
    const emailCheck = validation.email(email);
    setErrors({ name: nameCheck.error, email: emailCheck.error });
    if (!nameCheck.isValid || !emailCheck.isValid) return;
    updateProfile.mutate({ name: name.trim(), email: email.trim() }, { onSuccess: () => setIsEditing(false) });
  };

  const handleCancel = () => {
    setName(profile.name);
    setEmail(profile.email);
    setErrors({});
    setIsEditing(false);
  };

  return (
    <>
      <div className="flex items-center gap-3">
        <Avatar name={profile.name} />
        <h2 className="text-lg font-bold">{t('app.menu.myAccount')}</h2>
      </div>

      {isEditing ? (
        <form onSubmit={handleSave} noValidate className="space-y-3">
          <div>
            <label htmlFor="account-name" className="mb-1 block font-bold">{t('common.field.fullName')}</label>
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
            <label htmlFor="account-email" className="mb-1 block font-bold">{t('common.field.emailOptional')}</label>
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
          <button type="submit" className={primaryButton}>{t('common.action.save')}</button>
          <button type="button" onClick={handleCancel} className={plainButton}>{t('common.action.cancel')}</button>
        </form>
      ) : (
        <>
          <dl className="space-y-3">
            <div>
              <dt className="text-slate-600">{t('common.field.fullName')}</dt>
              <dd className="font-bold">{profile.name}</dd>
            </div>
            <div>
              <dt className="text-slate-600">{t('common.field.mobile')}</dt>
              <dd className="font-bold">{profile.phone}</dd>
            </div>
            <div>
              <dt className="text-slate-600">{t('common.field.email')}</dt>
              <dd className="break-words font-bold">{profile.email || '-'}</dd>
            </div>
          </dl>
          <button type="button" onClick={() => setIsEditing(true)} className={plainButton}>{t('common.action.edit')}</button>
          <button
            type="button"
            onClick={() => exportData.mutate(undefined, { onSuccess: (data) => downloadJson(`${APP_SLUG}-my-data.json`, data) })}
            className={plainButton}
          >
            <Download className="h-5 w-5" aria-hidden="true" />
            {t('common.action.downloadData')}
          </button>
        </>
      )}
    </>
  );
};
