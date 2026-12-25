import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Schemas } from '../shared/api/client';
import en from '../shared/i18n/locales/en.json';
import { session } from '../shared/session/session';
import { openApp } from './page';

// MIG-02: the screens that use the real API today, against its contract.

type Handler = (body: Record<string, unknown>) => Response;
let app: Awaited<ReturnType<typeof openApp>>;
let calls: { path: string; body: Record<string, unknown> }[];
let handlers: Record<string, Handler>;

const refuse = (status: number, code: string) => Response.json({ error: { code, message: 'x', traceId: 't' } }, { status });
const login = (role: Schemas['Session']['role'], sub = 'person-1'): Response => {
  const payload = btoa(JSON.stringify({ sub, iat: 0, exp: 900 })).replace(/=/g, '');
  return Response.json({ accessToken: `h.${payload}.s`, expiresAt: '2030-01-01T00:00:00Z', role });
};
const notice = (purpose: string, locale: string) => ({
  purpose, version: '2026-12-24', locale, title: `Title ${purpose} ${locale}`,
  data: 'What we keep', use: 'How we use it', withdraw: 'This closes your account', complain: 'Where to complain',
});
const sent = (path: string) => calls.filter((call) => call.path === path).map((call) => call.body);

beforeEach(async () => {
  calls = [];
  handlers = {
    'POST /auth/refresh': () => refuse(401, 'UNAUTHENTICATED'),
    'POST /auth/logout': () => new Response(null, { status: 204 }),
    'GET /public/consent-notices': () => Response.json([notice('account_booking', 'en'), notice('account_booking', 'hi'), { ...notice('whatsapp_messages', 'en'), data: 'About WhatsApp' }]),
  };
  vi.stubGlobal('fetch', async (request: Request) => {
    const path = `${request.method} ${new URL(request.url).pathname.replace('/api/v1', '')}`;
    const text = await request.text();
    const body = text ? (JSON.parse(text) as Record<string, unknown>) : {};
    calls.push({ path, body });
    return handlers[path]?.(body) ?? refuse(404, 'NOT_FOUND');
  });
  await session.start();
});

afterEach(async () => {
  await session.signOut();
  await app.close();
});

const signInIsClosed = () => app.until(() => expect(app.element.querySelector('[role="dialog"]')).toBeNull());

async function openSignIn(address = '/') {
  app = await openApp(address);
  await app.press(app.button(en['auth.signIn.button']));
}

