import { execFileSync } from 'node:child_process';
import { createHmac, randomInt } from 'node:crypto';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { expect, test, type Page } from '@playwright/test';
import en from '../src/shared/i18n/locales/en.json' with { type: 'json' };
import { expectNoSeriousProblem } from './screens';

// The login and the search with the real API, database and worker. Needs the local stack.

const repository = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const inStack = (...command: string[]): string =>
  execFileSync('docker', ['compose', 'exec', '-T', ...command], { cwd: repository, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] });

/** Docker can point at another computer. These tests may only touch a stack that sends no real messages. */
function expectLocalStack() {
  const settings = inStack('api', 'printenv', 'ASPNETCORE_ENVIRONMENT', 'Messaging__Provider');
  expect(settings.trim().split(/\s+/), 'the settings of the local stack').toEqual(['Development', 'fake']);
}

/** Runs a script in the database and gives what it prints. */
function inDatabase(script: string): string {
  expectLocalStack();
  return inStack(
    'mongodb', 'bash', '-c',
    'mongosh --quiet "mongodb://$MONGO_APP_USER:$MONGO_APP_PASSWORD@mongodb:27017/medicarelocal?replicaSet=rs0&authSource=medicarelocal" --eval "$1"',
    '_', script,
  );
}

/** The stack sends no real messages. It writes them in the database. */
async function readCode(phone: string): Promise<string> {
  const script = `print(db.fakeMessages.find({ to: /${phone}$/ }).sort({ _id: -1 }).limit(1).toArray()[0]?.text ?? '')`;
  let code: string | undefined;
  await expect(() => {
    code = /\b\d{6}\b/.exec(inDatabase(script))?.[0];
    expect(code).toBeDefined();
  }).toPass({ timeout: 20_000 });
  return code!;
}

/** Saves an invented area with an approved clinic, a verified doctor, and one free time tomorrow at 10:00 in India. */
function saveClinic(): { pin: string; area: string; clinic: string; doctor: string; lat: number; lng: number } {
  const number = randomInt(1e4, 1e5);
  // Another place for each run, so that the clinics of earlier runs are not here.
  const [lat, lng] = [randomInt(12_000, 28_000) / 1000, randomInt(75_000, 80_000) / 1000];
  const place = { pin: `7${number}`, area: `Testpur ${number}`, clinic: `Test Clinic ${number}`, doctor: `Dr. Test ${number}`, lat, lng };
  const tomorrow = new Date(Date.now() + (24 + 5.5) * 3_600_000).toISOString().slice(0, 10);
  inDatabase(`
    const [clinicId, doctorId, now] = [new ObjectId(), new ObjectId(), new Date()];
    const saved = { createdAt: now, updatedAt: now, schemaVersion: 1 };
    const location = { type: 'Point', coordinates: [${lng}, ${lat}] };
    const int = (n) => NumberInt(n);
    db.pinCodes.insertOne({ pinCode: '${place.pin}', area: '${place.area}', district: 'Test District', state: 'Test State', location, ...saved });
    db.clinics.insertOne({
      _id: clinicId, name: '${place.clinic}', slug: 'test-clinic-${number}', email: 'clinic@example.com', phone: '+916000000001',
      address: { line1: '1 Test Road', city: 'Testpur', district: 'Test District', state: 'Test State' }, pinCode: '${place.pin}', location,
      serviceRadiusKm: 5, openingHours: [1, 2, 3, 4, 5, 6, 7].map((weekday) => ({ weekday: int(weekday), opens: '09:00', closes: '18:00' })),
      languages: [], facilities: [], status: 'ACTIVE', ...saved,
    });
    db.doctors.insertOne({
      _id: doctorId, name: '${place.doctor}', slug: 'dr-test-${number}', categoryId: ObjectId('676a00000000000000000008'), qualification: 'BDS',
      experienceYears: int(5), registrationNumber: 'T-${number}', registrationCouncil: 'Test Council', registrationKey: 'TEST:${number}',
      contactPublic: false, consultationFee: int(300), education: [], awards: [], links: [], languages: ['Hindi'], verificationStatus: 'VERIFIED',
      ratingSum: int(0), ratingCount: int(0), hiddenReviewCount: int(0), hideActionsUsed: int(0), rankScore: 0, scheduleVersion: int(0), ...saved,
    });
    db.affiliations.insertOne({ clinicId, doctorId, status: 'ACTIVE', requestedBy: new ObjectId(), ...saved });
    db.slots.insertOne({
      sessionId: new ObjectId(), clinicId, doctorId, serviceDate: '${tomorrow}', startAt: ISODate('${tomorrow}T04:30:00Z'),
      endAt: ISODate('${tomorrow}T04:40:00Z'), status: 'OPEN', ...saved,
    });
  `);
  return place;
}

