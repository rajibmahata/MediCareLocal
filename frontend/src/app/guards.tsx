import React from 'react';
import { Navigate, useOutletContext } from 'react-router';
import { LogIn } from 'lucide-react';
import { EmptyState, LoadingCards } from '../shared/components/ScreenState';
import { useI18n } from '../shared/i18n/useI18n';
import { useSession } from '../shared/session/session';
import type { PortalRole } from '../types';
import type { FrameContext } from './AppFrame';
import { homeOf } from './paths';

/**
 * Shows a portal only to the role it belongs to. This keeps people out of screens that are not for
 * them. The data is protected by the API, which checks every request on its own.
 */
export const PortalOnly: React.FC<{ portal: PortalRole; children: React.ReactNode }> = ({ portal, children }) => {
  const { t } = useI18n();
  const { status, user } = useSession();
  const { openSignIn } = useOutletContext<FrameContext>();

  if (status === 'starting') return <LoadingCards />;
  if (!user) {
    return (
      <EmptyState
        icon={LogIn}
        title={t('app.guard.title')}
        text={t('app.guard.help')}
        action={{ label: t('auth.signIn.button'), onPress: openSignIn }}
      />
    );
  }
  return user.portal === portal ? children : <Navigate to={homeOf(user)} replace />;
};

/** Pages for patients and for visitors. Doctors, clinics and admins go to their own portal. */
export const PatientOrVisitor: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { user } = useSession();
  return user && user.portal !== 'patient' ? <Navigate to={homeOf(user)} replace /> : children;
};