describe('patient login', () => {
  const PHONE = '9000000001';
  async function enterCode() {
    handlers['POST /auth/otp'] = () => Response.json({ challengeId: 'challenge-1' }, { status: 202 });
    await openSignIn();
    await app.type(app.field(en['common.field.mobile']), PHONE);
    await app.press(app.button(en['auth.code.send']));
    await app.until(() => expect(app.field(en['auth.code.label'])).toBeTruthy());
    await app.type(app.field(en['auth.code.label']), '482913');
    await app.press(app.button(en['auth.code.check']));
  }

  it('signs in a person who has an account', async () => {
    handlers['POST /auth/otp/verify'] = () => login('PATIENT');
    await enterCode();
    await app.until(() => expect(session.getState().user).toEqual({ id: 'person-1', role: 'PATIENT', portal: 'patient' }));
    expect(sent('POST /auth/otp')).toEqual([{ phone: `+91${PHONE}` }]);
    await signInIsClosed();
  });

  it('asks a new person for details, age and consent before the account is made', async () => {
    handlers['POST /auth/otp/verify'] = (body) => (body.profile ? login('PATIENT') : refuse(422, 'PROFILE_REQUIRED'));
    await enterCode();
    await app.until(() => expect(app.text()).toContain('Title account_booking en'));
    expect(app.text()).toContain('About WhatsApp');
    for (const label of ['auth.patient.adult', 'auth.patient.agree', 'auth.patient.whatsapp'] as const) {
      expect(app.field(en[label]).checked).toBe(false);
    }

    await app.press(app.button(en['auth.signIn.createAccount']));
    expect(app.text()).toContain(en['auth.patient.adultMissing']);
    expect(app.text()).toContain(en['patient.booking.agreeFirst']);
    expect(sent('POST /auth/otp/verify')).toHaveLength(1);

    await app.type(app.field(en['common.field.fullName']), 'Test Person');
    await app.type(app.field(en['common.field.email']), 'test@example.com');
    await app.press(app.field(en['auth.patient.adult']));
    await app.press(app.field(en['auth.patient.agree']));
    await app.press(app.button(en['auth.signIn.createAccount']));
    await signInIsClosed();
    expect(session.getState().status).toBe('signedIn');
    expect(sent('POST /auth/otp/verify')[1]).toEqual({
      challengeId: 'challenge-1',
      code: '482913',
      profile: {
        name: 'Test Person', email: 'test@example.com', adultConfirmed: true,
        noticeVersion: '2026-12-24', whatsappConsent: false, locale: 'en',
      },
    });
  });

  it('says that the code is wrong', async () => {
    handlers['POST /auth/otp/verify'] = () => refuse(400, 'OTP_INVALID');
    await enterCode();
    await app.until(() => expect(app.text()).toContain(en['auth.code.wrong']));
    expect(session.getState().status).toBe('visitor');
  });

  it('keeps no token and no phone number in the browser', async () => {
    handlers['POST /auth/otp/verify'] = () => login('PATIENT');
    await enterCode();
    await app.until(() => expect(session.getState().status).toBe('signedIn'));
    const saved = JSON.stringify({ ...localStorage, ...sessionStorage }) + document.cookie;
    expect(saved).not.toMatch(/h\.|9000000001/);
  });
});

describe('staff login', () => {
  async function enterPassword() {
    await openSignIn();
    await app.press(app.button(en['auth.signIn.staff']));
    await app.type(app.field(en['common.field.email']), 'staff@example.com');
    await app.type(app.field(en['auth.staff.password']), 'a long password');
    await app.press(dialogButton('auth.signIn.button'));
  }
  const dialogButton = (key: 'auth.signIn.button' | 'auth.password.send') =>
    [...app.element.querySelectorAll<HTMLButtonElement>('[role="dialog"] button')].find((b) => b.textContent?.trim() === en[key])!;

  it('asks for the code of the authenticator app and opens the own portal', async () => {
    handlers['POST /auth/staff/login'] = (body) => (body.totpCode === '111222' ? login('CLINIC_ADMIN') : refuse(401, 'TOTP_REQUIRED'));
    await enterPassword();
    await app.until(() => expect(app.text()).toContain(en['auth.staff.codeHelp']));
    await app.type(app.field(en['auth.code.label']), '111222');
    await app.press(dialogButton('auth.signIn.button'));
    await app.until(() => expect(app.address()).toBe('/clinic'));
    await app.until(() => expect(app.text()).toContain(en['ui.notReady.title']));
  });

  it('sets up the authenticator app the first time', async () => {
    let isConfirmed = false;
    handlers['POST /auth/staff/login'] = () => (isConfirmed ? login('ADMIN') : refuse(403, 'TOTP_SETUP_REQUIRED'));
    handlers['POST /auth/staff/totp'] = (body) => {
      isConfirmed = body.code === '333444';
      return Response.json(isConfirmed ? {} : { otpauthUri: 'otpauth://totp/App:staff?secret=JBSWY3DPEHPK3PXP&issuer=App' });
    };
    await enterPassword();
    await app.until(() => expect(app.text()).toContain('JBSWY3DPEHPK3PXP'));
    expect(app.element.querySelector(`[aria-label="${en['auth.staff.qrLabel']}"]`)).toBeTruthy();
    await app.type(app.field(en['auth.code.label']), '333444');
    await app.press(dialogButton('auth.signIn.button'));
    await app.until(() => expect(app.address()).toBe('/admin'));
    await signInIsClosed();
  });

  it('does not say if the email or the password is wrong', async () => {
    handlers['POST /auth/staff/login'] = () => refuse(401, 'LOGIN_FAILED');
    await enterPassword();
    await app.until(() => expect(app.text()).toContain(en['auth.staff.failed']));
  });

  it('asks for a new password by email', async () => {
    handlers['POST /auth/password-reset'] = () => new Response(null, { status: 202 });
    await openSignIn();
    await app.press(app.button(en['auth.signIn.staff']));
    await app.press(app.button(en['auth.password.forgot']));
    await app.type(app.field(en['common.field.email']), 'staff@example.com');
    await app.press(dialogButton('auth.password.send'));
    await app.until(() => expect(app.text()).toContain(en['auth.password.sent']));
    expect(sent('POST /auth/password-reset')).toEqual([{ email: 'staff@example.com' }]);
  });
});

