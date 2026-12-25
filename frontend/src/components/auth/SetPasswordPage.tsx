import React, { useEffect, useState } from 'react';
import { useSetPassword } from '../../features/login/hooks';
import { Button } from '../../shared/components/Button';
import { card } from '../../shared/components/styles';
import { TextField } from '../../shared/components/TextField';
import { useI18n } from '../../shared/i18n/useI18n';
import { errorText } from '../../shared/query/errorText';

const MIN_LENGTH = 12;

/** The page behind the link of an invitation or of a password reset. */
export const SetPasswordPage: React.FC<{ onSignIn: () => void }> = ({ onSignIn }) => {
  const { t } = useI18n();
  const [token] = useState(() => new URLSearchParams(window.location.hash.slice(1)).get('token') ?? '');
  const [password, setPassword] = useState('');
  const save = useSetPassword();

  // The link works like a password until it is used, so it does not stay in the address or the history.
  useEffect(() => {
    window.history.replaceState(window.history.state, '', window.location.pathname);
  }, []);

  if (save.isSuccess) {
    return (
      <section className={`${card} space-y-4`}>
        <p role="status">{t('auth.password.saved')}</p>
        <Button onClick={onSignIn}>{t('auth.signIn.button')}</Button>
      </section>
    );
  }

  return (
    <section className={`${card} space-y-4`}>
      <h2 className="text-lg font-bold">{t('auth.password.title')}</h2>
      {token ? (
        <form
          noValidate
          className="space-y-4"
          onSubmit={(e) => {
            e.preventDefault();
            save.mutate({ token, password });
          }}
        >
          <TextField
            label={t('auth.password.new')}
            hint={t('auth.password.rule')}
            type="password"
            autoComplete="new-password"
            value={password}
            onChange={setPassword}
            error={save.error && errorText(t, save.error)}
          />
          <Button type="submit" isBusy={save.isPending} disabled={password.length < MIN_LENGTH}>{t('auth.password.save')}</Button>
        </form>
      ) : (
        <p role="alert">{t('auth.password.linkInvalid')}</p>
      )}
    </section>
  );
};
