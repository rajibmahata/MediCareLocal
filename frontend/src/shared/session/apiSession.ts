import { createApiClient, read, withToken, type ApiClient, type Schemas } from '../api/client';
import { hasCode } from '../api/errors';
import { createSessionUser, type SessionSource, type SessionState } from './types';

/** Runs work one at a time, in all tabs of this browser together. */
export type Lock = <T>(work: () => Promise<T>) => Promise<T>;

/** Tells the other tabs that somebody signed in or out. It never carries a token. */
export interface TabChannel {
  post: (message: TabMessage) => void;
  listen: (listener: (message: TabMessage) => void) => void;
}
export type TabMessage = 'signed-in' | 'signed-out';

interface Dependencies {
  /** A client without a token, for the login addresses. */
  client: ApiClient;
  lock: Lock;
  tabs: TabChannel;
  now?: () => number;
}

interface Token {
  value: string;
  /** On the clock of this device. */
  endsAt: number;
}

export interface ApiSession extends SessionSource {
  /** Sends a login and keeps the session that comes back. */
  signIn: (login: () => Promise<Schemas['Session']>) => Promise<void>;
  getToken: () => Promise<string | null>;
  replaceToken: (refused: string) => Promise<string | null>;
}

const starting: SessionState = { status: 'starting', user: null };
const visitor: SessionState = { status: 'visitor', user: null };

// A request may be on its way for a moment, so a token is replaced a little before it ends.
const SPARE_TIME = 30_000;

/** The id and the lifetime in an access token. The signature is the business of the API. */
function readToken(token: string): { id: string; lifetime: number } {
  const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
  const { sub, iat, exp } = JSON.parse(atob(payload)) as { sub: string; iat: number; exp: number };
  return { id: sub, lifetime: (exp - iat) * 1000 };
}

/**
 * The session with the real API. The access token is only in memory. The refresh token is in a cookie
 * that no script can read, and it works once: using it twice ends the session. So everything that
 * changes the cookie runs inside the lock.
 */
export function createApiSession({ client, lock, tabs, now = Date.now }: Dependencies): ApiSession {
  let state = starting;
  let token: Token | null = null;
  let refreshing: Promise<void> | null = null;
  const listeners = new Set<() => void>();

  function setState(next: SessionState): void {
    if (next.status === state.status && next.user?.id === state.user?.id && next.user?.role === state.user?.role) return;
    state = next;
    listeners.forEach((listener) => listener());
  }

  function keep(session: Schemas['Session']): void {
    const { id, lifetime } = readToken(session.accessToken);
    // The clock of a phone can be wrong, so only the lifetime of the token counts.
    token = { value: session.accessToken, endsAt: now() + lifetime };
    setState({ status: 'signedIn', user: createSessionUser(id, session.role) });
  }

  function forget(): void {
    token = null;
    setState(visitor);
  }

  async function refreshInsideLock(): Promise<void> {
    try {
      keep(await read(client.POST('/auth/refresh')));
    } catch (error) {
      if (!hasCode(error, 'UNAUTHENTICATED')) throw error;
      forget();
    }
  }

  const refresh = (): Promise<void> => {
    refreshing ??= lock(refreshInsideLock).finally(() => {
      refreshing = null;
    });
    return refreshing;
  };

  const isFresh = (): boolean => token !== null && token.endsAt - now() > SPARE_TIME;

  async function start(): Promise<void> {
    try {
      await refresh();
    } catch {
      // No connection, so nobody knows yet. The person sees the public pages, and it is asked again later.
      setState(visitor);
      window.addEventListener('online', () => void start(), { once: true });
    }
  }

  tabs.listen((message) => {
    if (message === 'signed-out') return forget();
    // The cookie may now belong to somebody else, so this tab asks again who is signed in.
    token = null;
    setState(starting);
    void start();
  });

  const sendLogout = (everywhere: boolean) =>
    read(
      client.POST('/auth/logout', {
        params: { query: { everywhere } },
        headers: { Authorization: `Bearer ${token?.value}` },
      }),
    );

  return {
    start,
    getState: () => state,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },

    signIn: (login) =>
      lock(async () => {
        keep(await login());
        tabs.post('signed-in');
      }),

    async getToken() {
      if (state.status === 'starting') await refresh();
      else if (token && !isFresh()) await refresh();
      return token?.value ?? null;
    },

    async replaceToken(refused) {
      // Another request may have replaced it in the meantime.
      if (token?.value === refused) await refresh();
      return token?.value ?? null;
    },

    signOut: ({ everywhere = false } = {}) =>
      lock(async () => {
        if (!isFresh()) await refreshInsideLock();
        try {
          if (token) await sendLogout(everywhere);
        } catch (error) {
          // The cookie still works after a 401, so the session is not over yet.
          if (!hasCode(error, 'UNAUTHENTICATED')) throw error;
          await refreshInsideLock();
          if (token) await sendLogout(everywhere);
        }
        forget();
        tabs.post('signed-out');
      }),
  };
}

const LOCK_NAME = 'session-cookie';

/** Browsers without the Web Locks API only get one queue for each tab. */
export function createBrowserLock(locks: LockManager | null = navigator.locks ?? null): Lock {
  if (locks) return (work) => locks.request(LOCK_NAME, work) as ReturnType<typeof work>;
  let last: Promise<unknown> = Promise.resolve();
  return (work) => {
    const result = last.then(work, work);
    last = result.catch(() => {});
    return result;
  };
}

export function createBrowserTabs(): TabChannel {
  if (typeof BroadcastChannel === 'undefined') return { post: () => {}, listen: () => {} };
  const channel = new BroadcastChannel('session');
  return {
    post: (message) => channel.postMessage(message),
    listen: (listener) => channel.addEventListener('message', (event: MessageEvent<TabMessage>) => listener(event.data)),
  };
}

/** A client for addresses that need a login. */
export const createSignedInClient = (session: ApiSession): ApiClient => createApiClient(withToken(session));

