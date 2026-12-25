import { execFileSync } from 'node:child_process';
import { createHmac, randomInt } from 'node:crypto';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { expect, test, type Page } from '@playwright/test';
import en from '../src/shared/i18n/locales/en.json' with { type: 'json' };
import { expectNoSeriousProblem } from './screens';

// The login with the real API, database and worker. Needs the local stack.

const repository = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const inStack = (...command: string[]): string =>
  execFileSync('docker', ['compose', 'exec', '-T', ...command], { cwd: repository, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] });

/** The stack sends no real messages. It writes them in the database. */
async function readCode(phone: string): Promise<string> {
  const script = `print(db.fakeMessages.find({ to: /${phone}$/ }).sort({ _id: -1 }).limit(1).toArray()[0]?.text ?? '')`;
  let code: string | undefined;
  await expect(() => {
    const text = inStack(
      'mongodb', 'bash', '-c',
      'mongosh --quiet "mongodb://$MONGO_APP_USER:$MONGO_APP_PASSWORD@mongodb:27017/medicarelocal?replicaSet=rs0&authSource=medicarelocal" --eval "$1"',
      '_', script,
    );
    code = /\b\d{6}\b/.exec(text)?.[0];
    expect(code).toBeDefined();
  }).toPass({ timeout: 20_000 });
  return code!;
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
