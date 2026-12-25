import { authService, type UserProfile } from '../services/authService';
import type { PortalRole } from '../types';
import { createSessionUser, type ApiRole, type SessionSource, type SessionState } from '../shared/session/types';

const roles: Record<PortalRole, ApiRole> = { patient: 'PATIENT', doctor: 'DOCTOR', clinic: 'CLINIC_ADMIN', admin: 'ROOT_ADMIN' };

const toState = (person: UserProfile | null): SessionState =>
  person ? { status: 'signedIn', user: createSessionUser(person.id, roles[person.role]) } : { status: 'visitor', user: null };

/** The signed-in person of the demo, in the same shape as the one of the API. */
function createDemoSession(): SessionSource {
  let state = toState(authService.getCurrentUser());
  const listeners = new Set<() => void>();
  authService.subscribe((person) => {
    if (person?.id === state.user?.id) return;
    state = toState(person);
    listeners.forEach((listener) => listener());
  });
  return {
    start: async () => {},
    getState: () => state,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    signOut: async () => authService.logout(),
  };
}

export const demoSession = /* @__PURE__ */ createDemoSession();
