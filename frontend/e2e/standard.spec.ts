import { expect, test, type Page } from '@playwright/test';
import en from '../src/shared/i18n/locales/en.json' with { type: 'json' };
import { expectNoSeriousProblem, openIn, outsideTheScreen, texts, type Language } from './screens';
import appConfig from '../app.config.json' with { type: 'json' };

// The build people get: no demo people, no demo code, no demo tools.

test('shows no demo tools, and forms for the real sign-in', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { name: appConfig.name })).toBeVisible();
  await expect(page.getByText(/demo/i)).toHaveCount(0);
  await expect(page.getByLabel(en['patient.home.searchLabel'])).toHaveValue('');

  await page.getByRole('button', { name: 'Sign in' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByLabel('10-digit mobile number')).toHaveValue('');
  expect(await outsideTheScreen(page)).toEqual([]);
  await dialog.getByRole('button', { name: en['auth.signIn.staff'] }).click();
  await expect(dialog.getByLabel('Email')).toHaveValue('');
  await expect(dialog.getByLabel('Password')).toHaveValue('');
  expect(await outsideTheScreen(page)).toEqual([]);
  await expectNoSeriousProblem(page, 'staff sign-in');
});

test('a portal address asks a visitor to sign in', async ({ page }) => {
  for (const address of ['/admin', '/clinic', '/doctor']) {
    await page.goto(address);
    await expect(page.getByText(en['app.guard.title'])).toBeVisible();
    expect(new URL(page.url()).pathname).toBe(address);
  }
});