describe('the page behind the link of an invitation', () => {
  afterEach(() => window.history.replaceState(null, '', '/'));

  it('takes the token out of the address and saves the password', async () => {
    window.history.replaceState(null, '', '/set-password#token=secret-token');
    handlers['POST /auth/invitations/accept'] = () => new Response(null, { status: 204 });
    app = await openApp('/set-password');
    expect(window.location.href).not.toContain('secret-token');

    const save = () => app.button(en['auth.password.save']);
    await app.type(app.field(en['auth.password.new']), 'too short');
    expect(save().disabled).toBe(true);
    await app.type(app.field(en['auth.password.new']), 'long enough password');
    await app.press(save());
    await app.until(() => expect(app.text()).toContain(en['auth.password.saved']));
    expect(sent('POST /auth/invitations/accept')).toEqual([{ token: 'secret-token', password: 'long enough password' }]);
  });
});

describe('consents of the signed-in person', () => {
  it('asks before it withdraws the consent that closes the account, and then signs out', async () => {
    handlers['POST /auth/refresh'] = () => login('PATIENT');
    handlers['GET /me/consents'] = () =>
      Response.json([{ purpose: 'account_booking', granted: true, noticeVersion: '2026-12-24', grantedAt: '2026-12-24T10:00:00Z' }]);
    handlers['PUT /me/consents/account_booking'] = () => Response.json({ purpose: 'account_booking', granted: false, noticeVersion: '2026-12-24' });
    await session.start();
    app = await openApp('/privacy');
    await app.until(() => expect(app.text()).toContain('Title account_booking en'));

    await app.press(app.button(en['privacy.center.withdraw']));
    expect(app.text()).toContain('This closes your account');
    expect(sent('PUT /me/consents/account_booking')).toEqual([]);

    await app.press(app.button(en['privacy.center.withdrawYes']));
    await app.until(() => expect(session.getState().status).toBe('visitor'));
    expect(sent('PUT /me/consents/account_booking')).toEqual([{ granted: false, noticeVersion: '2026-12-24', locale: 'en' }]);
    expect(sent('POST /auth/logout')).toHaveLength(1);
  });
});

describe('what the API cannot do yet', () => {
  it('says that search is not ready instead of showing an empty list', async () => {
    app = await openApp('/');
    await app.until(() => expect(app.text()).toContain(en['ui.notReady.title']));
    expect(app.text()).not.toContain(en['patient.home.noClinics']);
  });

  it('says that a failed sign-out did not happen', async () => {
    handlers['POST /auth/refresh'] = () => login('PATIENT');
    await session.start();
    app = await openApp('/account');
    handlers['POST /auth/logout'] = () => refuse(500, 'INTERNAL_ERROR');
    await app.press(app.button(en['auth.signIn.signOut']));
    await app.until(() => expect(app.text()).toContain(en['common.error.generic']));
    expect(session.getState().status).toBe('signedIn');
    handlers['POST /auth/logout'] = () => new Response(null, { status: 204 });
  });
});