/** What an authenticator app shows for a key (RFC 6238). */
function authenticatorCode(key: string): string {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
  const bits = [...key].map((letter) => alphabet.indexOf(letter).toString(2).padStart(5, '0')).join('');
  const secret = Buffer.from((bits.match(/.{8}/g) ?? []).map((byte) => parseInt(byte, 2)));
  const step = Buffer.alloc(8);
  step.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30_000)));
  const hash = createHmac('sha1', secret).update(step).digest();
  const number = hash.readUInt32BE(hash[19] & 15) & 0x7fffffff;
  return String(number % 1_000_000).padStart(6, '0');
}

const openSignIn = (page: Page) => page.getByRole('banner').getByRole('button', { name: en['auth.signIn.button'] }).click();
const saved = (page: Page) => page.evaluate(() => JSON.stringify({ ...localStorage, ...sessionStorage }) + document.cookie);

// QA-MIG-03
test('a new patient signs in, stays signed in, cannot open the admin page, and signs out everywhere', async ({ page, context }) => {
  const phone = `9${randomInt(1e8, 1e9)}`;
  await page.goto('/');
  await openSignIn(page);
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel(en['common.field.mobile']).fill(phone);
  await dialog.getByRole('button', { name: en['auth.code.send'] }).click();
  await dialog.getByLabel(en['auth.code.label']).fill(await readCode(phone));
  await dialog.getByRole('button', { name: en['auth.code.check'] }).click();

  await dialog.getByLabel(en['common.field.fullName']).fill('Test Person');
  await dialog.getByLabel(en['common.field.email']).fill(`test-${phone}@example.com`);
  await dialog.getByLabel(en['auth.patient.adult']).check();
  await dialog.getByLabel(en['auth.patient.agree']).check();
  await expectNoSeriousProblem(page, 'details of a new patient');
  await dialog.getByRole('button', { name: en['auth.signIn.createAccount'] }).click();
  await expect(dialog).toBeHidden();

  // The cookie keeps the login after loading the page again. No script can read it.
  await page.goto('/privacy');
  await expect(page.getByText(en['privacy.center.active'], { exact: true })).toHaveCount(1);
  expect(await saved(page)).not.toMatch(new RegExp(`eyJ|${phone}|Test Person`));

  for (const address of ['/admin', '/clinic', '/doctor']) {
    await page.goto(address);
    await expect(page).toHaveURL('/');
  }

  // Two tabs that open at the same time must not end the session of each other.
  const others = await Promise.all([context.newPage(), context.newPage()]);
  await Promise.all(others.map((tab) => tab.goto('/privacy')));
  for (const tab of others) await expect(tab.getByText(en['privacy.center.active'], { exact: true })).toHaveCount(1);

  await page.goto('/account');
  await page.getByRole('main').getByRole('button', { name: en['auth.signIn.signOut'] }).click();
  await expect(page).toHaveURL('/');
  for (const tab of [page, ...others]) {
    await expect(tab.getByRole('banner').getByRole('button', { name: en['auth.signIn.button'] })).toBeVisible();
  }
  await page.goto('/account');
  await expect(page.getByText(en['patient.account.signInFirst'])).toBeVisible();
});

