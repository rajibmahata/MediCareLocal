import React, { Fragment, useEffect, useState } from 'react';
import { Outlet, ScrollRestoration, useLocation, useMatch, useNavigate } from 'react-router';
import { NativeAppShell, type PatientTab } from '../components/pwa/NativeAppShell';
import { nativeFeedback } from '../services/nativeFeedback';
import { useSession } from '../shared/session/session';
import { paths } from './paths';

export interface FrameContext {
  openSignIn: () => void;
}

const tabs: Record<PatientTab, string> = { home: paths.home, my_bookings: paths.bookings, account: paths.account };

/** The header, the menu and the sign-in window around every page. */
export const AppFrame: React.FC = () => {
  const { user } = useSession();
  const personId = user?.id ?? null;
  const [frame, setFrame] = useState({ personId, departures: 0, isSignInOpen: false });
  if (personId !== frame.personId) {
    // Signing in or out closes the sign-in window. A visitor who signs in has not left.
    setFrame({ personId, departures: frame.departures + (frame.personId === null ? 0 : 1), isSignInOpen: false });
  }
  const setIsSignInOpen = (isSignInOpen: boolean) => setFrame((now) => ({ ...now, isSignInOpen }));
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const isBooking = useMatch('/clinics/:clinicSlug/doctors/:doctorSlug/book/:slotId') !== null;
  const context: FrameContext = { openSignIn: () => setIsSignInOpen(true) };

  // The next person on this device must not land on the previous person's screen.
  // A visitor who signs in while booking stays where they are.
  const { departures, isSignInOpen } = frame;
  useEffect(() => {
    if (departures > 0) void navigate(paths.home, { replace: true });
  }, [departures, navigate]);

  const openTab = (Object.keys(tabs) as PatientTab[]).find((tab) => tabs[tab] === (pathname === paths.search ? paths.home : pathname)) ?? null;

  return (
    <NativeAppShell
      user={user}
      patientTab={openTab}
      onPatientTab={(tab) => void navigate(tabs[tab])}
      isBooking={isBooking}
      onOpenPrivacy={() => {
        nativeFeedback.tap();
        void navigate(paths.privacy);
      }}
      isSignInOpen={isSignInOpen}
      onSignInOpenChange={setIsSignInOpen}
    >
      <Fragment key={departures}>
        <Outlet context={context} />
      </Fragment>
      <ScrollRestoration />
    </NativeAppShell>
  );
};
