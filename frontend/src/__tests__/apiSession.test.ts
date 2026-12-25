import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createApiClient, publicApi, read, type Schemas } from '../shared/api/client';
import { ApiError } from '../shared/api/errors';
import {
  createApiSession,
  createBrowserLock,
  createSignedInClient,
  type ApiSession,
  type Lock,
  type TabChannel,
  type TabMessage,
} from '../shared/session/apiSession';

// Session handling of MIG-02: token in memory, refresh one at a time, logout.

const MINUTE = 60_000;
let now: number;
let server: FakeServer;

/** Answers like the login addresses of the API: a cookie works once, and using it again ends the session. */
class FakeServer {
  cookie: string | null = null;
  person = 'patient-1';
  role: Schemas['Session']['role'] = 'PATIENT';
  isDown = false;
  calls: string[] = [];
  private validCookie: string | null = null;
  private validTokens = new Set<string>();
  private count = 0;

  private issue(): Response {
    this.count += 1;
    this.cookie = this.validCookie = `cookie-${this.count}`;
    const iat = 1_000_000 + this.count;
    const payload = btoa(JSON.stringify({ sub: this.person, iat, exp: iat + 900 })).replace(/\+/g, '-').replace(/\//g, '_').replace(/=/g, '');
    const accessToken = `h.${payload}.s`;
    this.validTokens.add(accessToken);
    return Response.json({ accessToken, expiresAt: '2000-01-01T00:00:00Z', role: this.role });
  }

  logInElsewhere(): void {
    this.issue();
  }

  endTokens(): void {
    this.validTokens.clear();
  }

  endSession(): void {
    this.validCookie = null;
    this.endTokens();
  }

  fetch = async (request: Request): Promise<Response> => {
    const path = new URL(request.url).pathname.replace('/api/v1', '');
    this.calls.push(path);
    if (this.isDown) throw new TypeError('Failed to fetch');
    const sent = this.cookie;
    await new Promise((resolve) => setTimeout(resolve, 1));
    const refused = Response.json({ error: { code: 'UNAUTHENTICATED', message: '', traceId: 'trace-1' } }, { status: 401 });

    if (path === '/auth/staff/login') return this.issue();
    if (path === '/auth/refresh') {
      if (sent && sent === this.validCookie) return this.issue();
      this.validCookie = null;
      return refused;
    }
    const token = request.headers.get('Authorization')?.replace('Bearer ', '');
    if (!token || !this.validTokens.has(token)) return refused;
    if (path === '/auth/logout') {
      this.endSession();
      this.cookie = null;
      return new Response(null, { status: 204 });
    }
    return Response.json([]);
  };
}

/** Tabs of one browser share the lock and the messages, as they share the cookie. */
function createBrowser() {
  const lock: Lock = createBrowserLock(null);
  const listeners: { tab: number; listener: (message: TabMessage) => void }[] = [];
  let tabs = 0;
  return {
    openTab(): ApiSession {
      const tab = ++tabs;
      const channel: TabChannel = {
        post: (message) => listeners.filter((l) => l.tab !== tab).forEach((l) => l.listener(message)),
        listen: (listener) => listeners.push({ tab, listener }),
      };
      return createApiSession({ client: createApiClient(), lock, tabs: channel, now: () => now });
    },
  };
}

const signIn = (session: ApiSession) =>
  session.signIn(() => read(publicApi.POST('/auth/staff/login', { body: { email: 'a@example.com', password: 'x' } })));
const countOf = (path: string) => server.calls.filter((call) => call === path).length;

beforeEach(() => {
  now = 5_000_000;
  server = new FakeServer();
  vi.stubGlobal('fetch', (request: Request) => server.fetch(request));
});
afterEach(() => vi.unstubAllGlobals());

describe('opening the app', () => {
  it('finds a visitor when there is no cookie', async () => {
    const session = createBrowser().openTab();
    expect(session.getState().status).toBe('starting');
    await session.start();
    expect(session.getState()).toEqual({ status: 'visitor', user: null });
  });

  it('finds the person again after a reload, with the portal of the role', async () => {
    server.role = 'FRONT_DESK';
    server.person = 'staff-7';
    server.logInElsewhere();
    const session = createBrowser().openTab();
    await session.start();
    expect(session.getState().user).toEqual({ id: 'staff-7', role: 'FRONT_DESK', portal: 'clinic' });
  });

  it('shows the public pages without a connection and asks again when it is back', async () => {
    server.logInElsewhere();
    server.isDown = true;
    const session = createBrowser().openTab();
    await session.start();
    expect(session.getState().status).toBe('visitor');

    server.isDown = false;
    window.dispatchEvent(new Event('online'));
    await vi.waitFor(() => expect(session.getState().status).toBe('signedIn'));
  });
});

describe('the access token', () => {
  it('is in no browser storage', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    const token = (await session.getToken())!;
    expect(token).toBeTruthy();
    expect(JSON.stringify([{ ...localStorage }, { ...sessionStorage }, document.cookie])).not.toContain(token);
  });

  it('is replaced shortly before it ends, whatever the clock of the phone says', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    const first = await session.getToken();
    now += 14 * MINUTE;
    expect(await session.getToken()).toBe(first);
    now += 0.8 * MINUTE;
    expect(await session.getToken()).not.toBe(first);
    expect(countOf('/auth/refresh')).toBe(1);
  });