// UI-02
test('a visitor finds a clinic by PIN code, by area and by location, and sees the free times of its doctor', async ({ page, context }) => {
  const place = saveClinic();
  const clinic = page.getByRole('button', { name: place.clinic });
  const search = async (text: string) => {
    await page.getByLabel(en['patient.home.searchLabel']).fill(text);
    await page.getByRole('button', { name: en['ui.search.button'], exact: true }).click();
  };

  await page.goto('/');
  await page.getByRole('main').getByRole('button', { name: 'Dentist' }).click();
  await search(place.pin);
  await expect(clinic).toBeVisible();
  await expect(page.getByText(/^Next free time: Tomorrow, 10:00/)).toBeVisible();
  await expect(page).toHaveURL(new RegExp(`/search\\?q=${place.pin}&categoryId=[0-9a-f]{24}$`));
  await expectNoSeriousProblem(page, 'results');

  // Every filter is one that the API accepts.
  await page.getByRole('button', { name: /^Filters/ }).click();
  await page.getByLabel(en['patient.filter.available']).selectOption('week');
  await page.getByLabel(en['patient.filter.fee']).selectOption('300');
  await page.getByRole('button', { name: en['ui.filter.apply'] }).click();
  await expect(page).toHaveURL(/available=week&maxFee=300$/);
  await expect(clinic).toBeVisible();
  await page.getByRole('button', { name: /^Filters/ }).click();
  await page.getByLabel(en['patient.filter.rating']).selectOption('4');
  await page.getByRole('button', { name: en['ui.filter.apply'] }).click();
  await expect(page.getByText(en['patient.search.noneFit'])).toBeVisible();
  await page.getByRole('main').getByRole('button', { name: en['ui.filter.reset'] }).click();

  await page.getByLabel(en['patient.home.searchLabel']).fill(place.area.toLowerCase());
  const name = `${place.area}, Test District, ${place.pin}`;
  await expect(page.getByRole('list', { name: en['patient.home.choosePlace'] }).getByRole('button', { name })).toBeVisible();
  await search(place.area.toLowerCase());
  await expect(page.getByRole('heading', { name: `Clinics near ${name}` })).toBeVisible();

  const asked: string[] = [];
  page.on('request', (request) => request.url().includes('/search/clinics') && asked.push(new URL(request.url()).search));
  await context.grantPermissions(['geolocation']);
  await context.setGeolocation({ latitude: place.lat + 0.00012, longitude: place.lng + 0.00012 });
  await page.getByRole('button', { name: en['patient.home.detectLocation'] }).click();
  await expect(page).toHaveURL('/search?near=me');
  await expect(clinic).toBeVisible();
  expect(asked).toEqual([`?lat=${place.lat}&lng=${place.lng}`]);

  await clinic.click();
  await expect(page.getByText(/^Open today: 09:00/)).toBeVisible();
  await expectNoSeriousProblem(page, 'clinic');
  await page.getByRole('button', { name: place.doctor }).click();
  await expect(page.getByText(en['patient.doctor.noReviews'])).toBeVisible();
  await expect(page.getByRole('group', { name: en['ui.slots.label'] }).getByRole('button')).toHaveText(['10:00 am']);
  await expectNoSeriousProblem(page, 'doctor');
  await page.reload();
  await expect(page.getByRole('heading', { name: place.doctor })).toBeVisible();
});

test('the first admin chooses a password, sets up the authenticator app and opens the admin page', async ({ page }) => {
  test.skip(!process.env.CI, 'It uses up the first root admin of the database, so it runs only on a new stack in CI.');
  const email = 'root@example.com';
  const password = `Test ${randomInt(1e9)} password`;
  const link = /\S+\/set-password#token=\S+/.exec(inStack('worker', 'dotnet', 'MediCareLocal.Worker.dll', 'create-root-admin', email))![0];

  await page.goto(link);
  await page.getByLabel(en['auth.password.new']).fill(password);
  await expect(page).toHaveURL('/set-password');
  await page.getByRole('button', { name: en['auth.password.save'] }).click();
  await expect(page.getByText(en['auth.password.saved'])).toBeVisible();
  await page.getByRole('main').getByRole('button', { name: en['auth.signIn.button'] }).click();

  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: en['auth.signIn.staff'] }).click();
  await dialog.getByLabel(en['common.field.email']).fill(email);
  await dialog.getByLabel(en['auth.staff.password']).fill(password);
  await dialog.getByRole('button', { name: en['auth.signIn.button'], exact: true }).click();
  await expect(dialog.getByRole('img', { name: en['auth.staff.qrLabel'] })).toBeVisible();
  await expectNoSeriousProblem(page, 'setup of the authenticator app');
  const key = await dialog.locator('strong').innerText();
  await dialog.getByLabel(en['auth.code.label']).fill(authenticatorCode(key));
  await dialog.getByRole('button', { name: en['auth.signIn.button'], exact: true }).click();

  await expect(page).toHaveURL('/admin');
  await page.reload();
  await expect(page).toHaveURL('/admin');
  await expect(page.getByRole('main').getByText(en['ui.notReady.title'])).toBeVisible();
});
