import { act } from 'react';
import { afterEach, describe, expect, it } from 'vitest';
import { authService } from '../services/authService';
import en from '../shared/i18n/locales/en.json';
import { openApp } from './page';

// QA-MIG-03: every screen has an address, and a portal opens only for its own role.

let app: Awaited<ReturnType<typeof openApp>>;
const open = async (address: string) => (app = await openApp(address));
const signInAs = (id: string | null) => act(async () => authService.viewAsDemoPerson(id));
const person = (role: string) => authService.getAllUsers().find((user) => user.role === role)!.id;

afterEach(() => app.close());

describe('role guards', () => {
  it.each(['/admin', '/clinic', '/doctor'])('sends a patient away from %s', async (address) => {
    await signInAs(person('patient'));
    await open(address);
    expect(app.address()).toBe('/');
    expect(app.text()).toContain(en['patient.home.searchLabel']);
  });

  it.each([
    ['doctor', '/doctor'],
    ['clinic', '/clinic'],
    ['admin', '/admin'],
  ])('keeps a %s in %s', async (role, home) => {
    await signInAs(person(role));
    await open('/');
    expect(app.address()).toBe(home);
    for (const other of ['/admin', '/clinic', '/doctor', '/bookings', '/account'].filter((path) => path !== home)) {
      await app.goTo(other);
      expect(app.address()).toBe(home);
    }
    await app.goTo('/privacy');
    expect(app.address()).toBe('/privacy');
  });

  it('asks a visitor to sign in and then shows the page that was asked for', async () => {
    await open('/admin');
    expect(app.address()).toBe('/admin');
    expect(app.text()).toContain(en['app.guard.title']);
    expect(app.text()).not.toContain(en['admin.portal.about']);

    await signInAs(person('admin'));
    await app.until(() => expect(app.text()).toContain(en['admin.portal.about']));
    expect(app.address()).toBe('/admin');
  });
});

describe('when the person changes', () => {
  it('goes home and shows nothing of the person before', async () => {
    const [first, second] = authService.getAllUsers().filter((user) => user.role === 'patient');
    await signInAs(first.id);
    await open('/account');
    await app.until(() => expect(app.text()).toContain(first.email));

    await signInAs(null);
    expect(app.address()).toBe('/');

    await signInAs(second.id);
    await app.goTo('/account');
    await app.until(() => expect(app.text()).toContain(second.email));
    expect(app.text()).not.toContain(first.email);
  });

  it('leaves a visitor who signs in on the same page', async () => {
    await open('/bookings');
    expect(app.text()).toContain(en['patient.bookings.signInFirst']);
    await signInAs(person('patient'));
    expect(app.address()).toBe('/bookings');
    expect(app.text()).not.toContain(en['patient.bookings.signInFirst']);
  });
});

describe('addresses', () => {
  it('opens a clinic and a doctor directly', async () => {
    await open('/clinics/cln-001');
    await app.until(() => expect(app.text()).toContain('Demo Family Clinic'));
    await app.goTo('/clinics/cln-001/doctors/doc-001');
    await app.until(() => expect(app.text()).toContain('Dr. Asha Demo'));
  });

  it.each(['/nothing-here', '/clinics/unknown', '/clinics/cln-001/doctors/unknown', '/clinics/cln-001/doctors/doc-001/book/unknown?date=2026-01-01'])(
    'says that %s does not exist',
    async (address) => {
      await open(address);
      await app.until(() => expect(app.text()).toContain(en['ui.notFound.title']));
    },
  );
});