test('the built files hold no demo person, no demo code and no browser database', async ({ page, request }) => {
  await page.goto('/');
  const scripts = await page.locator('script[src]').evaluateAll((all) => all.map((s) => s.getAttribute('src') ?? ''));
  expect(scripts.length).toBeGreaterThan(0);
  for (const src of scripts) {
    const code = await (await request.get(src)).text();
    expect(code.match(/Demo Patient|Dr\. Asha|DEMO-DOC|["'`]123456["'`]|clinic_booking/), src).toBeNull();
  }
});

test('the app can be installed: name and icons are there', async ({ page, request }) => {
  await page.goto('/');
  const href = await page.locator('link[rel="manifest"]').getAttribute('href');
  const manifest = await (await request.get(href ?? '')).json();
  expect(manifest.name).toBe(appConfig.name);
  for (const icon of manifest.icons) {
    const answer = await request.get(icon.src);
    expect(answer.headers()['content-type']).toContain('image/');
  }
});

test('opens without internet and keeps no answer from the API', async ({ page, context }) => {
  await page.goto('/');
  await page.evaluate(async () => {
    await navigator.serviceWorker.ready;
    await fetch('/api/health');
  });
  await page.reload();
  const saved = await page.evaluate(async () => {
    const names = await caches.keys();
    const lists = await Promise.all(names.map(async (name) => (await caches.open(name)).keys()));
    return lists.flat().map((r) => new URL(r.url).pathname);
  });
  expect(saved).toContain('/');
  expect(saved.filter((path) => path.startsWith('/api'))).toEqual([]);

  await context.setOffline(true);
  await page.reload();
  await expect(page.getByRole('heading', { name: appConfig.name })).toBeVisible();
  await expect(page.getByText(/You are offline/)).toBeVisible();
});

test('asks no other site for anything, fonts included', async ({ page, baseURL }) => {
  const others: string[] = [];
  page.on('request', (request) => {
    if (/^https?:/.test(request.url()) && !request.url().startsWith(baseURL!)) others.push(request.url());
  });
  await page.goto('/');
  await page.getByLabel('Language').selectOption('bn');
  await expect(page.locator('html')).toHaveAttribute('lang', 'bn');
  await page.waitForLoadState('networkidle');
  expect(others).toEqual([]);
});

// UI-02 and QA-UI-01: the states that the demo cannot show, with answers that the test makes up.
test.describe('search screens that have bad news', () => {
  test.use({ serviceWorkers: 'block' });
  const LONG = 'শ্রীরামকৃষ্ণ সেবাপ্রতিষ্ঠান বহুমুখী দন্তচিকিৎসা ও পুনর্বাসন কেন্দ্র, দক্ষিণ কলকাতা শাখা';
  const clinicCard = { id: 'c1', slug: 'test', name: LONG, distanceKm: 1.2, doctorCount: 1, specialties: [{ en: 'Dentist', bn: LONG }], nextFreeAt: null };
  const doctorCard = { id: 'd1', slug: 'test', name: LONG, category: { en: 'Dentist' }, ratingAverage: 4.6, ratingCount: 3, nextFreeAt: null };
  const clinic = {
    id: 'c1', slug: 'test', name: LONG, phone: '+910000000001', address: { line1: LONG, city: 'Kolkata', district: 'Kolkata', state: 'West Bengal' },
    location: { lat: 22.5, lng: 88.3 }, openingHours: [], doctors: [doctorCard],
  };
  const doctor = {
    ...doctorCard, qualification: LONG, specialisation: null, registrationNumber: 'REG-77', registrationCouncil: LONG, hiddenReviewCount: 2, clinics: [clinicCard],
  };
  const area = { pinCode: '700029', area: LONG, district: 'Kolkata' };
  const found = { items: [clinicCard], nearestAreas: [], matchedArea: area, nextCursor: null };

  type Answers = Record<string, unknown>;
  const good: Answers = {
    '/categories': [{ id: 'x', name: { en: 'Dentist', bn: LONG }, description: { en: '' }, parentId: null, active: true, sortOrder: 1 }],
    '/search/areas': [], '/search/clinics': found, '/public/clinics/test': clinic, '/public/doctors/test': doctor,
    '/public/doctors/test/reviews': { items: [], hiddenCount: 2, nextCursor: null },
  };
  const answerWith = (page: Page, more: Answers | 'error' | 'never') =>
    page.route('**/api/v1/**', async (route) => {
      const path = new URL(route.request().url()).pathname.replace('/api/v1', '');
      if (path === '/auth/refresh') return route.fulfill({ status: 401, json: { error: { code: 'UNAUTHENTICATED', message: '', traceId: '' } } });
      if (more === 'never') return;
      if (more === 'error') return route.fulfill({ status: 429, json: { error: { code: 'RATE_LIMITED', message: '', traceId: '' } } });
      return route.fulfill({ json: { ...good, ...more }[path] });
    });
  const screens = { P1: '/', P2: '/search?q=ballygunge', P3: '/clinics/test', P4: '/clinics/test/doctors/test' };

  for (const language of ['en', 'bn'] as Language[]) {
    const t = texts[language];
    const look = async (page: Page, name: string) => {
      await expectNoSeriousProblem(page, name);
      expect.soft(await outsideTheScreen(page), name).toEqual([]);
      await page.screenshot({ path: test.info().outputPath(`${name}.png`), fullPage: true });
    };
    test.describe(language, () => {
      test.use({ viewport: { width: 320, height: 640 } });

      test('loading, failed and offline have no serious problem and fit', async ({ page, context }) => {
        for (const [screen, address] of Object.entries(screens)) {
          await answerWith(page, 'never');
          await openIn(page, language, address);
          await expect(page.getByRole('main').getByText(t['common.label.loading'])).toBeAttached();
          await look(page, `${screen} loading`);
          await page.unrouteAll({ behavior: 'ignoreErrors' });

          await answerWith(page, 'error');
          await page.reload();
          await expect(page.getByRole('main').getByRole('alert')).toContainText(t['ui.error.title']);
          await look(page, `${screen} failed`);
          await page.unrouteAll({ behavior: 'ignoreErrors' });

          await page.route('**/api/v1/**', async (route) => {
            // The page and its language are there already. The phone loses its connection before the answer.
            await page.getByRole('button', { name: t['app.menu.findCare'] }).first().waitFor();
            await context.setOffline(true);
            await route.abort('internetdisconnected');
          });
          await page.reload();
          await expect(page.getByRole('main').getByText(t['ui.offline.title'])).toBeVisible({ timeout: 10_000 });
          await look(page, `${screen} offline`);
          await context.setOffline(false);
          await page.unrouteAll({ behavior: 'ignoreErrors' });
        }
      });

      test('nothing found and long names have no serious problem and fit', async ({ page }) => {
        const states: [string, string, Answers, keyof typeof en][] = [
          ['matched area', screens.P2, {}, 'patient.search.otherPlace'],
          ['unknown place', screens.P2, { '/search/clinics': { ...found, items: [], matchedArea: null } }, 'patient.search.unknownPlace'],
          ['nothing fits', `${screens.P2}&maxFee=200`, { '/search/clinics': { ...found, items: [] } }, 'patient.search.noneFit'],
          ['no place', '/search?near=me', {}, 'patient.search.noPlace'],
          ['closed today', screens.P3, { '/public/clinics/test': { ...clinic, openingHours: [{ weekday: (new Date(Date.now() + 86_400_000 + 19_800_000).getUTCDay() || 7), opens: '09:00', closes: '13:00' }] } }, 'ui.clinic.closed'],
          ['no doctors', screens.P3, { '/public/clinics/test': { ...clinic, doctors: [] } }, 'patient.clinic.noDoctors'],
          ['no free time', screens.P4, {}, 'patient.doctor.noFree'],
        ];
        for (const [name, address, answers, message] of states) {
          await answerWith(page, answers);
          await openIn(page, language, address);
          await expect(page.getByRole('main').getByText(t[message]).first()).toBeVisible();
          await look(page, name);
          await page.unrouteAll({ behavior: 'ignoreErrors' });
        }
        // No permission for the location is given, so the browser refuses it.
        await answerWith(page, {});
        await openIn(page, language, '/');
        await page.getByRole('button', { name: t['patient.home.detectLocation'] }).click();
        await expect(page.getByText(t['patient.home.locationFailed'])).toBeVisible();
        await look(page, 'location refused');
      });
    });
  }

  test('a first free day that is further on is in sight on a phone', async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 640 });
    const nextFreeAt = new Date(Date.now() + 10 * 86_400_000).toISOString();
    await answerWith(page, { '/public/doctors/test': { ...doctor, clinics: [{ ...clinicCard, nextFreeAt }] }, '/public/doctors/test/slots': [] });
    await openIn(page, 'en', screens.P4);
    const strip = page.getByRole('group', { name: en['ui.days.label'] });
    await strip.waitFor();
    expect(await page.evaluate(() => window.scrollY)).toBe(0);
    const [day, whole] = [(await strip.locator('[aria-pressed="true"]').boundingBox())!, (await strip.boundingBox())!];
    expect(day.x).toBeGreaterThanOrEqual(whole.x);
    expect(day.x + day.width).toBeLessThanOrEqual(whole.x + whole.width);
  });

  test('a screen that was offline loads when the internet is back', async ({ page, context }) => {
    let isDown = true;
    await page.route('**/api/v1/**', async (route) => {
      const path = new URL(route.request().url()).pathname.replace('/api/v1', '');
      if (isDown) {
        await context.setOffline(true);
        return route.abort('internetdisconnected');
      }
      return route.fulfill({ json: good[path] });
    });
    await openIn(page, 'en', screens.P3);
    await expect(page.getByRole('main').getByText(en['ui.offline.title'])).toBeVisible({ timeout: 10_000 });
    isDown = false;
    await context.setOffline(false);
    await expect(page.getByRole('heading', { name: LONG, level: 2 })).toBeVisible({ timeout: 10_000 });
  });
});