  it('is replaced once when many requests are refused at the same time', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    server.endTokens();
    const api = createSignedInClient(session);
    const answers = await Promise.all([1, 2, 3].map(() => read(api.GET('/me/consents'))));
    expect(answers).toEqual([[], [], []]);
    expect(countOf('/auth/refresh')).toBe(1);
  });

  it('sends the same body again after a refused token', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    server.endTokens();
    const bodies: string[] = [];
    const answer = server.fetch;
    server.fetch = async (request) => {
      if (request.url.includes('/me/consents')) bodies.push(await request.clone().text());
      return answer(request);
    };
    const body = { granted: false, noticeVersion: '1' };
    await read(createSignedInClient(session).PUT('/me/consents/{purpose}', { params: { path: { purpose: 'public_review' } }, body }));
    expect(bodies.map((text) => JSON.parse(text))).toEqual([body, body]);
  });

  it('is not replaced again and again: a second refusal is the answer', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    server.endSession();
    await expect(read(createSignedInClient(session).GET('/me/consents'))).rejects.toMatchObject({ code: 'UNAUTHENTICATED', traceId: 'trace-1' });
    expect(session.getState().status).toBe('visitor');
    expect(countOf('/auth/refresh')).toBe(1);
  });

  it('stays when the refresh finds no connection', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    now += 20 * MINUTE;
    server.isDown = true;
    await expect(session.getToken()).rejects.toEqual(new ApiError('NO_CONNECTION'));
    expect(session.getState().status).toBe('signedIn');
    server.isDown = false;
    expect(await session.getToken()).toBeTruthy();
  });
});

describe('several tabs', () => {
  it('refresh one after the other, so that no cookie is used twice', async () => {
    server.logInElsewhere();
    const browser = createBrowser();
    const tabs = [browser.openTab(), browser.openTab(), browser.openTab()];
    await Promise.all(tabs.map((tab) => tab.start()));
    expect(tabs.map((tab) => tab.getState().status)).toEqual(['signedIn', 'signedIn', 'signedIn']);
  });

  it('all forget the person after a logout in one', async () => {
    const browser = createBrowser();
    const [first, second] = [browser.openTab(), browser.openTab()];
    await signIn(first);
    await vi.waitFor(() => expect(second.getState().status).toBe('signedIn'));
    await first.signOut();
    expect(second.getState().status).toBe('visitor');
    expect(await second.getToken()).toBeNull();
  });

  it('follow when somebody else signs in', async () => {
    const browser = createBrowser();
    const [first, second] = [browser.openTab(), browser.openTab()];
    await signIn(first);
    await vi.waitFor(() => expect(second.getState().user?.id).toBe('patient-1'));
    server.person = 'patient-2';
    await signIn(second);
    expect(first.getState().user).toBeNull();
    await vi.waitFor(() => expect(first.getState().user?.id).toBe('patient-2'));
  });
});

describe('logout', () => {
  it('ends the session on the server', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    await session.signOut();
    expect(session.getState().status).toBe('visitor');
    expect(server.cookie).toBeNull();
  });

  it('gets a new token first when the old one has ended', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    now += 20 * MINUTE;
    server.endTokens();
    await session.signOut();
    expect(server.calls.slice(-2)).toEqual(['/auth/refresh', '/auth/logout']);
    expect(server.cookie).toBeNull();
  });

  it('refreshes and tries again after a 401, because the cookie still works then', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    server.endTokens();
    await session.signOut();
    expect(server.calls.slice(-3)).toEqual(['/auth/logout', '/auth/refresh', '/auth/logout']);
    expect(server.cookie).toBeNull();
  });

  it('never says that it worked when the server was not reached', async () => {
    const session = createBrowser().openTab();
    await signIn(session);
    server.isDown = true;
    await expect(session.signOut()).rejects.toMatchObject({ code: 'NO_CONNECTION' });
    expect(session.getState().status).toBe('signedIn');
  });
});
