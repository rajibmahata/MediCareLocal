import { useSyncExternalStore } from 'react';
import { demoSession } from '../../demo/demoSession';
import { publicApi } from '../api/client';
import { createApiSession, createBrowserLock, createBrowserTabs, createSignedInClient } from './apiSession';
import type { SessionSource, SessionState } from './types';

export const apiSession = /* @__PURE__ */ createApiSession({
  client: publicApi,
  lock: /* @__PURE__ */ createBrowserLock(),
  tabs: /* @__PURE__ */ createBrowserTabs(),
});

/** For addresses that need a login. It adds the token and refreshes it. */
export const api = /* @__PURE__ */ createSignedInClient(apiSession);

export const session: SessionSource = __DEMO__ ? demoSession : apiSession;

export const useSession = (): SessionState => useSyncExternalStore(session.subscribe, session.getState);
