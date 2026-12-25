import type { Schemas } from '../api/client';
import type { PortalRole } from '../../types';

export type ApiRole = Schemas['Session']['role'];

/** The signed-in person. Name, phone and email are server data, so they come from a query. */
export interface SessionUser {
  id: string;
  role: ApiRole;
  /** The part of the app that belongs to this role. */
  portal: PortalRole;
}

/** `starting` is the short time after opening the page in which the app asks who is signed in. */
export type SessionState = { status: 'starting' | 'visitor'; user: null } | { status: 'signedIn'; user: SessionUser };

/** Who is signed in. The API and the demo each have one. */
export interface SessionSource {
  start: () => Promise<void>;
  getState: () => SessionState;
  subscribe: (listener: () => void) => () => void;
  /** Throws an ApiError when the server could not end the session. The person is then still signed in. */
  signOut: (options?: { everywhere?: boolean }) => Promise<void>;
}

const portals: Record<ApiRole, PortalRole> = {
  PATIENT: 'patient',
  DOCTOR: 'doctor',
  FRONT_DESK: 'clinic',
  CLINIC_ADMIN: 'clinic',
  ADMIN: 'admin',
  ROOT_ADMIN: 'admin',
};

export const createSessionUser = (id: string, role: ApiRole): SessionUser => ({ id, role, portal: portals[role] });
